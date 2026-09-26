using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/admin")]
[EnableRateLimiting("strict")]
public class AdminController(
    AppDbContext db,
    NotificationService notificationService,
    IConfiguration config,
    ILogger<AdminController> logger) : ControllerBase
{
    // Přihlášení admin webu heslem. Nahrazuje dřívější statické sdílené heslo posílané jako
    // Bearer token na KAŽDÝ admin request (trvalý master key bez expirace a auditní stopy).
    // Místo toho se heslo použije jen jednou k vydání krátce platného podepsaného JWT.
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("adminLogin")]
    public IActionResult Login([FromBody] AdminLoginDto dto)
    {
        var allowedPassword = config["Admin:WebPassword"];
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        if (string.IsNullOrEmpty(allowedPassword) || string.IsNullOrEmpty(dto.Password))
        {
            logger.LogWarning("Neúspěšný pokus o admin přihlášení z IP {ip}.", clientIp);
            return Unauthorized();
        }

        var providedBytes = Encoding.UTF8.GetBytes(dto.Password);
        var expectedBytes = Encoding.UTF8.GetBytes(allowedPassword);

        if (providedBytes.Length != expectedBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
        {
            logger.LogWarning("Neúspěšný pokus o admin přihlášení z IP {ip}.", clientIp);
            return Unauthorized();
        }

        var jwtKey = config["Jwt:Key"] ?? throw new InvalidOperationException("Chybí JWT klíč.");
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new[] { new Claim("AdminAccess", "true") };

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: credentials);

        logger.LogInformation("Úspěšné admin přihlášení z IP {ip}.", clientIp);

        return Ok(new { Token = new JwtSecurityTokenHandler().WriteToken(token) });
    }

    public class AdminLoginDto
    {
        public string Password { get; set; } = string.Empty;
    }

    [HttpPut("books/reported/{id}/resolve")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> ResolveReportedBook(int id)
    {
        var reportedBook = await db.ReportedBooks.FindAsync(id);
        if (reportedBook == null)
            return NotFound("Nahlášená kniha nebyla nalezena.");

        if (reportedBook.IsResolved)
            return BadRequest("Tato kniha již byla vyřešena.");

        reportedBook.IsResolved = true;

        var userPushTokens = await db.DeviceTokens
            .Where(t => t.DeviceId == reportedBook.DeviceId)
            .Select(t => t.Token)
            .ToListAsync();

        await db.SaveChangesAsync();

        if (userPushTokens.Any())
        {
            try
            {
                string title = "Kniha doplněna!";
                string message = $"Nahlášená kniha '{reportedBook.Title}' byla úspěšně přidána do databáze.";

                await notificationService.SendNotificationAsync(userPushTokens, title, message);
                logger.LogInformation($"Notifikace odeslána na {userPushTokens.Count} zařízení pro DeviceId: {reportedBook.DeviceId}");
            }
            catch (Exception ex)
            {
                logger.LogError($"Chyba při odesílání push notifikace: {ex.Message}");
            }
        }

        return NoContent();
    }

    [HttpPost("notifications/send-to-device")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> NotifyUserByDeviceId([FromBody] DeviceNotificationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TargetDeviceId))
            return BadRequest("Target DeviceId nesmí být prázdné.");
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Message))
            return BadRequest("Titulek a zpráva nesmí být prázdné.");

        var targetTokens = await db.DeviceTokens
            .Where(t => t.DeviceId == request.TargetDeviceId)
            .Select(t => t.Token)
            .ToListAsync();

        if (!targetTokens.Any())
        {
            return NotFound($"Pro DeviceId '{request.TargetDeviceId}' nebyly nalezeny žádné push tokeny.");
        }

        try
        {
            await notificationService.SendNotificationAsync(targetTokens, request.Title, request.Message);
            return Ok(new { Message = $"Notifikace úspěšně odeslána na {targetTokens.Count} zařízení.", DeviceId = request.TargetDeviceId });
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Selhalo odesílání přes Firebase: {ex.Message}");
        }
    }

    public class DeviceNotificationRequest
    {
        public string TargetDeviceId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    [HttpPost("notifications/send-to-all-devices")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> NotifyAllUsers([FromBody] BroadcastRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Message))
            return BadRequest("Titulek a zpráva nesmí být prázdné.");

        // Vytáhneme všechny tokeny z databáze
        var targetTokens = await db.DeviceTokens
            .Select(t => t.Token)
            .ToListAsync();

        if (!targetTokens.Any())
        {
            return NotFound("Nebyly nalezeny žádné push tokeny.");
        }

        try
        {
            // Rozsekání na dávky po 500 kusech (limit Firebase)
            int batchSize = 500;
            for (int i = 0; i < targetTokens.Count; i += batchSize)
            {
                var batch = targetTokens.Skip(i).Take(batchSize).ToList();
                await notificationService.SendNotificationAsync(batch, request.Title, request.Message);
            }

            return Ok(new { Message = $"Notifikace úspěšně odeslána na {targetTokens.Count} zařízení." });
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Selhalo odesílání přes Firebase: {ex.Message}");
        }
    }
    public class BroadcastRequest
    {
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }
}

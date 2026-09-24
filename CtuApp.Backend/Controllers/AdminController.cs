using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/admin")]
[EnableRateLimiting("strict")]
[Authorize(Policy = "AdminOnly")]
public class AdminController(
    AppDbContext db,
    NotificationService notificationService,
    ILogger<AdminController> logger) : ControllerBase
{
    [HttpPut("books/reported/{id}/resolve")]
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
    public async Task<IActionResult> NotifyUserByDeviceId([FromQuery] string targetDeviceId, [FromQuery] string title, [FromQuery] string message)
    {
        if (string.IsNullOrWhiteSpace(targetDeviceId))
            return BadRequest("Target DeviceId nesmí být prázdné.");

        var targetTokens = await db.DeviceTokens
            .Where(t => t.DeviceId == targetDeviceId)
            .Select(t => t.Token)
            .ToListAsync();

        if (!targetTokens.Any())
        {
            return NotFound($"Pro DeviceId '{targetDeviceId}' nebyly nalezeny žádné push tokeny.");
        }

        try
        {
            await notificationService.SendNotificationAsync(targetTokens, title, message);
            return Ok(new { Message = $"Notifikace úspěšně odeslána na {targetTokens.Count} zařízení.", DeviceId = targetDeviceId });
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Selhalo odesílání přes Firebase: {ex.Message}");
        }
    }

    [HttpPost("notifications/send-to-all-devices")]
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

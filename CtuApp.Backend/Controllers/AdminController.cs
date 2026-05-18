using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize]
public class AdminController(
    AppDbContext db,
    NotificationService notificationService,
    ILogger<AdminController> logger,
    IConfiguration config) : ControllerBase
{
    // Pomocná metoda pro ověření admin DeviceId
    private bool IsAdmin()
    {
        var currentDeviceId = User.FindFirst("DeviceId")?.Value;
        var allowedAdminId = config["Admin:DeviceId"];

        return !string.IsNullOrEmpty(currentDeviceId) && currentDeviceId == allowedAdminId;
    }

    // METODA 1: Automatické vyřešení hlášení a poslání notifikace
    [HttpPut("books/reported/{id}/resolve")]
    public async Task<IActionResult> ResolveReportedBook(int id)
    {
        if (!IsAdmin())
            return Forbid(); // 403 Forbidden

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

    // METODA 2: Obecné manuální odeslání pushnotifikace na DeviceId
    [HttpPost("notifications/send-to-device")]
    public async Task<IActionResult> NotifyUserByDeviceId([FromQuery] string targetDeviceId, [FromQuery] string title, [FromQuery] string message)
    {
        if (!IsAdmin())
            return Forbid(); // 403 Forbidden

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
}
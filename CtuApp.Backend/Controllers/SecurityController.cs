using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SecurityController : ControllerBase
{
    private readonly AppDbContext _context;

    public SecurityController(AppDbContext context)
    {
        _context = context;
    }

    [HttpDelete("delete-data/{deviceId}")]
    public async Task<IActionResult> DeleteUserData(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return BadRequest("Device ID je povinné.");
        }

        // Smazání uložených knih uživatele (tabulka user_books)
        var userBooks = await _context.user_books
            .Where(ub => ub.DeviceId == deviceId)
            .ToListAsync();

        if (userBooks.Any())
        {
            _context.user_books.RemoveRange(userBooks);
        }

        // Smazání uloženého FCM tokenu (tabulka DeviceTokens)
        var deviceTokens = await _context.DeviceTokens
            .Where(dt => dt.DeviceId == deviceId)
            .ToListAsync();

        if (deviceTokens.Any())
        {
            _context.DeviceTokens.RemoveRange(deviceTokens);
        }

        // Smazání nahlášených chyb (tabulka ReportedBooks)
        var reportedBooks = await _context.ReportedBooks
            .Where(rb => rb.DeviceId == deviceId)
            .ToListAsync();

        if (reportedBooks.Any())
        {
            _context.ReportedBooks.RemoveRange(reportedBooks);
        }

        await _context.SaveChangesAsync();

        return Ok(new { message = "Data byla úspěšně smazána." });
    }
}
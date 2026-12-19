using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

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

    [HttpDelete("delete-data")]
    public async Task<IActionResult> DeleteUserData(CancellationToken ct)
    {
        var deviceId = User.FindFirstValue("DeviceId");

        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return Unauthorized("Nelze ověřit identitu.");
        }

        // Výmaz pod zámkem identity; po něm token nikdy neplatí (identita neexistuje, nová dostane novou verzi relace).
        await using var tx = await IdentitySessions.BeginAsync(_context, User, ct);
        if (tx is null) return Unauthorized("Relace už neplatí.");

        var userBooks = await _context.user_books
            .Where(ub => ub.DeviceId == deviceId)
            .ToListAsync();

        if (userBooks.Any())
        {
            _context.user_books.RemoveRange(userBooks);
        }

        var deviceTokens = await _context.DeviceTokens
            .Where(dt => dt.DeviceId == deviceId)
            .ToListAsync();

        if (deviceTokens.Any())
        {
            _context.DeviceTokens.RemoveRange(deviceTokens);
        }

        var reportedBooks = await _context.ReportedBooks
            .Where(rb => rb.DeviceId == deviceId)
            .ToListAsync();

        if (reportedBooks.Any())
        {
            _context.ReportedBooks.RemoveRange(reportedBooks);
        }

        var userStreak = await _context.UserStreaks
            .Where(us => us.DeviceId == deviceId)   
            .ToListAsync();

        if (userStreak.Any())
        {
            _context.UserStreaks.RemoveRange(userStreak);
        }

        var readingDays = await _context.ReadingDays
            .Where(r => r.DeviceId == deviceId)
            .ToListAsync();

        if (readingDays.Any())
        {
            _context.ReadingDays.RemoveRange(readingDays);
        }

        var datingSkips = await _context.DatingSkips
            .Where(d => d.DeviceId == deviceId)
            .ToListAsync();

        if (datingSkips.Any())
        {
            _context.DatingSkips.RemoveRange(datingSkips);
        }

        var transferCodes = await _context.TransferCodes
            .Where(c => c.DeviceId == deviceId)
            .ToListAsync();

        if (transferCodes.Any())
        {
            _context.TransferCodes.RemoveRange(transferCodes);
        }

        // Přihlašovací záznam zařízení (otisk DeviceSecret) – po smazání o zařízení nezůstane žádný záznam.
        // Kompatibilní se starou i novou appkou: při další registraci se zařízení založí znovu s novým secretem.
        var credentials = await _context.DeviceCredentials
            .Where(dc => dc.DeviceId == deviceId)
            .ToListAsync();

        if (credentials.Any())
        {
            _context.DeviceCredentials.RemoveRange(credentials);
        }

        var transferClaims = await _context.TransferClaims
            .Where(c => c.DeviceId == deviceId)
            .ToListAsync();
        _context.TransferClaims.RemoveRange(transferClaims);

        await _context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok(new { message = "Data byla úspěšně smazána." });
    }
}
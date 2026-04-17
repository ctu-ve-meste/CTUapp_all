using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UserBooksController(AppDbContext db) : ControllerBase
{
    // Přidá knihu do seznamu konkrétního zařízení [cite: 2026-02-15]
    [HttpPost("add")]
    public async Task<IActionResult> AddToTbr([FromQuery] string deviceId, [FromQuery] int bookId)
    {
        Console.WriteLine($"AddToTbr called: deviceId={deviceId}, bookId={bookId}");

        var exists = await db.user_books.AnyAsync(ub => ub.DeviceId == deviceId && ub.BookId == bookId);
        Console.WriteLine($"Exists check: {exists}");

        if (exists) return Ok();

        var entry = new User_Book { DeviceId = deviceId, BookId = bookId };
        db.user_books.Add(entry);
        await db.SaveChangesAsync();
        return Ok();
    }

    // Vrátí seznam knih pro dané zařízení [cite: 2026-02-15]
    [HttpGet("list")]
    public async Task<IActionResult> GetTbrList([FromQuery] string deviceId)
    {
        var list = await db.user_books
            .Include(ub => ub.Book)
            .ThenInclude(b => b.Authors)
            .Where(ub => ub.DeviceId == deviceId)
            .OrderByDescending(ub => ub.AddedAt)
            .Select(ub => ub.Book)
            .ToListAsync();

        return Ok(list);
    }
}
using CtuApp.Backend.Attributes;
using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[ApiKey]
public class UserBooksController(AppDbContext db) : ControllerBase
{
    [HttpGet("check")]
    public async Task<IActionResult> IsInTbr([FromQuery] string deviceId, [FromQuery] int bookId)
    {
        var exists = await db.user_books.AnyAsync(ub => ub.DeviceId == deviceId && ub.BookId == bookId);
        return Ok(exists);
    }

    [HttpPost("add")]
    public async Task<IActionResult> AddToTbr([FromQuery] string deviceId, [FromQuery] int bookId)
    {
        var exists = await db.user_books.AnyAsync(ub => ub.DeviceId == deviceId && ub.BookId == bookId);
        if (exists) return Ok();

        var entry = new User_Book
        {
            DeviceId = deviceId,
            BookId = bookId,
            // ZMĚNA: Enum rovnou převedeme na text
            Status = BookStatus.ChciCist.ToString(),
            AddedAt = DateTime.UtcNow
        };

        db.user_books.Add(entry);
        await db.SaveChangesAsync();
        return Ok();
    }

    [HttpGet("list")]
    public async Task<IActionResult> GetMyBooks([FromQuery] string deviceId)
    {
        if (string.IsNullOrEmpty(deviceId))
            return BadRequest();

        // 1. Stáhneme záznamy z databáze do paměti (voláme ToListAsync PŘED Selectem)
        var userBooks = await db.user_books
            .Where(ub => ub.DeviceId == deviceId)
            .Include(ub => ub.Book)
            .ThenInclude(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .ToListAsync(); // <-- Zde se provede čistý dotaz do databáze

        // 2. Nyní data přemapujeme na DTO v paměti telefonu/serveru, kde C# funkce (jako out var) normálně fungují
        var myBooks = userBooks.Select(ub => new BookDto
        {
            Id = ub.Book!.Id,
            Ean = ub.Book.Ean,
            Title = ub.Book.Title,
            ImageUrl = ub.Book.ImageUrl,
            StatusIndex = Enum.TryParse<BookStatus>(ub.Status, out var parsedStatus) ? (int)parsedStatus : 0,
            Authors = ub.Book.BookAuthors.Select(ba => new AuthorDto
            {
                Id = ba.Author.Id,
                Name = ba.Author.Name
            }).ToList()
        }).ToList();

        return Ok(myBooks);
    }

    [HttpPut("{bookId}/status")]
    public async Task<IActionResult> UpdateStatus(int bookId, [FromQuery] string deviceId, [FromBody] StatusUpdateDto dto)
    {
        if (string.IsNullOrEmpty(deviceId))
            return BadRequest("Chybí deviceId");

        // Hledáme konkrétní knihu u konkrétního uživatele
        var userBook = await db.user_books.FirstOrDefaultAsync(ub => ub.BookId == bookId && ub.DeviceId == deviceId);

        if (userBook == null)
            return NotFound();

        // ZMĚNA: Číslo z MAUI Pickeru převedeme na string pro vložení do DB
        userBook.Status = ((BookStatus)dto.StatusIndex).ToString();
        await db.SaveChangesAsync();

        return Ok(new { message = "Status aktualizován" });
    }
}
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
public class UserBooksController(AppDbContext db) : ControllerBase
{
    private string GetDeviceId()
    {
        return User.FindFirstValue("DeviceId")
            ?? throw new UnauthorizedAccessException("Neplatný token.");
    }

    [HttpGet("check")]
    public async Task<IActionResult> IsInTbr([FromQuery] int bookId, CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        var exists = await db.user_books.AnyAsync(ub => ub.DeviceId == deviceId && ub.BookId == bookId, ct);
        return Ok(exists);
    }

    [HttpPost("add")]
    public async Task<IActionResult> AddToTbr([FromQuery] int bookId, CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        await using var tx = await IdentitySessions.BeginAsync(db, User, ct);
        if (tx is null) return Unauthorized();
        var exists = await db.user_books.AnyAsync(ub => ub.DeviceId == deviceId && ub.BookId == bookId);
        if (exists) return Ok();

        // Neexistující kniha dřív končila chybou cizího klíče (500).
        if (!await db.Books.AnyAsync(b => b.Id == bookId))
            return NotFound("Kniha neexistuje.");

        var entry = new User_Book
        {
            DeviceId = deviceId,
            BookId = bookId,
            Status = BookStatus.ChciCist.ToString(),
            AddedAt = DateTime.UtcNow
        };

        db.user_books.Add(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok();
    }

    [HttpGet("list")]
    public async Task<IActionResult> GetMyBooks(CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        var userBooks = await db.user_books
            .Where(ub => ub.DeviceId == deviceId)
            .Include(ub => ub.Book)
            .ThenInclude(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .ToListAsync(ct);

        var myBooks = userBooks.Select(ub => new BookDto
        {
            Id = ub.Book!.Id,
            Ean = ub.Book.Ean,
            Title = ub.Book.Title,
            ImageUrl = ub.Book.ImageUrl,
            Description = ub.Book.Description,
            StatusIndex = Enum.TryParse<BookStatus>(ub.Status, out var parsedStatus) ? (int)parsedStatus : 0,
            AddedAt = ub.AddedAt,
            StartedAt = ub.StartedAt,
            FinishedAt = ub.FinishedAt,
            Authors = ub.Book.BookAuthors.Select(ba => new AuthorDto
            {
                Id = ba.Author.Id,
                Name = ba.Author.Name
            })
            .ToList()
        }).ToList();

        return Ok(myBooks);
    }
    [HttpDelete("{bookId}")]
    public async Task<IActionResult> RemoveFromTbr(int bookId, CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        await using var tx = await IdentitySessions.BeginAsync(db, User, ct);
        if (tx is null) return Unauthorized();
        var userBook = await db.user_books.FirstOrDefaultAsync(ub => ub.DeviceId == deviceId && ub.BookId == bookId);
        if (userBook != null)
        {
            db.user_books.Remove(userBook);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return Ok();
    }

    [HttpPut("{bookId}/status")]
    public async Task<IActionResult> UpdateStatus(int bookId, [FromBody] StatusUpdateDto dto, CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        await using var tx = await IdentitySessions.BeginAsync(db, User, ct);
        if (tx is null) return Unauthorized();
        var userBook = await db.user_books.FirstOrDefaultAsync(ub => ub.BookId == bookId && ub.DeviceId == deviceId);

        if (userBook == null) return NotFound();

        if (!Enum.IsDefined(typeof(BookStatus), dto.StatusIndex))
            return BadRequest("Invalid status.");

        var newStatus = (BookStatus)dto.StatusIndex;
        var oldStatus = Enum.TryParse<BookStatus>(userBook.Status, out var parsedOld) ? parsedOld : BookStatus.ChciCist;
        userBook.Status = newStatus.ToString();
        if (newStatus != oldStatus)
        {
            var now = DateTime.UtcNow;
            if (newStatus == BookStatus.PraveCtu) userBook.StartedAt ??= now;
            userBook.FinishedAt = newStatus == BookStatus.Precteno ? now : null;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok(new { message = "Status aktualizován" });
    }
}
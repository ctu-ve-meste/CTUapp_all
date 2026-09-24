using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FilterController(AppDbContext db) : ControllerBase
{
    public record FilterDto(string FilterName, string FilterValue);

    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FilterDto>>> GetFilters(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var filters = await db.Filters
                              .AsNoTracking()
                              .Where(f => f.IsActive)
                              .Where(f => f.From <= now && f.To >= now)
                              .OrderBy(f => f.Id)
                              .Select(f => new FilterDto(f.Name, f.Tag))
                              .ToListAsync(ct);
        return filters;
    }
}
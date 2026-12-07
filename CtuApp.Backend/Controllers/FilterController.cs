using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FilterController(AppDbContext db, IMemoryCache cache) : ControllerBase
{
    public record FilterDto(string FilterName, string FilterValue);

    private sealed record ActiveFilter(int Id, string Name, string Tag, DateTime From, DateTime To);

    // Filtry se mění jen ručně v DB (bez admin endpointu) → krátká cache; platnost From/To se vyhodnocuje
    // při každém požadavku, takže filtr se zapne/vypne včas i během platnosti cache (issue #2).
    private const string CacheKey = "filters:active";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);

    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FilterDto>>> GetFilters(CancellationToken ct)
    {
        var active = await cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheTtl;
            return await db.Filters
                .AsNoTracking()
                .Where(f => f.IsActive)
                .OrderBy(f => f.Id)
                .Select(f => new ActiveFilter(f.Id, f.Name, f.Tag, f.From, f.To))
                .ToListAsync(ct);
        }) ?? [];

        var now = DateTime.UtcNow;
        var filters = active
            .Where(f => f.From <= now && f.To >= now)
            .Select(f => new FilterDto(f.Name, f.Tag))
            .ToList();
        return filters;
    }
}
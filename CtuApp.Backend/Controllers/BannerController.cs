using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CtuApp.Backend.Controllers;

/// <summary>
/// Volitelný banner v aplikaci. Když není nastavený (nebo vypršel), appka nic nezobrazí.
/// Uložený je v souboru db_data/banner.json (složka je v docker-compose připojená jako volume),
/// takže nepotřebuje migraci databáze.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class BannerController(TimeProvider time, IConfiguration config) : ControllerBase
{
    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private string FilePath => config["Banner:Path"]
        ?? Path.Combine(Directory.GetCurrentDirectory(), "db_data", "banner.json");

    /// <summary>Aktuální banner, nebo 204, když se nemá nic ukázat.</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<BannerDto>> Get(CancellationToken ct)
    {
        var banner = await ReadAsync(ct);
        if (banner is null || !IsActive(banner, time.GetUtcNow())) return NoContent();
        return banner;
    }

    /// <summary>Nastaví (nebo přepíše) banner. Nový text = nové Id, takže se ukáže i těm, kdo předchozí zavřeli.</summary>
    [Authorize(Policy = "AdminOnly")]
    [HttpPut]
    public async Task<IActionResult> Put([FromBody] BannerUpsertDto dto, CancellationToken ct)
    {
        var text = dto.Text?.Trim() ?? string.Empty;
        if (text.Length == 0) return BadRequest("Text banneru nesmí být prázdný.");
        if (text.Length > 300) return BadRequest("Text banneru může mít nejvýš 300 znaků.");

        var url = dto.Url?.Trim();
        if (!string.IsNullOrEmpty(url) &&
            !(Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)))
            return BadRequest("Odkaz musí začínat http:// nebo https://.");

        if (dto.Od is not null && dto.Do is not null && dto.Do < dto.Od)
            return BadRequest("Konec platnosti je před začátkem.");

        var banner = new BannerDto(
            Id: Guid.NewGuid().ToString("N"),
            Text: text,
            Url: string.IsNullOrEmpty(url) ? null : url,
            Od: dto.Od,
            Do: dto.Do);

        await FileLock.WaitAsync(ct);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            await System.IO.File.WriteAllTextAsync(FilePath, JsonSerializer.Serialize(banner, Json), ct);
        }
        finally { FileLock.Release(); }

        return Ok(banner);
    }

    /// <summary>Vypne banner.</summary>
    [Authorize(Policy = "AdminOnly")]
    [HttpDelete]
    public async Task<IActionResult> Delete(CancellationToken ct)
    {
        await FileLock.WaitAsync(ct);
        try
        {
            if (System.IO.File.Exists(FilePath)) System.IO.File.Delete(FilePath);
        }
        finally { FileLock.Release(); }
        return NoContent();
    }

    internal static bool IsActive(BannerDto b, DateTimeOffset now) =>
        (b.Od is null || b.Od <= now) && (b.Do is null || b.Do >= now);

    private async Task<BannerDto?> ReadAsync(CancellationToken ct)
    {
        await FileLock.WaitAsync(ct);
        try
        {
            if (!System.IO.File.Exists(FilePath)) return null;
            var text = await System.IO.File.ReadAllTextAsync(FilePath, ct);
            return JsonSerializer.Deserialize<BannerDto>(text, Json);
        }
        catch (JsonException)
        {
            return null; // poškozený soubor = žádný banner, appka tím nespadne
        }
        finally { FileLock.Release(); }
    }
}

/// <param name="Id">Mění se při každém uložení; appka si podle něj pamatuje, co uživatel zavřel.</param>
public record BannerDto(string Id, string Text, string? Url, DateTimeOffset? Od, DateTimeOffset? Do);

public record BannerUpsertDto(string? Text, string? Url, DateTimeOffset? Od, DateTimeOffset? Do);

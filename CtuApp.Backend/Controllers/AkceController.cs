using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CtuApp.Backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AkceController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;

        // Seznam akcí čte každý start appky, mění se jen přes admin endpointy níže → cache v paměti
        // (issue #2: na pomalém disku VPS trvalo GET /api/Akce v p95 přes 5 s).
        private const string AkceCacheKey = "akce:all";
        private static readonly TimeSpan AkceCacheTtl = TimeSpan.FromMinutes(10);
        private static readonly FileExtensionContentTypeProvider ContentTypes = new();

        public AkceController(AppDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        // Identifikátor, podle kterého filtruje mobilní appka. Když ho admin neposlal,
        // použije se ročník (dřív byl ročník jediný filtr) – nová akce tak není neviditelná.
        private static string ResolveIdentifikator(AkceUpsertDto dto) =>
            string.IsNullOrWhiteSpace(dto.Identifikator) ? dto.Rocnik : dto.Identifikator.Trim();

        [AllowAnonymous]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Akce>>> GetAkce(CancellationToken ct)
        {
            if (_cache.TryGetValue(AkceCacheKey, out List<Akce>? cached) && cached is not null)
                return cached;

            var akce = await _context.Akce.AsNoTracking().OrderBy(a => a.Id).ToListAsync(ct);
            _cache.Set(AkceCacheKey, akce, AkceCacheTtl);
            return akce;
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPost]
        public async Task<ActionResult<Akce>> PostAkce(AkceUpsertDto dto)
        {
            var akce = new Akce
            {
                Nazev = dto.Nazev,
                Popis = dto.Popis,
                Obrazek = dto.Obrazek,
                WebUrl = dto.WebUrl,
                Lat = dto.Lat,
                Lng = dto.Lng,
                Datum = dto.Datum,
                Rocnik = dto.Rocnik,
                Identifikator = ResolveIdentifikator(dto)
            };
            AkceWebData.Apply(akce, dto.Slug, dto.ProDeti, dto.Zdarma, dto.Vstupne, dto.ProKoho, dto.ProDospele);

            _context.Akce.Add(akce);
            await _context.SaveChangesAsync();
            _cache.Remove(AkceCacheKey);
            return CreatedAtAction(nameof(GetAkce), new { id = akce.Id }, akce);
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPut("{id}")]
        public async Task<IActionResult> PutAkce(int id, AkceUpsertDto dto)
        {
            var akce = await _context.Akce.FindAsync(id);
            if (akce == null) return NotFound();

            akce.Nazev = dto.Nazev;
            akce.Popis = dto.Popis;
            akce.Obrazek = dto.Obrazek;
            akce.WebUrl = dto.WebUrl;
            akce.Lat = dto.Lat;
            akce.Lng = dto.Lng;
            akce.Datum = dto.Datum;
            akce.Rocnik = dto.Rocnik;
            if (!string.IsNullOrWhiteSpace(dto.Identifikator))
            {
                akce.Identifikator = dto.Identifikator.Trim();
            }
            else if (string.IsNullOrWhiteSpace(akce.Identifikator))
            {
                akce.Identifikator = dto.Rocnik;
            }

            // Staré admin nástroje nová pole neposílají: chybějící hodnota nikdy nepřepíše známou.
            AkceWebData.Apply(akce, dto.Slug, dto.ProDeti, dto.Zdarma, dto.Vstupne, dto.ProKoho, dto.ProDospele);

            await _context.SaveChangesAsync();
            _cache.Remove(AkceCacheKey);
            return NoContent();
        }

        /// <summary>
        /// Import údajů z webu (akce.json). Jen doplňuje existující akce (podle Slug, jinak podle WebUrl
        /// /akce/{slug}/), nové nezakládá (chybí jim poloha). Akce bez protějšku zůstanou s null.
        /// </summary>
        [Authorize(Policy = "AdminOnly")]
        [HttpPost("import")]
        public async Task<ActionResult<AkceImportResult>> Import(AkceImportDto dto, CancellationToken ct)
        {
            if (dto.Verze != 1 || dto.Akce is null) return BadRequest("Nepodporovaná verze akce.json.");
            var rows = await _context.Akce.ToListAsync(ct);
            var result = AkceWebData.Import(rows, dto.Akce);
            await _context.SaveChangesAsync(ct);
            _cache.Remove(AkceCacheKey);
            return result;
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteAkce(int id)
        {
            var akce = await _context.Akce.FindAsync(id);
            if (akce == null) return NotFound();

            _context.Akce.Remove(akce);
            await _context.SaveChangesAsync();
            _cache.Remove(AkceCacheKey);

            return NoContent();
        }

        [AllowAnonymous]
        [HttpGet("image/{jmenoSouboru}")]
        public IActionResult GetAkceImage(string jmenoSouboru)
        {
            var baseDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "akce_fotky"));
            var cleanFileName = Path.GetFileName(jmenoSouboru);
            var filePath = Path.GetFullPath(Path.Combine(baseDir, cleanFileName));

            if (!filePath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            // Soubor se streamuje (dřív se celý načítal do paměti) a telefon si ho smí den držet v cache –
            // v Sentry měl tento endpoint p95 kolem 18 s. Last-Modified umožní levné 304 při změně fotky.
            if (!ContentTypes.TryGetContentType(filePath, out var contentType) || !contentType.StartsWith("image/"))
                contentType = "image/jpeg";
            Response.Headers.CacheControl = "public, max-age=86400";
            return PhysicalFile(filePath, contentType, System.IO.File.GetLastWriteTimeUtc(filePath), entityTag: null, enableRangeProcessing: false);
        }
    }

    public record AkceUpsertDto(string Nazev, string Popis, string Obrazek, string WebUrl, double Lat, double Lng, DateTime Datum, string Rocnik, string? Identifikator = null,
        string? Slug = null, bool? ProDeti = null, bool? Zdarma = null, string? Vstupne = null, string? ProKoho = null, bool? ProDospele = null);

    /// <summary>Jedna akce z webového akce.json (zdroj pravdy pro „Pro děti“ a „Zdarma“).</summary>
    public record AkceWebDto(string Slug, string? Url, bool? ProDeti, bool? Zdarma, string? Vstupne, string? ProKoho, bool? ProDospele);
    public record AkceImportDto(int Verze, List<AkceWebDto> Akce);
    public record AkceImportResult(int Aktualizovano, List<string> BezProtejsku);
}
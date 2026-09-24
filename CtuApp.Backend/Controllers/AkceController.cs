using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AkceController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AkceController(AppDbContext context)
        {
            _context = context;
        }

        // Identifikátor, podle kterého filtruje mobilní appka. Když ho admin neposlal,
        // použije se ročník (dřív byl ročník jediný filtr) – nová akce tak není neviditelná.
        private static string ResolveIdentifikator(AkceUpsertDto dto) =>
            string.IsNullOrWhiteSpace(dto.Identifikator) ? dto.Rocnik : dto.Identifikator.Trim();

        [AllowAnonymous]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Akce>>> GetAkce(CancellationToken ct)
        {
            return await _context.Akce.ToListAsync(ct);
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

            _context.Akce.Add(akce);
            await _context.SaveChangesAsync();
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

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteAkce(int id)
        {
            var akce = await _context.Akce.FindAsync(id);
            if (akce == null) return NotFound();

            _context.Akce.Remove(akce);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [AllowAnonymous]
        [HttpGet("image/{jmenoSouboru}")]
        public async Task<IActionResult> GetAkceImage(string jmenoSouboru, CancellationToken ct)
        {
            var baseDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "akce_fotky"));
            var cleanFileName = Path.GetFileName(jmenoSouboru);
            var filePath = Path.GetFullPath(Path.Combine(baseDir, cleanFileName));

            if (!filePath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            return File(await System.IO.File.ReadAllBytesAsync(filePath, ct), "image/jpg");
        }
    }

    public record AkceUpsertDto(string Nazev, string Popis, string Obrazek, string WebUrl, double Lat, double Lng, DateTime Datum, string Rocnik, string? Identifikator = null);
}
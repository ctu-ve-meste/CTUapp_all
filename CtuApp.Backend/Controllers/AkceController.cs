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

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Akce>>> GetAkce(CancellationToken ct)
        {
            return await _context.Akce.ToListAsync(ct);
        }

        [HttpPost]
        public async Task<ActionResult<Akce>> PostAkce(Akce akce)
        {
            _context.Akce.Add(akce);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetAkce), new { id = akce.Id }, akce);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutAkce(int id, Akce akce)
        {
            if (id != akce.Id) return BadRequest();

            _context.Entry(akce).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!_context.Akce.Any(e => e.Id == id)) return NotFound();
                else throw;
            }
            return NoContent();
        }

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
}
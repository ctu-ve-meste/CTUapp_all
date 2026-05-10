using CtuApp.Backend.Attributes;
using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore; // TENTO ŘÁDEK TADY MUSÍ BÝT
namespace CtuApp.Backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [ApiKey]
    public class AkceController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AkceController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Akce>>> GetAkce()
        {
            // Nyní už kompilátor ToListAsync() uvidí
            return await _context.Akce.ToListAsync();
        }
        [HttpPost]
        public async Task<ActionResult<Akce>> PostAkce(Akce akce)
        {
            _context.Akce.Add(akce);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetAkce), new { id = akce.Id }, akce);
        }
        // UPRAVIT EXISTUJÍCÍ AKCI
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

        // SMAZAT AKCI
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteAkce(int id)
        {
            var akce = await _context.Akce.FindAsync(id);
            if (akce == null) return NotFound();

            _context.Akce.Remove(akce);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
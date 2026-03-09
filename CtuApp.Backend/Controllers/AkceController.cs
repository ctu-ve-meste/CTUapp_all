using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore; // TENTO ŘÁDEK TADY MUSÍ BÝT
using CtuApp.Backend.Models; // Případně cesta k tvému modelu Akce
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
    }
}
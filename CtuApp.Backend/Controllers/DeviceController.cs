using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CtuApp.Backend.Models;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DeviceController : ControllerBase
{
    private readonly AppDbContext _context;

    public DeviceController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost("register")]
    public async Task<IActionResult> RegisterToken([FromBody] string token)
    {
        if (string.IsNullOrEmpty(token)) return BadRequest("Token je prázdný.");

        // Pokud už token v DB je, nebudeme ho přidávat znovu
        var exists = await _context.DeviceTokens.AnyAsync(t => t.Token == token);
        if (!exists)
        {
            _context.DeviceTokens.Add(new DeviceToken { Token = token });
            await _context.SaveChangesAsync();
        }

        return Ok();
    }
}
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
public class DeviceController : ControllerBase
{
    private readonly AppDbContext _context;

    public DeviceController(AppDbContext context)
    {
        _context = context;
    }

    private string GetDeviceId()
    {
        return User.FindFirstValue("DeviceId")
            ?? throw new UnauthorizedAccessException("Neplatný token.");
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<DeviceToken>>> GetDevices(CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        return await _context.DeviceTokens.Where(t => t.DeviceId == deviceId).ToListAsync(ct);
    }

    [HttpPost("register")]
    public async Task<IActionResult> RegisterToken([FromBody] string token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token)) return BadRequest("Token je prázdný.");

        var deviceId = GetDeviceId();
        await using var tx = await IdentitySessions.BeginAsync(_context, User, ct);
        if (tx is null) return Unauthorized();
        var existingToken = await _context.DeviceTokens.FirstOrDefaultAsync(t => t.Token == token, ct);

        if (existingToken == null)
        {
            _context.DeviceTokens.Add(new DeviceToken
            {
                Token = token,
                DeviceId = deviceId,
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync(ct);
        }
        else if (existingToken.DeviceId != deviceId)
        {
            existingToken.DeviceId = deviceId;
            await _context.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);

        return Ok();
    }
}
using CtuApp.Backend.Attributes;
using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
//using CtuApp.Backend.Services; // Ujisti se, že máš správný namespace pro NotificationService

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[ApiKey]
public class DeviceController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly NotificationService _notificationService; // 1. Deklarace kuchaře

    // 2. Vstřikování obou závislostí v konstruktoru
    public DeviceController(AppDbContext context, NotificationService notificationService)
    {
        _context = context;
        _notificationService = notificationService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<DeviceToken>>> GetDevices()
    {
        return await _context.DeviceTokens.ToListAsync();
    }

    [HttpPost("register")]
    public async Task<IActionResult> RegisterToken([FromBody] string token)
    {
        if (string.IsNullOrEmpty(token)) return BadRequest("Token je prázdný.");

        var exists = await _context.DeviceTokens.AnyAsync(t => t.Token == token);
        if (!exists)
        {
            _context.DeviceTokens.Add(new DeviceToken { Token = token });
            await _context.SaveChangesAsync();
        }

        return Ok();
    }

    [HttpPost("send-test")]
    public async Task<IActionResult> SendTestNotification([FromQuery] string title, [FromQuery] string message)
    {
        var tokens = await _context.DeviceTokens.Select(t => t.Token).ToListAsync();

        if (!tokens.Any()) return NotFound("V databázi nejsou žádné tokeny.");

        // Teď už to nebude házet chybu, protože kuchař je v kuchyni
        await _notificationService.SendNotificationAsync(tokens, title, message);

        return Ok(new { SentToCount = tokens.Count, Title = title });
    }
    [HttpPost("send-manual")]
    public async Task<IActionResult> SendManual([FromQuery] string token, [FromQuery] string title, [FromQuery] string message)
    {
        // Pošle to jen na ten jeden token, který vložíš do políčka ve Swaggeru
        await _notificationService.SendNotificationAsync(new List<string> { token }, title, message);
        return Ok("Odesláno na konkrétní token.");
    }
}
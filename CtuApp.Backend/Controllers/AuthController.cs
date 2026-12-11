using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class AuthController(AppDbContext db, IConfiguration config) : ControllerBase
{
    [HttpPost("register")]
    [EnableRateLimiting("deviceRegister")]
    public async Task<IActionResult> RegisterDevice([FromBody] DeviceRegistrationDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.DeviceId) || dto.DeviceId.Length > 50)
            return BadRequest("Neplatné DeviceId.");

        var adminDeviceId = config["Admin:DeviceId"];
        if (!string.IsNullOrEmpty(adminDeviceId) && dto.DeviceId == adminDeviceId)
        {
            return Forbid(); // Odmítne přístup s kódem 403
        }

        // Registrace/obnova tokenu běží pod zámkem identity, aby se nepotkala s přenosem ani výmazem.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await IdentitySessions.LockAsync(db, dto.DeviceId, ct);

        var existing = await db.DeviceCredentials.FirstOrDefaultAsync(d => d.DeviceId == dto.DeviceId, ct);
        string? newDeviceSecret = null;
        string sessionVersion;

        if (existing == null)
        {
            newDeviceSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(64));
            // Nová identita vždy dostane novou náhodnou verzi relace: tokeny dřívější (smazané) identity se stejným DeviceId nikdy nezískají platnost.
            sessionVersion = IdentitySessions.NewSessionVersion();
            db.DeviceCredentials.Add(new DeviceCredential
            {
                DeviceId = dto.DeviceId,
                SecretHash = IdentitySessions.HashSecret(newDeviceSecret),
                SessionVersion = sessionVersion,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
        else
        {
            if (string.IsNullOrEmpty(dto.DeviceSecret))
                return Unauthorized("Chybí DeviceSecret.");

            if (!IdentitySessions.SecretMatches(existing.SecretHash, dto.DeviceSecret))
                return Unauthorized("Neplatný DeviceSecret.");

            sessionVersion = existing.SessionVersion;
        }

        // Krátká životnost místo dřívějších 5 let; klient si token tiše obnovuje pomocí DeviceId+DeviceSecret.
        var token = IdentitySessions.IssueToken(config, dto.DeviceId, sessionVersion);
        await tx.CommitAsync(ct);

        return Ok(new
        {
            Token = token,
            DeviceSecret = newDeviceSecret
        });
    }

}

public class DeviceRegistrationDto
{
    public string DeviceId { get; set; } = string.Empty;
    public string? DeviceSecret { get; set; }
}

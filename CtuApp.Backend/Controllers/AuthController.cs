using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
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

        var existing = await db.DeviceCredentials.FirstOrDefaultAsync(d => d.DeviceId == dto.DeviceId, ct);
        string? newDeviceSecret = null;

        if (existing == null)
        {
            newDeviceSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(64));
            db.DeviceCredentials.Add(new DeviceCredential
            {
                DeviceId = dto.DeviceId,
                SecretHash = HashSecret(newDeviceSecret),
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
        else
        {
            if (string.IsNullOrEmpty(dto.DeviceSecret))
                return Unauthorized("Chybí DeviceSecret.");

            var providedHash = HashSecret(dto.DeviceSecret);
            var providedBytes = Convert.FromHexString(providedHash);
            var expectedBytes = Convert.FromHexString(existing.SecretHash);

            if (providedBytes.Length != expectedBytes.Length ||
                !CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
            {
                return Unauthorized("Neplatný DeviceSecret.");
            }
        }

        var jwtKey = config["Jwt:Key"] ?? throw new InvalidOperationException("Chybí JWT klíč.");
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new[] { new Claim("DeviceId", dto.DeviceId) };

        // Krátká životnost místo dřívějších 5 let: únik jednoho tokenu tak dává útočníkovi jen
        // omezené časové okno. Klient si token tiše obnovuje pomocí DeviceId+DeviceSecret
        // (viz EnsureAuthenticatedAsync v MAUI klientovi), takže to uživatele nijak neobtěžuje.
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddDays(30),
            signingCredentials: credentials);

        return Ok(new
        {
            Token = new JwtSecurityTokenHandler().WriteToken(token),
            DeviceSecret = newDeviceSecret
        });
    }

    private static string HashSecret(string secret)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
    }
}

public class DeviceRegistrationDto
{
    public string DeviceId { get; set; } = string.Empty;
    public string? DeviceSecret { get; set; }
}

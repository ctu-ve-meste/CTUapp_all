using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace CtuApp.Backend.Controllers;

/// <summary>
/// Přenos anonymní identity na jiný telefon bez účtů. Starý telefon vytvoří krátkodobý jednorázový kód,
/// nový ho zadá a převezme stejné DeviceId (tedy deník, poličku i data knih). Při převzetí se vymění
/// DeviceSecret, takže starý telefon o přístup přijde (data se „přesunou“, ne zkopírují).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class TransferController(AppDbContext db, IConfiguration config, TimeProvider time) : ControllerBase
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);

    // Bez 0/O, 1/I/L a U/V: kód se opisuje z obrazovky.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTWXYZ23456789";
    private const int CodeLength = 10;

    /// <summary>Vytvoří kód pro přenos (platí 15 minut, jednou). Předchozí nepoužité kódy zařízení zneplatní.</summary>
    [Authorize]
    [HttpPost("create")]
    [EnableRateLimiting("strict")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var deviceId = User.FindFirstValue("DeviceId");
        if (string.IsNullOrEmpty(deviceId)) return Unauthorized();

        var now = time.GetUtcNow().UtcDateTime;

        // Úklid: vypršené a použité kódy + dřívější kódy tohoto zařízení.
        db.TransferCodes.RemoveRange(await db.TransferCodes
            .Where(c => c.ExpiresAt < now || c.UsedAt != null || c.DeviceId == deviceId)
            .ToListAsync(ct));

        var code = GenerateCode();
        db.TransferCodes.Add(new TransferCode
        {
            DeviceId = deviceId,
            CodeHash = Hash(code),
            CreatedAt = now,
            ExpiresAt = now + CodeLifetime,
        });
        await db.SaveChangesAsync(ct);

        return Ok(new TransferCodeDto(Format(code), now + CodeLifetime));
    }

    /// <summary>Nový telefon vymění kód za identitu zařízení (DeviceId, nový DeviceSecret a token).</summary>
    [AllowAnonymous]
    [HttpPost("claim")]
    [EnableRateLimiting("transferClaim")]
    public async Task<IActionResult> Claim([FromBody] TransferClaimDto dto, CancellationToken ct)
    {
        var normalized = Normalize(dto.Code);
        if (normalized is null) return BadRequest("Neplatný kód.");

        var now = time.GetUtcNow().UtcDateTime;
        var hash = Hash(normalized);

        // Zámek na kód: dva souběžné požadavky se stejným kódem se zpracují postupně, uspěje jen první.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({"transfer:" + hash}))", ct);

        var entry = await db.TransferCodes.FirstOrDefaultAsync(c => c.CodeHash == hash, ct);
        if (entry is null || entry.UsedAt != null || entry.ExpiresAt < now)
            return NotFound("Kód neplatí nebo už vypršel.");

        var adminDeviceId = config["Admin:DeviceId"];
        if (!string.IsNullOrEmpty(adminDeviceId) && entry.DeviceId == adminDeviceId) return Forbid();

        var credential = await db.DeviceCredentials.FirstOrDefaultAsync(d => d.DeviceId == entry.DeviceId, ct);
        if (credential is null) return NotFound("Kód neplatí nebo už vypršel.");

        // Jednorázovost: kód se označí jako použitý dřív, než se cokoli vrátí.
        entry.UsedAt = now;
        var newSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(64));
        credential.SecretHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(newSecret)));

        // Push tokeny starého telefonu už nepatří nikomu, nový si zaregistruje vlastní.
        db.DeviceTokens.RemoveRange(await db.DeviceTokens.Where(t => t.DeviceId == entry.DeviceId).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok(new TransferClaimResult(entry.DeviceId, newSecret, IssueToken(entry.DeviceId)));
    }

    private string IssueToken(string deviceId)
    {
        var jwtKey = config["Jwt:Key"] ?? throw new InvalidOperationException("Chybí JWT klíč.");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: [new Claim("DeviceId", deviceId)],
            expires: DateTime.UtcNow.AddDays(30),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    internal static string GenerateCode()
    {
        var chars = new char[CodeLength];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }

    /// <summary>XXXXX-XXXXX pro zobrazení.</summary>
    internal static string Format(string code) => $"{code[..5]}-{code[5..]}";

    /// <summary>Velká písmena, bez mezer a pomlček; null, když tvar nesedí.</summary>
    internal static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var s = new string(input.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (s.Length != CodeLength || s.Any(ch => !Alphabet.Contains(ch))) return null;
        return s;
    }

    private static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("transfer:" + code)));
}

public record TransferCodeDto(string Code, DateTime ExpiresAt);

public record TransferClaimDto(string? Code);

public record TransferClaimResult(string DeviceId, string DeviceSecret, string Token);

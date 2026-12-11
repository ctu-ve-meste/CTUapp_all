using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Controllers;

/// <summary>
/// Přenos anonymní identity na jiný telefon bez účtů. Starý telefon vytvoří krátkodobý jednorázový kód,
/// nový ho zadá a převezme stejné DeviceId (tedy deník, poličku i data knih). Při převzetí se vymění
/// DeviceSecret a verze relace, takže starý telefon o přístup přijde (data se „přesunou“, ne zkopírují).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class TransferController(AppDbContext db, IConfiguration config, TimeProvider time) : ControllerBase
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);

    // Bez 0/O, 1/I/L a U/V: kód se opisuje z obrazovky.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTWXYZ23456789";
    private const int CodeLength = 10;

    /// <summary>Vytvoří kód pro přenos (platí 15 minut, jednou). Předchozí kód zařízení zneplatní: platný je vždy nejvýše jeden.</summary>
    [Authorize]
    [HttpPost("create")]
    [EnableRateLimiting("strict")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var deviceId = User.FindFirstValue("DeviceId");
        if (string.IsNullOrEmpty(deviceId)) return Unauthorized();

        await using var tx = await IdentitySessions.BeginAsync(db, User, ct);
        if (tx is null) return Unauthorized();

        // Čas se bere až uvnitř zámku identity.
        var now = time.GetUtcNow().UtcDateTime;

        db.TransferCodes.RemoveRange(await db.TransferCodes.Where(c => c.DeviceId == deviceId).ToListAsync(ct));
        db.TransferClaims.RemoveRange(await db.TransferClaims.Where(c => c.DeviceId == deviceId).ToListAsync(ct));
        await db.SaveChangesAsync(ct); // nejdřív smazání, až potom vložení (unikátní DeviceId)

        var code = GenerateCode();
        db.TransferCodes.Add(new TransferCode
        {
            DeviceId = deviceId,
            CodeHash = Hash(code),
            CreatedAt = now,
            ExpiresAt = now + CodeLifetime,
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok(new TransferCodeDto(Format(code), now + CodeLifetime));
    }

    /// <summary>
    /// Nový telefon vymění kód za identitu zařízení. Když pošle vlastní (klientem vygenerovaný) DeviceSecret,
    /// může při ztracené odpovědi požadavek zopakovat se stejným kódem a secretem a přenos dokončit.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("claim")]
    [EnableRateLimiting("transferClaim")]
    public async Task<IActionResult> Claim([FromBody] TransferClaimDto dto, CancellationToken ct)
    {
        var normalized = Normalize(dto.Code);
        if (normalized is null) return BadRequest("Neplatný kód.");

        string? clientSecret = null;
        if (dto.DeviceSecret is not null)
        {
            if (!ValidClientSecret(dto.DeviceSecret)) return BadRequest("Neplatný DeviceSecret.");
            clientSecret = dto.DeviceSecret;
        }

        var hash = Hash(normalized);
        const string NotFoundMsg = "Kód neplatí nebo už vypršel.";

        // Najít identitu (bez zámku); všechno podstatné se pak ověřuje znovu uvnitř zámku identity.
        var deviceId = await db.TransferCodes.AsNoTracking().Where(c => c.CodeHash == hash).Select(c => c.DeviceId).FirstOrDefaultAsync(ct)
            ?? (clientSecret is null ? null : await db.TransferClaims.AsNoTracking().Where(c => c.CodeHash == hash).Select(c => c.DeviceId).FirstOrDefaultAsync(ct));
        if (deviceId is null) return NotFound(NotFoundMsg);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await IdentitySessions.LockAsync(db, deviceId, ct);

        // Čas až po získání zámku: čekání na zámek nesmí prodloužit platnost kódu.
        var now = time.GetUtcNow().UtcDateTime;

        var adminDeviceId = config["Admin:DeviceId"];
        if (!string.IsNullOrEmpty(adminDeviceId) && deviceId == adminDeviceId) return Forbid();

        var credential = await db.DeviceCredentials.FirstOrDefaultAsync(d => d.DeviceId == deviceId, ct);
        if (credential is null) return NotFound(NotFoundMsg);

        var entry = await db.TransferCodes.FirstOrDefaultAsync(c => c.CodeHash == hash && c.DeviceId == deviceId, ct);
        if (entry is null)
        {
            // Opakování po ztracené odpovědi: kód už je spotřebovaný, ale klient prokáže znalost secretu, který si vybral.
            var done = clientSecret is null ? null
                : await db.TransferClaims.FirstOrDefaultAsync(c => c.CodeHash == hash && c.DeviceId == deviceId && c.ExpiresAt > now, ct);
            if (done is null || !IdentitySessions.SecretMatches(credential.SecretHash, clientSecret!))
                return NotFound(NotFoundMsg);
            return Ok(new TransferClaimResult(deviceId, null, IdentitySessions.IssueToken(config, deviceId, credential.SessionVersion)));
        }
        if (entry.ExpiresAt <= now) // přesně v čase expirace už neplatí
        {
            db.TransferCodes.Remove(entry);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return NotFound(NotFoundMsg);
        }

        // Převzetí: nové tajemství i verze relace (zneplatní všechny dosud vydané tokeny), kód se smaže.
        var newSecret = clientSecret ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(64));
        credential.SecretHash = IdentitySessions.HashSecret(newSecret);
        credential.SessionVersion = IdentitySessions.NewSessionVersion();

        db.TransferCodes.RemoveRange(await db.TransferCodes.Where(c => c.DeviceId == deviceId).ToListAsync(ct));
        db.TransferClaims.RemoveRange(await db.TransferClaims.Where(c => c.DeviceId == deviceId).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        if (clientSecret is not null)
            db.TransferClaims.Add(new TransferClaim { DeviceId = deviceId, CodeHash = hash, ExpiresAt = now + CodeLifetime });

        // Push tokeny starého telefonu už nepatří nikomu, nový si zaregistruje vlastní.
        db.DeviceTokens.RemoveRange(await db.DeviceTokens.Where(t => t.DeviceId == deviceId).ToListAsync(ct));

        // Token se připraví před commitem: když transakce selže, nikdo nic nedostane.
        var token = IdentitySessions.IssueToken(config, deviceId, credential.SessionVersion);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok(new TransferClaimResult(deviceId, clientSecret is null ? newSecret : null, token));
    }

    /// <summary>Klientský secret: 64–256 hexadecimálních znaků (alespoň 256 bitů).</summary>
    internal static bool ValidClientSecret(string s) =>
        s.Length is >= 64 and <= 256 && s.All(Uri.IsHexDigit);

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

public record TransferClaimDto(string? Code, string? DeviceSecret = null);

public record TransferClaimResult(string DeviceId, string? DeviceSecret, string Token);

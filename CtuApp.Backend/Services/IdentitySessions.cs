using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CtuApp.Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.IdentityModel.Tokens;

namespace CtuApp.Backend.Services;

/// <summary>
/// Jednotná správa relací identity zařízení: vydávání JWT s verzí relace, kontrola verze a společný
/// transakční zámek identity pro všechny zápisy (registrace, přenos, výmaz, polička, deník, push tokeny).
/// </summary>
public static class IdentitySessions
{
    public const string SessionClaim = "sv";

    public static string NewSessionVersion() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public static string HashSecret(string secret) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    public static bool SecretMatches(string storedHash, string providedSecret)
    {
        byte[] provided = SHA256.HashData(Encoding.UTF8.GetBytes(providedSecret));
        byte[] expected;
        try { expected = Convert.FromHexString(storedHash); } catch (FormatException) { return false; }
        return provided.Length == expected.Length && CryptographicOperations.FixedTimeEquals(provided, expected);
    }

    public static string IssueToken(IConfiguration config, string deviceId, string sessionVersion)
    {
        var jwtKey = config["Jwt:Key"] ?? throw new InvalidOperationException("Chybí JWT klíč.");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: [new Claim("DeviceId", deviceId), new Claim(SessionClaim, sessionVersion)],
            expires: DateTime.UtcNow.AddDays(30),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>Zámek identity do konce transakce (PostgreSQL). Jiné databáze (testy s InMemory) ho nemají.</summary>
    public static async Task LockAsync(AppDbContext db, string deviceId, CancellationToken ct)
    {
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({"identity:" + deviceId}))", ct);
    }

    /// <summary>
    /// Zahájí transakci pod zámkem identity z tokenu a uvnitř zámku znovu ověří, že relace tokenu je pořád aktuální
    /// (identita existuje a verze relace sedí). Vrací null, pokud ne – volající odpoví 401 a nic nezapíše.
    /// </summary>
    public static async Task<IDbContextTransaction?> BeginAsync(AppDbContext db, ClaimsPrincipal user, CancellationToken ct)
    {
        var deviceId = user.FindFirstValue("DeviceId");
        var sv = user.FindFirstValue(SessionClaim);
        if (string.IsNullOrEmpty(deviceId) || string.IsNullOrEmpty(sv)) return null;

        var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(db, deviceId, ct);
        var current = await db.DeviceCredentials.AsNoTracking()
            .Where(d => d.DeviceId == deviceId)
            .Select(d => d.SessionVersion)
            .FirstOrDefaultAsync(ct);
        if (current is null || !VersionsEqual(current, sv))
        {
            await tx.DisposeAsync();
            return null;
        }
        return tx;
    }

    public static bool VersionsEqual(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}

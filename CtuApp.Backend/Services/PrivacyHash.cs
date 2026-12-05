using System.Security.Cryptography;
using System.Text;

namespace CtuApp.Backend.Services;

/// <summary>Otisk identifikátoru pro Sentry a logy: SHA-256 (hex, malá písmena) – stejný jako v mobilní appce.</summary>
public static class PrivacyHash
{
    public static string Of(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}

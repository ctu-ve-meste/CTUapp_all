using System.Text;
using System.Text.Json;

namespace CtuApp.Services;
public static class JwtHelper
{
    public static string? GetDeviceIdFromJwt(string? jwt)
    {
        if (string.IsNullOrWhiteSpace(jwt))
            return null;

        try
        {
            var parts = jwt.Split('.');
            if (parts.Length < 2)
                return null; // not a valid JWT shape (header.payload.signature)

            var payloadJson = DecodeBase64Url(parts[1]);
            using var doc = JsonDocument.Parse(payloadJson);

            if (doc.RootElement.TryGetProperty("DeviceId", out var deviceIdProp))
                return deviceIdProp.GetString();

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static string DecodeBase64Url(string input)
    {
        string base64 = input.Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }
        var bytes = Convert.FromBase64String(base64);
        return Encoding.UTF8.GetString(bytes);
    }
}
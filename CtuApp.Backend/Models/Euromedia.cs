using System.Text.Json.Serialization;

namespace CtuApp.Backend.Models;

public class EuromediaTokenResponse
{
    [JsonPropertyName("token")] public string? Token { get; set; }
    [JsonPropertyName("status")] public int Status { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
}

public class EuromediaStatusResponse
{
    [JsonPropertyName("status")] public int Status { get; set; }
    [JsonPropertyName("token")] public string? Token { get; set; }
    [JsonPropertyName("url")] public string? Url { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
}
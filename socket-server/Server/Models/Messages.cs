using System.Text.Json.Serialization;

namespace RetailSocketServer.Models;

public sealed record ClientMessage(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("token")] string? Token);

public sealed record ServerMessage(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message);

public sealed record AuthenticationResult(bool Success, string Code, string Message)
{
    public static AuthenticationResult BackendUnavailable =>
        new(false, "backend_unavailable", "Khong the xac thuc voi WordPress.");
}

public sealed record EventBatch(string Code, long Cursor, string[] Types);

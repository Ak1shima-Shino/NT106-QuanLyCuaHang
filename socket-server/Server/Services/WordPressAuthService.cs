using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using RetailSocketServer.Models;

namespace RetailSocketServer.Services;

public sealed class WordPressAuthService(HttpClient httpClient, ServerOptions options)
{
    public async Task<AuthenticationResult> AuthenticateAsync(
        string token, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.BackendTimeoutSeconds));
        using var request = new HttpRequestMessage(HttpMethod.Get, options.WordPressPermissionUrl);
        // Per-request header: simultaneous clients must never share or overwrite tokens.
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await httpClient.SendAsync(request, timeout.Token);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return new(false, "invalid_token", "Token khong hop le, het han hoac da bi thu hoi.");
            }
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                return new(false, "forbidden", "Tai khoan khong co quyen ket noi socket.");
            }
            if (response.StatusCode != HttpStatusCode.OK)
                return AuthenticationResult.BackendUnavailable;

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            if (json.RootElement.ValueKind != JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("success", out var success) ||
                success.ValueKind != JsonValueKind.True)
            {
                return AuthenticationResult.BackendUnavailable;
            }

            return new(true, "authenticated", "Xac thuc thanh cong.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AuthenticationResult.BackendUnavailable;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException)
        {
            return AuthenticationResult.BackendUnavailable;
        }
    }

    public async Task<EventBatch> ReadEventsAsync(string token, long? cursor, CancellationToken cancellationToken)
    {
        var url = new Uri(new Uri(options.WordPressPermissionUrl), "socket-events");
        if (cursor.HasValue)
            url = new UriBuilder(url) { Query = $"after={cursor.Value}" }.Uri;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.BackendTimeoutSeconds));
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            using var response = await httpClient.SendAsync(request, timeout.Token);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return new("invalid_token", 0, []);
            if (response.StatusCode == HttpStatusCode.Forbidden)
                return new("forbidden", 0, []);
            if (!response.IsSuccessStatusCode)
                return new("backend_unavailable", 0, []);

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            var data = json.RootElement;
            if (!data.GetProperty("success").GetBoolean())
                return new("backend_unavailable", 0, []);
            var types = data.GetProperty("events").EnumerateArray()
                .Select(item => item.GetProperty("type").GetString() ?? "")
                .Distinct().ToArray();
            return new("ok", data.GetProperty("cursor").GetInt64(), types);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new("backend_unavailable", 0, []);
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException or JsonException
            or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return new("backend_unavailable", 0, []);
        }
    }
}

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
            using var response = await httpClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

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

            // Bound the response body, including chunked responses without Content-Length.
            const int maxResponseBytes = 16384;
            if (response.Content.Headers.ContentLength > maxResponseBytes)
                return AuthenticationResult.BackendUnavailable;

            using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            var buffer = new byte[maxResponseBytes + 1];
            var length = 0;
            while (length < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(length), timeout.Token);
                if (read == 0)
                    break;
                length += read;
            }
            if (length > maxResponseBytes)
                return AuthenticationResult.BackendUnavailable;

            using var json = JsonDocument.Parse(buffer.AsMemory(0, length));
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
}

using System.Net.Sockets;
using System.Text.Json;
using RetailSocketServer.Clients;
using RetailSocketServer.Models;
using RetailSocketServer.Services;

namespace RetailSocketServer.Handlers;

public sealed class ClientHandler(WordPressAuthService authService, ServerOptions options)
{
    public async Task HandleAsync(TcpClient client, CancellationToken cancellationToken)
    {
        var endpoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
        using var connection = new ClientConnection(client, options.MaxMessageBytes);
        var authenticated = false;
        var healthCheck = false;
        try
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(options.AuthenticationTimeoutSeconds));
                var line = await connection.ReadLineAsync(timeout.Token);
                if (line is null)
                    return;

                var message = Parse(line);
                if (message.Type == "health")
                {
                    healthCheck = true;
                    await connection.SendAsync(new("health", true, "ok", "Ready."), timeout.Token);
                    return;
                }
                if (message.Type is not ("auth" or "watch"))
                {
                    await connection.SendAsync(new("auth_result", false,
                        "auth_required", "Message dau tien phai la auth."), timeout.Token);
                    return;
                }
                if (string.IsNullOrWhiteSpace(message.Token) ||
                    message.Token.Any(c => c <= ' ' || c >= 127))
                {
                    await connection.SendAsync(new("auth_result", false,
                        "missing_token", "Can gui token khong rong, khong kem tien to Bearer."), timeout.Token);
                    return;
                }

                if (message.Type == "watch")
                {
                    var first = await authService.ReadEventsAsync(message.Token, null, timeout.Token);
                    authenticated = first.Code == "ok";
                    await connection.SendAsync(new("auth_result", authenticated, first.Code,
                        authenticated ? "Da theo doi cap nhat." : "Khong mo duoc ket noi cap nhat."), timeout.Token);
                    if (authenticated)
                        await WatchAsync(connection, message.Token, first.Cursor, cancellationToken);
                    return;
                }

                var result = await authService.AuthenticateAsync(message.Token, timeout.Token);
                await connection.SendAsync(new("auth_result", result.Success,
                    result.Code, result.Message), timeout.Token);
                Console.WriteLine($"[{DateTimeOffset.Now:O}] {endpoint}: {result.Code}");
                if (!result.Success)
                    return;
                authenticated = true;
            }

            // Only authenticated clients reach application message handling.
            while (!cancellationToken.IsCancellationRequested)
            {
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                idle.CancelAfter(TimeSpan.FromSeconds(options.IdleTimeoutSeconds));
                var line = await connection.ReadLineAsync(idle.Token);
                if (line is null)
                    return;

                var message = Parse(line);
                switch (message.Type)
                {
                    case "ping":
                        await connection.SendAsync(new("pong", true, "ok", "Pong."), idle.Token);
                        break;
                    case "disconnect":
                        await connection.SendAsync(new("disconnected", true, "ok", "Da dong ket noi."), idle.Token);
                        return;
                    default:
                        await connection.SendAsync(new("error", false,
                            "unsupported_message", "Chi ho tro ping va disconnect sau xac thuc."), idle.Token);
                        break;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The server is shutting down.
        }
        catch (OperationCanceledException)
        {
            await TrySendErrorAsync(connection, authenticated,
                authenticated ? "idle_timeout" : "auth_timeout",
                "Qua thoi gian cho phep.", cancellationToken);
        }
        catch (ProtocolException exception)
        {
            await TrySendErrorAsync(connection, authenticated,
                "invalid_message", exception.Message, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or SocketException)
        {
            // A peer may disconnect or reset the socket at any point.
        }
        finally
        {
            if (!healthCheck)
                Console.WriteLine($"[{DateTimeOffset.Now:O}] {endpoint}: disconnected");
        }
    }

    private async Task WatchAsync(ClientConnection connection, string token, long cursor,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            var batch = await authService.ReadEventsAsync(token, cursor, cancellationToken);
            if (batch.Code != "ok")
            {
                await connection.SendAsync(new("error", false, batch.Code, "Ket noi cap nhat da dung."),
                    cancellationToken);
                return;
            }

            cursor = batch.Cursor;
            if (batch.Types.Length > 0)
                await connection.SendAsync(new("changed", true, string.Join(",", batch.Types), "Co cap nhat."),
                    cancellationToken);
            else
                await connection.SendAsync(new("pong", true, "ok", "Pong."), cancellationToken);
        }
    }

    private static ClientMessage Parse(string line)
    {
        try
        {
            var message = JsonSerializer.Deserialize<ClientMessage>(line);
            if (message is null || string.IsNullOrWhiteSpace(message.Type))
                throw new ProtocolException("Message phai co truong type.");
            return message;
        }
        catch (JsonException)
        {
            throw new ProtocolException("Message phai la JSON object hop le.");
        }
    }

    private static async Task TrySendErrorAsync(ClientConnection connection, bool authenticated,
        string code, string message, CancellationToken cancellationToken)
    {
        try
        {
            await connection.SendAsync(new(authenticated ? "error" : "auth_result",
                false, code, message), cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException)
        {
            // Best effort: the socket is always disposed by HandleAsync.
        }
    }
}

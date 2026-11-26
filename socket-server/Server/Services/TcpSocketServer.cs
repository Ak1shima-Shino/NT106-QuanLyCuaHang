using System.Net;
using System.Net.Sockets;
using RetailSocketServer.Handlers;

namespace RetailSocketServer.Services;

public sealed class TcpSocketServer(ServerOptions options, ClientHandler handler)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var slots = new SemaphoreSlim(options.MaxConnections);
        var listener = new TcpListener(IPAddress.Parse(options.ListenAddress), options.Port);
        var clients = new List<Task>();
        try
        {
            listener.Start();
        }
        catch (SocketException exception)
        {
            listener.Stop();
            var reason = exception.SocketErrorCode switch
            {
                SocketError.AccessDenied =>
                    "He dieu hanh tu choi mo cong. Cong co the duoc Windows danh rieng; " +
                    "kiem tra bang: netsh interface ipv4 show excludedportrange protocol=tcp.",
                SocketError.AddressAlreadyInUse => "Cong dang duoc mot tien trinh khac su dung.",
                _ => exception.Message
            };
            throw new IOException(
                $"Khong the lang nghe TCP {options.ListenAddress}:{options.Port} " +
                $"({exception.SocketErrorCode}, ma {exception.ErrorCode}). {reason} " +
                "Doi Port trong file cau hinh va cap nhat cong o client.", exception);
        }
        Console.WriteLine($"TCP server listening on {options.ListenAddress}:{options.Port}");
        Console.WriteLine($"WordPress permission endpoint: {options.WordPressPermissionUrl}");
        Console.WriteLine("Press Ctrl+C to stop.");

        try
        {
            while (!stopping.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stopping.Token);
                if (!slots.Wait(0))
                {
                    client.Dispose();
                    continue;
                }

                clients.RemoveAll(task => task.IsCompleted);
                clients.Add(HandleAndReleaseAsync(client, slots, stopping.Token));
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
        }
        finally
        {
            await stopping.CancelAsync();
            listener.Stop();
            await Task.WhenAll(clients);
        }
    }

    private async Task HandleAndReleaseAsync(TcpClient client, SemaphoreSlim slots,
        CancellationToken cancellationToken)
    {
        try
        {
            await handler.HandleAsync(client, cancellationToken);
        }
        catch (Exception exception)
        {
            // Isolate failures to one connection. Never log a JWT or request body.
            Console.Error.WriteLine($"Client handler failed: {exception.GetType().Name}");
        }
        finally
        {
            client.Dispose();
            slots.Release();
        }
    }
}

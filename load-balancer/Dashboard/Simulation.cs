using RetailBalancer;
using System.Net;
using System.Net.Sockets;

namespace Dashboard;

// All listeners, including the proxy, bind to ephemeral loopback ports.
// A demo peer only acknowledges probes and holds test connections open.
internal sealed class Simulation : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly List<TcpListener> _listeners = [];
    private readonly List<TcpClient> _clients = [];
    public Options Config { get; }

    public Simulation()
    {
        try
        {
            for (int i = 0; i < 3; i++)
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                _listeners.Add(listener);
                _ = ServeAsync(listener, _stop.Token);
            }
            Config = new Options
            {
                Port = 0, HealthIntervalMs = 1000,
                Servers = _listeners.Select(l => new Backend("127.0.0.1", ((IPEndPoint)l.LocalEndpoint).Port, 100)).ToArray()
            };
        }
        catch { Dispose(); throw; }
    }

    private static async Task ServeAsync(TcpListener listener, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
                _ = ReplyAsync(await listener.AcceptTcpClientAsync(token).ConfigureAwait(false), token);
        }
        catch (Exception ex) when (token.IsCancellationRequested && ex is OperationCanceledException or SocketException or ObjectDisposedException) { }
    }

    private static async Task ReplyAsync(TcpClient peer, CancellationToken token)
    {
        using (peer)
        try
        {
            var stream = peer.GetStream();
            var data = new byte[64];
            var count = 0;
            while (count < data.Length)
            {
                int size = await stream.ReadAsync(data.AsMemory(count), token);
                if (size == 0) return;
                count += size;
                if (data[count - 1] == '\n') break;
            }
            if (data.AsSpan(0, count).SequenceEqual("{\"type\":\"health\"}\n"u8))
                await stream.WriteAsync("{\"type\":\"health\",\"success\":true}\n"u8.ToArray(), token);
            else if (data.AsSpan(0, count).SequenceEqual("demo\n"u8))
            {
                await stream.WriteAsync("+"u8.ToArray(), token);
                while (await stream.ReadAsync(data, token) > 0) { }
            }
        }
        catch (Exception e) when (e is SocketException or IOException or OperationCanceledException) { }
    }

    public async Task<int> AddAsync(IPEndPoint endpoint, int number)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        deadline.CancelAfter(6000);
        int added = 0;
        for (int i = 0; i < number && !deadline.IsCancellationRequested; i++)
        {
            var client = new TcpClient();
            try
            {
                await client.ConnectAsync(endpoint, deadline.Token);
                var stream = client.GetStream();
                await stream.WriteAsync("demo\n"u8.ToArray(), deadline.Token);
                var ack = new byte[1];
                await stream.ReadExactlyAsync(ack, deadline.Token);
                if (ack[0] != '+' || deadline.IsCancellationRequested) { client.Dispose(); break; }
                _clients.Add(client);
                added++;
            }
            catch (Exception e) when (e is SocketException or IOException or OperationCanceledException)
            {
                client.Dispose();
                break;
            }
        }
        return added;
    }

    public void Drop(int count)
    {
        while (count-- > 0 && _clients.Count > 0)
        {
            _clients[^1].Dispose();
            _clients.RemoveAt(_clients.Count - 1);
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        Drop(int.MaxValue);
        foreach (var listener in _listeners) listener.Stop();
        _stop.Dispose();
    }
}

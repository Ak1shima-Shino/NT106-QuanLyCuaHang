using System.Net.Sockets;
using System.Diagnostics;
using System.Text.Json;

namespace RetailBalancer;

public sealed class TcpBalancer(Options options)
{
    private readonly ServerPool _pool = new(options);
    private long _received, _sent, _rejected;
    public long Received => Interlocked.Read(ref _received);
    public long Sent => Interlocked.Read(ref _sent);
    public long Rejected => Interlocked.Read(ref _rejected);
    public event Action<string>? Log;
    public System.Net.IPEndPoint? ListeningEndpoint { get; private set; }
    public ServerStatus[] Snapshot() => _pool.Snapshot();

    public void SetAlgorithm(Algorithm algorithm)
    {
        _pool.SetAlgorithm(algorithm);
        Write($"Algorithm {algorithm}");
    }

    public void SetEnabled(int index, bool enabled)
    {
        _pool.SetEnabled(index, enabled);
        Write($"{_pool.Nodes[index].Server.Endpoint} {(enabled ? "ENABLED" : "DRAINING")}");
    }

    private void Write(string message) => Log?.Invoke($"[{DateTime.Now:HH:mm:ss}] {message}");

    public async Task RunAsync(CancellationToken stopping)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var token = lifetime.Token;
        var listener = new TcpListener(options.Endpoint);
        var clients = new List<Task>();
        Task health = Task.CompletedTask;
        try
        {
            try { listener.Start(); }
            catch (SocketException ex)
            {
                throw new IOException($"Cannot listen on {options.Endpoint}: {ex.SocketErrorCode}. " +
                    "Stop the standalone socket server or change Port.", ex);
            }
            await CheckAllAsync(token);
            health = MonitorAsync(token);
            ListeningEndpoint = (System.Net.IPEndPoint)listener.LocalEndpoint;
            Write($"Listening {ListeningEndpoint} {options.Algorithm}");
            long id = 0;
            while (!token.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(token);
                clients.RemoveAll(t => t.IsCompleted);
                clients.Add(HandleAsync(client, ++id, token));
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            listener.Stop();
            ListeningEndpoint = null;
            await lifetime.CancelAsync();
            await Task.WhenAll(clients.Append(health));
        }
    }

    private async Task MonitorAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(options.HealthIntervalMs));
        try
        {
            while (await timer.WaitForNextTickAsync(token))
                await CheckAllAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private Task CheckAllAsync(CancellationToken token) =>
        Task.WhenAll(_pool.Nodes.Select(n => CheckAsync(n, token)));

    private void ReportHealth(Node node, bool healthy, double? latency = null)
    {
        if (_pool.SetHealth(node, healthy, latency))
            Write($"{node.Server.Endpoint} {(healthy ? "ONLINE" : "OFFLINE")}");
    }

    private async Task CheckAsync(Node node, CancellationToken token)
    {
        bool healthy = false;
        long started = Stopwatch.GetTimestamp();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(options.ConnectTimeoutMs);
            var endpoint = node.Server.Endpoint;
            using var probe = new TcpClient(endpoint.AddressFamily);
            await probe.ConnectAsync(endpoint, timeout.Token);
            var stream = probe.GetStream();
            await stream.WriteAsync("{\"type\":\"health\"}\n"u8.ToArray(), timeout.Token);
            var buffer = new byte[512];
            var count = 0;
            while (count < buffer.Length)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(count), timeout.Token);
                if (read == 0) break;
                count += read;
                if (buffer[count - 1] != '\n') continue;
                using var response = JsonDocument.Parse(buffer.AsMemory(0, count));
                var root = response.RootElement;
                healthy = root.ValueKind == JsonValueKind.Object &&
                    root.TryGetProperty("type", out var type) && type.ValueEquals("health") &&
                    root.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.True;
                break;
            }
        }
        catch (Exception e) when (e is SocketException or IOException or OperationCanceledException
            or JsonException or InvalidOperationException) { }
        if (!token.IsCancellationRequested) ReportHealth(node, healthy, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    private async Task HandleAsync(TcpClient client, long id, CancellationToken token)
    {
        using (client)
        try
        {
            var attempted = new HashSet<Node>();
            while (!token.IsCancellationRequested && _pool.Reserve(attempted) is { } node)
            {
                try
                {
                    attempted.Add(node);
                    var endpoint = node.Server.Endpoint;
                    using var upstream = new TcpClient(endpoint.AddressFamily);
                    try
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                        timeout.CancelAfter(options.ConnectTimeoutMs);
                        await upstream.ConnectAsync(endpoint, timeout.Token);
                    }
                    catch (Exception e) when (e is SocketException or OperationCanceledException)
                    {
                        if (token.IsCancellationRequested) return;
                        ReportHealth(node, false);
                        continue;
                    }

                    // Once bytes may have reached a server, never replay them on another.
                    _pool.Connected(node);
                    Write($"#{id} -> {endpoint}");
                    await RelayAsync(client, upstream, token);
                    return;
                }
                finally { _pool.Release(node); }
            }
            if (!token.IsCancellationRequested)
            {
                Interlocked.Increment(ref _rejected);
                Write($"#{id} rejected (all offline, disabled or full)");
            }
        }
        catch (Exception e) when (e is SocketException or IOException or OperationCanceledException
            or InvalidOperationException) { }
        finally { Write($"#{id} closed"); }
    }

    private async Task RelayAsync(TcpClient client, TcpClient upstream, CancellationToken token)
    {
        using var session = CancellationTokenSource.CreateLinkedTokenSource(token);
        var front = client.GetStream();
        var back = upstream.GetStream();
        var upload = CopyAsync(front, back, true, session.Token);
        var download = CopyAsync(back, front, false, session.Token);
        var first = await Task.WhenAny(upload, download);
        if (first == upload && upload.IsCompletedSuccessfully)
        {
            // Preserve a final reply after a client half-close, but bound abandoned watch sessions.
            session.CancelAfter(TimeSpan.FromSeconds(2));
            try { upstream.Client.Shutdown(SocketShutdown.Send); }
            catch (SocketException) { session.Cancel(); }
        }
        else
            session.Cancel();
        await Task.WhenAll(upload, download);
    }

    private async Task CopyAsync(NetworkStream from, NetworkStream to, bool upload, CancellationToken token)
    {
        var buffer = new byte[8192];
        int size;
        while ((size = await from.ReadAsync(buffer, token)) > 0)
        {
            await to.WriteAsync(buffer.AsMemory(0, size), token);
            if (upload) Interlocked.Add(ref _received, size);
            else Interlocked.Add(ref _sent, size);
        }
    }
}

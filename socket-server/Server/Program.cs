using System.Net.Sockets;
using System.Text.Json;
using RetailSocketServer;
using RetailSocketServer.Handlers;
using RetailSocketServer.Services;

if (args.Length > 1)
{
    Console.Error.WriteLine("Usage: Server [path-to-appsettings.json]");
    return 1;
}

using var stopping = new CancellationTokenSource();
ConsoleCancelEventHandler onCancel = (_, e) =>
{
    e.Cancel = true;
    stopping.Cancel();
};
Console.CancelKeyPress += onCancel;

try
{
    var options = ServerOptions.Load(args.Length == 1
        ? Path.GetFullPath(args[0])
        : Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
    using var httpHandler = new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    };
    using var httpClient = new HttpClient(httpHandler)
    {
        Timeout = Timeout.InfiniteTimeSpan,
        MaxResponseContentBufferSize = 16384
    };
    var auth = new WordPressAuthService(httpClient, options);
    var server = new TcpSocketServer(options, new ClientHandler(auth, options));
    await server.RunAsync(stopping.Token);
    return 0;
}
catch (Exception exception) when (exception is IOException or JsonException or SocketException or ArgumentException)
{
    Console.Error.WriteLine($"Khong the khoi dong server: {exception.Message}");
    return 1;
}
finally
{
    Console.CancelKeyPress -= onCancel;
}

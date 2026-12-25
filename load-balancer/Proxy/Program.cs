using RetailBalancer;

if (args.Length > 1)
{
    Console.Error.WriteLine("Usage: Proxy [path-to-appsettings.json]");
    return 1;
}

using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stopping.Cancel(); };
try
{
    var proxy = new TcpBalancer(Options.Load(args.FirstOrDefault()));
    proxy.Log += Console.WriteLine;
    await proxy.RunAsync(stopping.Token);
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

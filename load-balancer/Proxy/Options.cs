using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RetailBalancer;

[JsonConverter(typeof(JsonStringEnumConverter<Algorithm>))]
public enum Algorithm { LeastConnections, RoundRobin }

public sealed record Backend(string Address, int Port, int MaxConnections)
{
    public IPEndPoint Endpoint => new(IPAddress.Parse(Address), Port);
}

public sealed class Options
{
    public string ListenAddress { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 9001;
    public Algorithm Algorithm { get; init; } = Algorithm.LeastConnections;
    public int HealthIntervalMs { get; init; } = 3000;
    public int ConnectTimeoutMs { get; init; } = 1000;
    public required Backend[] Servers { get; init; }
    public IPEndPoint Endpoint => new(IPAddress.Parse(ListenAddress), Port);

    public static Options Load(string? path)
    {
        path ??= Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        var o = JsonSerializer.Deserialize<Options>(File.ReadAllText(path));
        if (o is null || !IPAddress.TryParse(o.ListenAddress, out _) ||
            o.Port is < 1 or > 65535 || o.HealthIntervalMs is < 100 or > 60000 ||
            o.ConnectTimeoutMs is < 100 or > 30000 || !Enum.IsDefined(o.Algorithm) ||
            o.Servers is not { Length: >= 1 and <= 64 })
            throw new InvalidDataException("Invalid proxy configuration.");

        var endpoints = new HashSet<IPEndPoint>();
        foreach (var s in o.Servers)
        {
            if (s is null || !IPAddress.TryParse(s.Address, out var address) ||
                address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) ||
                s.Port is < 1 or > 65535 || s.MaxConnections is < 1 or > 9999 ||
                !endpoints.Add(s.Endpoint) || s.Endpoint.Equals(o.Endpoint) ||
                (s.Port == o.Port && (o.Endpoint.Address.Equals(IPAddress.Any) ||
                                      o.Endpoint.Address.Equals(IPAddress.IPv6Any))))
                throw new InvalidDataException("Invalid, duplicate or recursive socket server endpoint.");
        }
        return o;
    }
}

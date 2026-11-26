using System.Net;
using System.Text.Json;

namespace RetailSocketServer;

public sealed class ServerOptions
{
    public string ListenAddress { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 9001;
    public string WordPressPermissionUrl { get; init; } =
        "http://retail-management.test/wp-json/retail/v1/permission-check";
    public int AuthenticationTimeoutSeconds { get; init; } = 10;
    public int BackendTimeoutSeconds { get; init; } = 5;
    public int IdleTimeoutSeconds { get; init; } = 300;
    public int MaxMessageBytes { get; init; } = 8192;
    public int MaxConnections { get; init; } = 100;

    public static ServerOptions Load(string path)
    {
        var options = JsonSerializer.Deserialize<ServerOptions>(File.ReadAllText(path))
            ?? throw new InvalidDataException("File cau hinh phai la JSON object.");

        if (!IPAddress.TryParse(options.ListenAddress, out _) ||
            options.Port is < 1 or > 65535 ||
            !Uri.TryCreate(options.WordPressPermissionUrl, UriKind.Absolute, out var url) ||
            (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(url.UserInfo) || !string.IsNullOrEmpty(url.Fragment) ||
            options.AuthenticationTimeoutSeconds is < 1 or > 300 ||
            options.BackendTimeoutSeconds is < 1 or > 300 ||
            options.IdleTimeoutSeconds is < 1 or > 86400 ||
            options.MaxMessageBytes is < 256 or > 65536 ||
            options.MaxConnections is < 1 or > 10000)
        {
            throw new InvalidDataException("Cau hinh khong hop le. Xem socket-server/README.md.");
        }

        return options;
    }
}

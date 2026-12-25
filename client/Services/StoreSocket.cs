using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Configuration;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RetailClient.Services
{
    internal static class StoreSocket
    {
        internal static async Task WatchAsync(string token, Action<bool> connected,
            Action<string> changed, Action expired, CancellationToken stopping)
        {
            var host = Environment.GetEnvironmentVariable("RETAIL_SOCKET_HOST")
                ?? ConfigurationManager.AppSettings["RetailSocketHost"];
            int port;
            if (!int.TryParse(Environment.GetEnvironmentVariable("RETAIL_SOCKET_PORT")
                ?? ConfigurationManager.AppSettings["RetailSocketPort"], out port))
                port = 9001;

            while (!stopping.IsCancellationRequested)
            {
                try
                {
                    using (var client = new TcpClient())
                    using (stopping.Register(client.Close))
                    {
                        await WithTimeout(client.ConnectAsync(host, port), client, stopping);
                        using (var stream = client.GetStream())
                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                        using (var writer = new StreamWriter(stream, new UTF8Encoding(false))
                        { AutoFlush = true, NewLine = "\n" })
                        {
                            await writer.WriteLineAsync(JsonConvert.SerializeObject(new { type = "watch", token }));
                            var ready = await ReadAsync(reader, client, stopping);
                            if (IsExpired(ready))
                            {
                                expired();
                                return;
                            }
                            if (ready.Value<bool?>("success") != true)
                                throw new IOException("Không mở được kết nối cập nhật.");

                            connected(true);
                            while (!stopping.IsCancellationRequested)
                            {
                                var message = await ReadAsync(reader, client, stopping);
                                if (IsExpired(message))
                                {
                                    expired();
                                    return;
                                }
                                if (message.Value<bool?>("success") != true)
                                    break;
                                if ((string)message["type"] == "changed")
                                    changed((string)message["code"]);
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException ||
                    ex is JsonException || ex is OperationCanceledException || ex is ArgumentException ||
                    ex is InvalidOperationException)
                {
                    // REST remains available while the socket reconnects.
                }

                if (stopping.IsCancellationRequested)
                    return;
                connected(false);
                try { await Task.Delay(3000, stopping); }
                catch (OperationCanceledException) { return; }
            }
        }

        private static bool IsExpired(JObject message)
        {
            return (string)message["code"] == "invalid_token";
        }

        private static async Task<JObject> ReadAsync(StreamReader reader, TcpClient client, CancellationToken stopping)
        {
            var reading = reader.ReadLineAsync();
            await WithTimeout(reading, client, stopping);
            var line = await reading;
            if (line == null)
                throw new IOException("Máy chủ đã ngắt kết nối.");
            return JObject.Parse(line);
        }

        private static async Task WithTimeout(Task operation, TcpClient client, CancellationToken stopping)
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stopping))
            {
                bool interrupted = await Task.WhenAny(operation, Task.Delay(12000, timeout.Token)) != operation;
                if (interrupted)
                    client.Close();
                timeout.Cancel();
                try { await operation; }
                catch (NullReferenceException ex) when (interrupted || stopping.IsCancellationRequested)
                {
                    // .NET Framework EndConnect can dereference a socket closed by the cancellation callback.
                    throw new IOException("Kết nối đã đóng trong khi chờ máy chủ.", ex);
                }
            }
        }
    }
}

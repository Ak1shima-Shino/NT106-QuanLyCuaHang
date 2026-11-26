using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using RetailSocketServer.Models;

namespace RetailSocketServer.Clients;

public sealed class ProtocolException(string message) : Exception(message);

// TCP is a byte stream: one read can contain part of a message or several messages.
public sealed class ClientConnection(TcpClient client, int maxMessageBytes) : IDisposable
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly NetworkStream _stream = client.GetStream();
    private readonly byte[] _readBuffer = new byte[1024];
    private readonly byte[] _messageBuffer = new byte[maxMessageBytes];
    private int _position;
    private int _available;

    public async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        var length = 0;
        while (true)
        {
            if (_position == _available)
            {
                _available = await _stream.ReadAsync(_readBuffer, cancellationToken);
                _position = 0;
                if (_available == 0)
                {
                    if (length != 0)
                        throw new ProtocolException("Message phai ket thuc bang ky tu xuong dong.");
                    return null;
                }
            }

            var newline = Array.IndexOf(_readBuffer, (byte)'\n', _position, _available - _position);
            var count = (newline < 0 ? _available : newline) - _position;
            if (count > _messageBuffer.Length - length)
                throw new ProtocolException("Message vuot qua kich thuoc cho phep.");

            _readBuffer.AsSpan(_position, count).CopyTo(_messageBuffer.AsSpan(length));
            length += count;
            _position += count;
            if (newline < 0)
                continue;

            _position++; // Consume LF, preserving any following messages in the buffer.
            if (length > 0 && _messageBuffer[length - 1] == '\r')
                length--;

            try
            {
                return Utf8.GetString(_messageBuffer, 0, length);
            }
            catch (DecoderFallbackException)
            {
                throw new ProtocolException("Message phai dung UTF-8 hop le.");
            }
        }
    }

    public async Task SendAsync(ServerMessage message, CancellationToken cancellationToken)
    {
        // A stalled receiver must not keep a connection slot indefinitely.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message) + "\n");
        await _stream.WriteAsync(bytes, timeout.Token);
    }

    public void Dispose() => client.Dispose();
}

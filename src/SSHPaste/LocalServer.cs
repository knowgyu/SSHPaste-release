using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using SSHPaste.Core;

namespace SSHPaste;

internal sealed class LocalServer : IDisposable
{
    readonly TcpListener listener = new(IPAddress.Loopback, 0);
    readonly Func<Func<byte[]?>, Task<byte[]?>> dispatch;
    readonly Func<bool> paused, terminal;
    readonly Func<byte[]?> read;
    readonly Action<int> notice; // 보낸 크기, 아니면 아래 값
    public const int NotTerminal = 0, NoImage = -1;
    readonly SemaphoreSlim slots = new(8);
    public string Token { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    public LocalServer(Func<Func<byte[]?>, Task<byte[]?>> dispatch, Func<bool> paused,
        Func<bool> terminal, Func<byte[]?> read, Action<int> notice)
    {
        (this.dispatch, this.paused, this.terminal, this.read, this.notice) =
            (dispatch, paused, terminal, read, notice);
        listener.Start();
        _ = Accept();
    }

    async Task Accept()
    {
        try
        {
            while (true)
            {
                var client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                if (slots.Wait(0)) _ = Handle(client);
                else client.Dispose();
            }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException) { }
    }

    async Task Handle(TcpClient client)
    {
        using var connection = client;
        using var limit = new CancellationTokenSource(2900);
        var ct = limit.Token;
        try
        {
            using var stream = client.GetStream();
            var header = new byte[4096];
            int n = 0;
            do
            {
                int count = await stream.ReadAsync(header.AsMemory(n), ct);
                if (count == 0) return;
                n += count;
            } while (!header.AsSpan(0,n).EndsWith("\r\n\r\n"u8));

            var lines = Encoding.ASCII.GetString(header,0,n).Split("\r\n");
            bool image = lines[0] == "GET /image HTTP/1.0";
            if (!image && lines[0] != "GET /targets HTTP/1.0") return;
            const string field = "X-SSHPaste-Token:";
            var tokens = lines.Where(s => s.StartsWith(field, StringComparison.OrdinalIgnoreCase)).ToArray();
            bool valid = tokens.Length == 1 && CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(tokens[0][field.Length..].Trim()), Encoding.ASCII.GetBytes(Token));
            int status = Response.Status(valid, false, true, false);
            byte[] body = [];
            if (valid)
            {
                var png = await dispatch(() =>
                {
                    if (ct.IsCancellationRequested) return null;
                    bool stopped = paused();
                    bool foreground = !stopped && terminal();
                    if (!stopped && !foreground) notice(NotTerminal);
                    if (Response.Status(valid, stopped, foreground, true) != 200) return null;
                    var data = read();
                    if (data is not { Length: > 0 }) notice(NoImage);
                    return data;
                }).WaitAsync(ct);
                status = Response.Status(valid, false, true, png is { Length: > 0 });
                if (status == 200) body = image ? png! : "TARGETS\nimage/png\n"u8.ToArray();
            }
            string reason = status switch { 200 => "OK", 204 => "No Content", _ => "Forbidden" };
            string type = image ? "image/png" : "text/plain";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                $"HTTP/1.0 {status} {reason}\r\nConnection: close\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\n\r\n"), ct);
            await stream.WriteAsync(body, ct);
            if (image && status == 200) notice(body.Length);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or InvalidOperationException or SocketException) { }
        finally { slots.Release(); }
    }

    public void Dispose() => listener.Stop();
}

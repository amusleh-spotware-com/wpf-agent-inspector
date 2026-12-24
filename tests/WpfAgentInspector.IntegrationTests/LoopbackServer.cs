using System.IO;
using System.Net;
using System.Net.Sockets;

namespace WpfAgentInspector.IntegrationTests;

internal sealed class LoopbackServer : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly int port;

    public LoopbackServer()
    {
        listener.Start();
        port = ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public Uri Address(string path, string query = "", string user = "") =>
        new UriBuilder("http", "127.0.0.1", port, path, query) { UserName = user }.Uri;

    public Task<TcpClient> AcceptAsync(CancellationToken cancellationToken) => listener.AcceptTcpClientAsync(cancellationToken).AsTask();

    public async Task<string> AnswerAsync(string status, CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, leaveOpen: true);
        var request = new List<string>();

        while (await reader.ReadLineAsync(cancellationToken) is { Length: > 0 } line)
            request.Add(line);

        await using var writer = new StreamWriter(stream, leaveOpen: true) { NewLine = "\r\n" };
        await writer.WriteAsync(("HTTP/1.1 " + status + "\r\nContent-Length: 0\r\nConnection: close\r\n\r\n").AsMemory(), cancellationToken);
        await writer.FlushAsync(cancellationToken);

        return string.Join('\n', request);
    }

    public void Dispose() => listener.Dispose();
}

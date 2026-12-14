using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// A web page served on the runner itself, with Open Graph tags, for link previews to fetch without the internet.
/// </summary>
public sealed class LocalPage : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly string _html;

    public LocalPage(string title, string description)
    {
        _html = $"<html><head><meta property=\"og:title\" content=\"{title}\"><meta property=\"og:description\" content=\"{description}\"></head><body>{title}</body></html>";
        _listener.Start();
        _ = ServeAsync();
    }

    public string Url => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/launch";

    private async Task ServeAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
            await using var stream = client.GetStream();
            var buffer = new byte[4096];
            await stream.ReadAsync(buffer, _stop.Token);
            var body = Encoding.UTF8.GetBytes(_html);
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(head, _stop.Token);
            await stream.WriteAsync(body, _stop.Token);
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
    }
}

using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Evaluation.ApiVersionProbe;

/// <summary>One HTTP request as it arrived on the wire.</summary>
public sealed record CapturedRequest(string Method, string RawTarget, string Body);

/// <summary>
/// A minimal HTTP/1.1 server on the loopback interface, used as a stand-in for the
/// Azure OpenAI endpoint.
///
/// It exists so the SDK's real request - URI, api-version query parameter and
/// serialised JSON body - can be read off the wire WITHOUT a call ever reaching
/// Azure. A raw TcpListener is used rather than HttpListener because HttpListener
/// needs a URL ACL reservation on Windows, which this must not require.
///
/// The responder decides what to send back, which is how the retry behaviour of
/// AiEvaluationService is measured: return malformed JSON and count the requests.
/// </summary>
public sealed class CaptureServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;
    private readonly List<CapturedRequest> _requests = new();
    private readonly object _gate = new();

    /// <summary>Given the 1-based request number, returns the status code and body to reply with.</summary>
    private readonly Func<int, (int Status, string Body)> _responder;

    public CaptureServer(Func<int, (int Status, string Body)> responder)
    {
        _responder = responder;

        // Port 0 lets the OS pick a free port, so the probe never collides with
        // anything already listening.
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();

        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    public int Port { get; }

    public string Endpoint => $"http://127.0.0.1:{Port}/";

    public IReadOnlyList<CapturedRequest> Requests
    {
        get { lock (_gate) return _requests.ToList(); }
    }

    public int RequestCount
    {
        get { lock (_gate) return _requests.Count; }
    }

    public void Reset()
    {
        lock (_gate) _requests.Clear();
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_cts.Token);
            }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }

            // Handled inline rather than fanned out: the harness issues its calls
            // sequentially, and serialising them keeps the request numbering that
            // the responder depends on deterministic.
            try
            {
                await HandleAsync(client);
            }
            catch
            {
                // A dropped connection is not interesting here; the captured
                // requests are what matter.
            }
            finally
            {
                client.Dispose();
            }
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        using var stream = client.GetStream();

        var header = new MemoryStream();
        var buffer = new byte[8192];
        var headerEnd = -1;

        // --- read until the end of the headers ---
        while (headerEnd < 0)
        {
            var read = await stream.ReadAsync(buffer, _cts.Token);
            if (read == 0) return;

            header.Write(buffer, 0, read);
            headerEnd = IndexOfDoubleCrlf(header.GetBuffer(), (int)header.Length);
        }

        var all = header.GetBuffer();
        var headerText = Encoding.ASCII.GetString(all, 0, headerEnd);
        var lines = headerText.Split("\r\n");
        var requestLine = lines[0].Split(' ');

        var method = requestLine.Length > 0 ? requestLine[0] : "?";
        var rawTarget = requestLine.Length > 1 ? requestLine[1] : "?";

        var contentLength = 0;
        foreach (var line in lines.Skip(1))
        {
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;

            if (line[..colon].Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                int.TryParse(line[(colon + 1)..].Trim(), out contentLength);
        }

        // --- read the body ---
        var bodyStart = headerEnd + 4;
        var body = new MemoryStream();
        body.Write(all, bodyStart, (int)header.Length - bodyStart);

        while (body.Length < contentLength)
        {
            var read = await stream.ReadAsync(buffer, _cts.Token);
            if (read == 0) break;
            body.Write(buffer, 0, read);
        }

        int requestNumber;
        lock (_gate)
        {
            _requests.Add(new CapturedRequest(
                method, rawTarget,
                Encoding.UTF8.GetString(body.GetBuffer(), 0, (int)body.Length)));

            requestNumber = _requests.Count;
        }

        // --- reply ---
        var (status, responseBody) = _responder(requestNumber);
        var bodyBytes = Encoding.UTF8.GetBytes(responseBody);

        var responseHeader =
            $"HTTP/1.1 {status} {ReasonPhrase(status)}\r\n" +
            "Content-Type: application/json\r\n" +
            $"Content-Length: {bodyBytes.Length}\r\n" +
            "Connection: close\r\n" +
            "\r\n";

        await stream.WriteAsync(Encoding.ASCII.GetBytes(responseHeader), _cts.Token);
        await stream.WriteAsync(bodyBytes, _cts.Token);
        await stream.FlushAsync(_cts.Token);
    }

    private static int IndexOfDoubleCrlf(byte[] data, int length)
    {
        for (var i = 0; i + 3 < length; i++)
        {
            if (data[i] == '\r' && data[i + 1] == '\n' &&
                data[i + 2] == '\r' && data[i + 3] == '\n')
                return i;
        }

        return -1;
    }

    private static string ReasonPhrase(int status) => status switch
    {
        200 => "OK",
        429 => "Too Many Requests",
        500 => "Internal Server Error",
        _ => "Unknown"
    };

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();

        try { await _acceptLoop; }
        catch { /* shutting down */ }

        _cts.Dispose();
    }
}

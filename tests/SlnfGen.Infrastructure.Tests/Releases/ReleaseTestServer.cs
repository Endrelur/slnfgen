using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// A small HTTP/1.1 server on the loopback address, so that the release feed is tested over a real socket. Each response
/// closes its connection. A test serves a path with a response, which may redirect, stall, or lie about its length.
/// </summary>
internal sealed class ReleaseTestServer : IDisposable
{
    private readonly TcpListener listener;
    private readonly ConcurrentDictionary<string, ServedResponse> routes = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> requests = new();
    private readonly CancellationTokenSource stopping = new();
    private readonly Task acceptLoop;

    /// <summary>
    /// Starts the server on a free port of the loopback address.
    /// </summary>
    public ReleaseTestServer()
    {
        listener = new TcpListener(IPAddress.Loopback, port: 0);
        listener.Start();
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        acceptLoop = Task.Run(AcceptConnections);
    }

    /// <summary>
    /// Gets the port that the server listens on.
    /// </summary>
    public int Port
    {
        get;
    }

    /// <summary>
    /// Gets the address of the server, which is the value a test gives to SLNFGEN_RELEASE_BASE_URL.
    /// </summary>
    public string BaseUrl => $"http://127.0.0.1:{Port}";

    /// <summary>
    /// Gets the request paths that the server received, in the order received. A test checks it to prove that a refused
    /// redirect was never requested.
    /// </summary>
    public string[] RequestedPaths => requests.ToArray();

    /// <summary>
    /// Serves a response for one request path.
    /// </summary>
    /// <param name="path">The path, such as <c>/latest/download/SHA256SUMS</c>.</param>
    /// <param name="response">The response to send.</param>
    public void Serve(string path, ServedResponse response)
    {
        routes[path] = response;
    }

    /// <summary>
    /// Stops the server and waits for its accept loop.
    /// </summary>
    public void Dispose()
    {
        stopping.Cancel();
        listener.Stop();
        try
        {
            acceptLoop.Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
            // The loop ends with a cancellation when the listener stops; the test has already finished.
        }

        stopping.Dispose();
        listener.Dispose();
    }

    private async Task AcceptConnections()
    {
        while (!stopping.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(stopping.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            _ = Task.Run(() => AnswerAsync(client));
        }
    }

    private async Task AnswerAsync(TcpClient client)
    {
        using (client)
        {
            NetworkStream stream = client.GetStream();
            string requestLine = ReadLine(stream);
            while (ReadLine(stream).Length > 0)
            {
                // The headers of the request are not used; the loop only reads them so the client sees a clean close.
            }

            string path = requestLine.Split(' ')[1];
            requests.Enqueue(path);
            ServedResponse response = routes.TryGetValue(path, out ServedResponse? served)
                ? served
                : ServedResponse.Status(404, "not found");
            try
            {
                await WriteAsync(stream, response).ConfigureAwait(false);
            }
            catch (IOException)
            {
                // A client that gave up on a stalled response closes the socket; nothing is left to answer.
            }
        }
    }

    private static async Task WriteAsync(NetworkStream stream, ServedResponse response)
    {
        var head = new StringBuilder();
        head.Append(CultureInfo.InvariantCulture, $"HTTP/1.1 {response.StatusCode} {ReasonPhrase(response.StatusCode)}\r\n");
        foreach (KeyValuePair<string, string> header in response.Headers)
        {
            head.Append(CultureInfo.InvariantCulture, $"{header.Key}: {header.Value}\r\n");
        }

        if (response.SendContentLength)
        {
            head.Append(CultureInfo.InvariantCulture, $"Content-Length: {response.Body.Length}\r\n");
        }

        head.Append("Connection: close\r\n\r\n");
        byte[] headBytes = Encoding.ASCII.GetBytes(head.ToString());
        await stream.WriteAsync(headBytes).ConfigureAwait(false);

        if (response.StallAfterFirstByte is TimeSpan stall && response.Body.Length > 0)
        {
            await stream.WriteAsync(response.Body.AsMemory(0, 1)).ConfigureAwait(false);
            await stream.FlushAsync().ConfigureAwait(false);
            await Task.Delay(stall).ConfigureAwait(false);
            return;
        }

        if (response.ByteInterval is TimeSpan interval)
        {
            foreach (byte value in response.Body)
            {
                await stream.WriteAsync(new[] { value }).ConfigureAwait(false);
                await stream.FlushAsync().ConfigureAwait(false);
                await Task.Delay(interval).ConfigureAwait(false);
            }

            return;
        }

        await stream.WriteAsync(response.Body).ConfigureAwait(false);
        await stream.FlushAsync().ConfigureAwait(false);
    }

    private static string ReadLine(NetworkStream stream)
    {
        var line = new StringBuilder();
        int next;
        while ((next = stream.ReadByte()) >= 0 && next != '\n')
        {
            if (next != '\r')
            {
                line.Append((char)next);
            }
        }

        return line.ToString();
    }

    private static string ReasonPhrase(int status)
    {
        return status switch
        {
            200 => "OK",
            302 => "Found",
            404 => "Not Found",
            503 => "Service Unavailable",
            _ => "Status",
        };
    }
}

using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Morphogenesis.Console.Serving;

/// <summary>
/// Request handled by <see cref="HttpServer"/>.
/// </summary>
public sealed class HttpRequest
{
    public string Method { get; set; } = "GET";

    /// <summary>Decoded path without the query string, always starting with '/'.</summary>
    public string Path { get; set; } = "/";

    /// <summary>Raw query string without the leading '?', may be empty.</summary>
    public string Query { get; set; } = "";

    public byte[]? Body { get; set; }
}

/// <summary>
/// Response returned by the request handler of <see cref="HttpServer"/>.
/// </summary>
public sealed class HttpResponse
{
    public int StatusCode { get; set; } = 200;

    public string ContentType { get; set; } = "application/json";

    public byte[] Body { get; set; } = Array.Empty<byte>();

    public static HttpResponse Json(string json)
    {
        return new HttpResponse { ContentType = "application/json", Body = Encoding.UTF8.GetBytes(json) };
    }

    public static HttpResponse Bytes(int statusCode, string contentType, byte[] body)
    {
        return new HttpResponse { StatusCode = statusCode, ContentType = contentType, Body = body };
    }

    public static HttpResponse Text(int statusCode, string text, string contentType)
    {
        return Bytes(statusCode, contentType, Encoding.UTF8.GetBytes(text));
    }
}

/// <summary>
/// Minimal HTTP server bound to the loopback interface only, used to serve
/// the viewer and its engine API during local development. Requests are
/// dispatched to a synchronous handler callback; connections are handled one
/// at a time on a background thread, which is plenty for a single user.
/// Deliberately based on <see cref="TcpListener"/> (not HttpListener) so no
/// OS-level URL reservation is required.
/// </summary>
public sealed class HttpServer
{
    private const int MaxHeaderBytes = 16 * 1024;

    private const int MaxBodyBytes = 8 * 1024 * 1024;

    private readonly TcpListener _listener;

    private readonly Func<HttpRequest, HttpResponse> _handler;

    private readonly Thread _acceptLoop;

    public HttpServer(int port, Func<HttpRequest, HttpResponse> handler)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
        _handler = handler;
        _acceptLoop = new Thread(AcceptLoop) { IsBackground = true };
    }

    /// <summary>Actual bound port (useful when constructed with port 0).</summary>
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public void Start()
    {
        _listener.Start();
        _acceptLoop.Start();
    }

    private void AcceptLoop()
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = _listener.AcceptTcpClient();
            }
            catch (Exception)
            {
                break;
            }
            try
            {
                HandleClient(client);
            }
            catch (Exception)
            {
                // A failed connection must never take the server down.
            }
            finally
            {
                client.Close();
            }
        }
    }

    private void HandleClient(TcpClient client)
    {
        using NetworkStream stream = client.GetStream();
        HttpRequest? request = ParseRequest(stream);
        if (request == null)
        {
            WriteResponse(stream, HttpResponse.Text(400, "Bad request.\n", "text/plain"));
            return;
        }
        HttpResponse response;
        try
        {
            response = _handler(request);
        }
        catch (Exception e)
        {
            response = HttpResponse.Text(500, $"Server error: {e.Message}\n", "text/plain");
        }
        WriteResponse(stream, response);
    }

    private static HttpRequest? ParseRequest(NetworkStream stream)
    {
        var header = new List<byte>(4096);
        while (true)
        {
            int found = IndexOfHeaderEnd(header);
            if (found >= 0)
            {
                break;
            }
            if (header.Count > MaxHeaderBytes)
            {
                return null;
            }
            int value = stream.ReadByte();
            if (value < 0)
            {
                return null;
            }
            header.Add((byte)value);
        }
        int headerLength = IndexOfHeaderEnd(header);
        string headerText = Encoding.ASCII.GetString(header.ToArray(), 0, headerLength);
        string[] lines = headerText.Split("\r\n");
        string[] requestLine = lines[0].Split(' ');
        if (requestLine.Length != 3)
        {
            return null;
        }
        var request = new HttpRequest
        {
            Method = requestLine[0].ToUpperInvariant()
        };
        string target = requestLine[1];
        int queryStart = target.IndexOf('?');
        request.Path = Uri.UnescapeDataString(queryStart >= 0 ? target[..queryStart] : target);
        request.Query = queryStart >= 0 ? target[(queryStart + 1)..] : "";
        int contentLength = 0;
        foreach (string line in lines.Skip(1))
        {
            int colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }
            string name = line[..colon].Trim();
            if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
            {
                int.TryParse(line[(colon + 1)..].Trim(), out contentLength);
            }
        }
        if (contentLength < 0 || contentLength > MaxBodyBytes)
        {
            return null;
        }
        if (contentLength > 0)
        {
            var body = new byte[contentLength];
            int offset = header.Count - headerLength - 4;
            int fromHeader = Math.Min(Math.Max(offset, 0), contentLength);
            header.CopyTo(headerLength + 4, body, 0, fromHeader);
            int total = fromHeader;
            while (total < contentLength)
            {
                int value = stream.ReadByte();
                if (value < 0)
                {
                    return null;
                }
                body[total++] = (byte)value;
            }
            request.Body = body;
        }
        return request;
    }

    private static int IndexOfHeaderEnd(List<byte> buffer)
    {
        for (int i = 0; i + 4 <= buffer.Count; i++)
        {
            if (buffer[i] == 13 && buffer[i + 1] == 10 && buffer[i + 2] == 13 && buffer[i + 3] == 10)
            {
                return i;
            }
        }
        return -1;
    }

    private static void WriteResponse(NetworkStream stream, HttpResponse response)
    {
        string reason = response.StatusCode switch
        {
            200 => "OK",
            400 => "Bad Request",
            404 => "Not Found",
            405 => "Method Not Allowed",
            _ => "Error"
        };
        string header = $"HTTP/1.1 {response.StatusCode} {reason}\r\n"
            + $"Content-Type: {response.ContentType}\r\n"
            + $"Content-Length: {response.Body.Length}\r\n"
            + "Connection: close\r\n\r\n";
        byte[] headerBytes = Encoding.ASCII.GetBytes(header);
        stream.Write(headerBytes, 0, headerBytes.Length);
        stream.Write(response.Body, 0, response.Body.Length);
        stream.Flush();
    }
}

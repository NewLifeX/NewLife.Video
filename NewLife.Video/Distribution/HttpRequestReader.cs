using System.Net.Sockets;
using System.Text;

namespace NewLife.Video.Distribution;

/// <summary>轻量 HTTP 请求</summary>
internal sealed class HttpRequest
{
    public String Method { get; init; }

    public String Path { get; init; }

    public String Version { get; init; }

    public Dictionary<String, String> Headers { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>轻量 HTTP 请求读取器。仅解析请求行与请求头，不读取请求体</summary>
internal static class HttpRequestReader
{
    /// <summary>读取一个 HTTP 请求</summary>
    /// <param name="stream">网络流</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>请求；连接关闭时返回 null</returns>
    public static async Task<HttpRequest> ReadAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var buffer = new Byte[4096];
        var builder = new StringBuilder();
        var end = -1;

        while (end < 0)
        {
            var read = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
            if (read <= 0) return null;

            builder.Append(Encoding.ASCII.GetString(buffer, 0, read));
            if (builder.Length > 16 * 1024) return null;

            end = builder.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal);
        }

        var text = builder.ToString();
        var lines = text[..end].Split("\r\n");
        if (lines.Length == 0) return null;

        var requestLine = lines[0].Split(' ');
        if (requestLine.Length < 2) return null;

        var request = new HttpRequest
        {
            Method = requestLine[0].ToUpperInvariant(),
            Path = requestLine[1],
            Version = requestLine.Length > 2 ? requestLine[2] : "HTTP/1.1",
        };

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Length == 0) break;

            var colon = line.IndexOf(':');
            if (colon <= 0) continue;

            request.Headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
        }

        return request;
    }
}

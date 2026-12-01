using NewLife.Video.Flv;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NewLife.Video.Distribution;

/// <summary>轻量 HTTP-FLV 服务端。通过 HTTP chunked 输出 FLV 流</summary>
/// <remarks>
/// 路由：<c>GET {prefix}{streamId}.flv</c>，默认前缀 <c>/live/</c>。
/// 单进程内可同时服务多个流；每个客户端独立订阅与 FLV 封装。
/// 默认只监听回环地址，供本机或反向代理使用；跨机访问请显式传入监听地址。
/// </remarks>
public class HttpFlvServer : IDisposable
{
    private readonly StreamHub _hub;
    private readonly IPAddress _address;
    private readonly Int32 _requestedPort;
    private readonly String _prefix;

    private TcpListener _listener;
    private CancellationTokenSource _cts;
    private Task _acceptTask;
    private Boolean _disposed;

    /// <summary>实际监听端口。启动前为构造时传入的端口</summary>
    public Int32 Port { get; private set; }

    /// <summary>路由前缀</summary>
    public String Prefix => _prefix;

    /// <summary>是否正在运行</summary>
    public Boolean IsRunning => _cts != null && !_cts.IsCancellationRequested;

    /// <summary>创建 HTTP-FLV 服务端</summary>
    /// <param name="hub">流分发中心</param>
    /// <param name="port">监听端口，0 表示随机端口</param>
    /// <param name="address">监听地址，默认回环地址</param>
    /// <param name="prefix">路由前缀，默认 <c>/live/</c></param>
    public HttpFlvServer(StreamHub hub, Int32 port = 8080, IPAddress address = null, String prefix = "/live/")
    {
        _hub = hub ?? throw new ArgumentNullException(nameof(hub));
        _requestedPort = port;
        _address = address ?? IPAddress.Loopback;
        _prefix = NormalizePrefix(prefix);
        Port = port;
    }

    /// <summary>启动服务</summary>
    public void Start()
    {
        if (IsRunning) return;

        _cts = new CancellationTokenSource();
        _listener = new TcpListener(_address, _requestedPort);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptTask = Task.Run(() => AcceptLoop(_cts.Token));
    }

    /// <summary>停止服务</summary>
    public void Stop()
    {
        var cts = _cts;
        _cts = null;
        if (cts == null) return;

        cts.Cancel();
        try { _listener?.Stop(); } catch { }
        try { _acceptTask?.Wait(2000); } catch { }

        cts.Dispose();
        _listener = null;
        _acceptTask = null;
    }

    /// <summary>释放服务</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }

    private async Task AcceptLoop(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleClientAsync(client, cancellationToken), CancellationToken.None);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = 5000;
                client.SendTimeout = 15000;

                using var stream = client.GetStream();
                var request = await HttpRequestReader.ReadAsync(stream, cancellationToken).ConfigureAwait(false);
                if (request == null) return;

                if (request.Method == "OPTIONS")
                {
                    WriteResponse(stream, "204 No Content", null, cors: true);
                    return;
                }

                if (request.Method != "GET")
                {
                    WriteResponse(stream, "405 Method Not Allowed", "Method Not Allowed", cors: true, contentType: "text/plain");
                    return;
                }

                var path = request.Path.Split('?')[0];
                if (!path.StartsWith(_prefix, StringComparison.Ordinal) ||
                    !path.EndsWith(".flv", StringComparison.OrdinalIgnoreCase))
                {
                    WriteResponse(stream, "404 Not Found", "Not Found", cors: true, contentType: "text/plain");
                    return;
                }

                var streamId = Uri.UnescapeDataString(path[_prefix.Length..^4]);
                if (streamId.Length == 0)
                {
                    WriteResponse(stream, "404 Not Found", "Not Found", cors: true, contentType: "text/plain");
                    return;
                }

                var info = await WaitForInfoAsync(streamId, cancellationToken).ConfigureAwait(false);
                if (info == null)
                {
                    WriteResponse(stream, "404 Not Found", "Stream Not Found", cors: true, contentType: "text/plain");
                    return;
                }
                if (!info.IsReady)
                {
                    WriteResponse(stream, "503 Service Unavailable", "Stream Not Ready", cors: true, contentType: "text/plain");
                    return;
                }

                using var subscription = _hub.Subscribe(streamId, 64);
                if (subscription == null)
                {
                    WriteResponse(stream, "404 Not Found", "Stream Not Found", cors: true, contentType: "text/plain");
                    return;
                }

                var headers = new StringBuilder();
                headers.Append("HTTP/1.1 200 OK\r\n");
                headers.Append("Content-Type: video/x-flv\r\n");
                headers.Append("Cache-Control: no-cache\r\n");
                headers.Append("Access-Control-Allow-Origin: *\r\n");
                headers.Append("Transfer-Encoding: chunked\r\n");
                headers.Append("Connection: keep-alive\r\n");
                headers.Append("\r\n");
                WriteAscii(stream, headers.ToString());

                using var chunked = new ChunkedStream(stream, leaveOpen: true);
                using var muxer = new FlvMuxer(chunked, leaveOpen: false);
                muxer.WriteHeader(info.Width, info.Height, info.CodecType, info.FrameRate);
                muxer.WriteVideoConfig(info.VideoConfig);
                muxer.Flush();

                var started = false;
                while (!cancellationToken.IsCancellationRequested)
                {
                    using var frame = await subscription.ReadAsync(cancellationToken).ConfigureAwait(false);
                    if (frame == null) break;

                    if (!started && !frame.IsKeyFrame) continue;
                    started = true;

                    muxer.WriteVideo(frame);
                    muxer.Flush();
                }
            }
            catch
            {
                // 客户端断开或写超时，结束该连接
            }
        }
    }

    private async Task<StreamInfo> WaitForInfoAsync(String streamId, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!cancellationToken.IsCancellationRequested)
        {
            var info = _hub.GetInfo(streamId);
            if (info == null) return null;
            if (info.IsReady) return info;
            if (DateTime.UtcNow >= deadline) return info;

            try
            {
                await Task.Delay(50, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
        }

        return null;
    }

    private static void WriteResponse(NetworkStream stream, String status, String body, Boolean cors, String contentType = null)
    {
        Byte[] data = body == null ? [] : Encoding.ASCII.GetBytes(body);
        var builder = new StringBuilder();
        builder.Append($"HTTP/1.1 {status}\r\n");
        if (contentType != null) builder.Append($"Content-Type: {contentType}\r\n");
        if (cors)
        {
            builder.Append("Access-Control-Allow-Origin: *\r\n");
            builder.Append("Access-Control-Allow-Methods: GET, OPTIONS\r\n");
            builder.Append("Access-Control-Allow-Headers: *\r\n");
        }
        builder.Append($"Content-Length: {data.Length}\r\n");
        builder.Append("Connection: close\r\n");
        builder.Append("\r\n");

        var header = Encoding.ASCII.GetBytes(builder.ToString());
        stream.Write(header, 0, header.Length);
        if (data.Length > 0) stream.Write(data, 0, data.Length);
        stream.Flush();
    }

    private static void WriteAscii(NetworkStream stream, String text)
    {
        var data = Encoding.ASCII.GetBytes(text);
        stream.Write(data, 0, data.Length);
        stream.Flush();
    }

    private static String NormalizePrefix(String prefix)
    {
        if (String.IsNullOrEmpty(prefix)) return "/live/";
        if (!prefix.StartsWith("/")) prefix = "/" + prefix;
        if (!prefix.EndsWith("/")) prefix += "/";
        return prefix;
    }
}

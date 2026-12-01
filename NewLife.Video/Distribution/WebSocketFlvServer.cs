using NewLife.Video.Flv;
using NewLife.Video.Streaming;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NewLife.Video.Distribution;

/// <summary>把写入数据按 WebSocket 二进制帧发送的输出流</summary>
internal sealed class WebSocketTagStream : Stream
{
    private readonly NetworkStream _stream;
    private readonly MemoryStream _buffer = new();
    private Boolean _closed;

    public WebSocketTagStream(NetworkStream stream)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
    }

    public override Boolean CanRead => false;

    public override Boolean CanSeek => false;

    public override Boolean CanWrite => true;

    public override Int64 Length => throw new NotSupportedException();

    public override Int64 Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
        if (_buffer.Length > 0)
        {
            var data = _buffer.ToArray();
            _buffer.SetLength(0);
            WebSocketHelper.SendBinaryFrame(_stream, data);
        }
        _stream.Flush();
    }

    public override Int32 Read(Byte[] buffer, Int32 offset, Int32 count) => throw new NotSupportedException();

    public override Int64 Seek(Int64 offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(Int64 value) => throw new NotSupportedException();

    public override void Write(Byte[] buffer, Int32 offset, Int32 count)
    {
        if (_closed || count <= 0) return;
        _buffer.Write(buffer, offset, count);
    }

    public void SendClose()
    {
        if (_closed) return;
        _closed = true;
        try
        {
            _stream.Write([0x88, 0x00], 0, 2);
            _stream.Flush();
        }
        catch { }
    }

    protected override void Dispose(Boolean disposing)
    {
        if (disposing)
        {
            try { Flush(); } catch { }
            SendClose();
            _buffer.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>轻量 WebSocket-FLV 服务端。通过 WebSocket 二进制帧推送 FLV 标签</summary>
/// <remarks>
/// 路由：<c>GET {prefix}{streamId}</c>，默认前缀 <c>/ws-live/</c>。
/// 握手成功后先发送 FLV 头/元数据/序列头，再逐帧发送 FLV 标签。
/// 默认只监听回环地址；跨机访问请显式传入监听地址。
/// </remarks>
public class WebSocketFlvServer : IDisposable
{
    private readonly StreamHub _hub;
    private readonly IPAddress _address;
    private readonly Int32 _requestedPort;
    private readonly String _prefix;

    private TcpListener _listener;
    private CancellationTokenSource _cts;
    private Task _acceptTask;
    private Boolean _disposed;

    /// <summary>实际监听端口</summary>
    public Int32 Port { get; private set; }

    /// <summary>路由前缀</summary>
    public String Prefix => _prefix;

    /// <summary>是否正在运行</summary>
    public Boolean IsRunning => _cts != null && !_cts.IsCancellationRequested;

    /// <summary>创建 WebSocket-FLV 服务端</summary>
    /// <param name="hub">流分发中心</param>
    /// <param name="port">监听端口，0 表示随机端口</param>
    /// <param name="address">监听地址，默认回环地址</param>
    /// <param name="prefix">路由前缀，默认 <c>/ws-live/</c></param>
    public WebSocketFlvServer(StreamHub hub, Int32 port = 8081, IPAddress address = null, String prefix = "/ws-live/")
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

                if (!WebSocketHelper.PerformHandshake(client, out var path, 5000)) return;

                path = path.Split('?')[0];
                if (!path.StartsWith(_prefix, StringComparison.Ordinal)) return;

                var streamId = Uri.UnescapeDataString(path[_prefix.Length..].Trim('/'));
                if (streamId.Length == 0) return;

                var info = await WaitForInfoAsync(streamId, cancellationToken).ConfigureAwait(false);
                if (info == null || !info.IsReady) return;

                using var subscription = _hub.Subscribe(streamId, 64);
                if (subscription == null) return;

                var stream = client.GetStream();
                using var wsStream = new WebSocketTagStream(stream);
                using var muxer = new FlvMuxer(wsStream, leaveOpen: true);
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

    private static String NormalizePrefix(String prefix)
    {
        if (String.IsNullOrEmpty(prefix)) return "/ws-live/";
        if (!prefix.StartsWith("/")) prefix = "/" + prefix;
        if (!prefix.EndsWith("/")) prefix += "/";
        return prefix;
    }
}

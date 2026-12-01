using NewLife.Log;

namespace NewLife.Video.Streaming;

/// <summary>RTSP→WebSocket 桥接服务。拉取 RTSP 摄像头流，转封装为 fMP4 分段并通过 WebSocket 推送给浏览器</summary>
/// <remarks>
/// 解决浏览器无法直接播放 RTSP 的问题：内部组合 <see cref="RtspClient"/> 与 <see cref="Fmp4WebSocketStreamer"/>，
/// 断线后按 <see cref="ReconnectDelay"/> 自动重连。浏览器端通过 WebSocket 接收 fMP4 分段并用 Media Source Extensions 播放。
/// </remarks>
public class RtspToWebSocketBridge : IDisposable
{
    private readonly Fmp4WebSocketStreamer _streamer;
    private CancellationTokenSource _cts;
    private Task _loop;
    private RtspClient _client;
    private volatile Boolean _running;
    private Int64 _frameCount;

    /// <summary>RTSP 地址</summary>
    public String RtspUrl { get; }

    /// <summary>RTSP 用户名</summary>
    public String Username { get; }

    /// <summary>RTSP 密码</summary>
    public String Password { get; }

    /// <summary>WebSocket 监听端口</summary>
    public Int32 Port { get; }

    /// <summary>fMP4 元数据宽度（默认 1920）</summary>
    public Int32 Width { get; set; } = 1920;

    /// <summary>fMP4 元数据高度（默认 1080）</summary>
    public Int32 Height { get; set; } = 1080;

    /// <summary>fMP4 元数据帧率（默认 30）</summary>
    public Double FrameRate { get; set; } = 30;

    /// <summary>断线重连间隔（毫秒，默认 2000）</summary>
    public Int32 ReconnectDelay { get; set; } = 2000;

    /// <summary>是否正在运行</summary>
    public Boolean IsRunning => _running;

    /// <summary>已连接的 WebSocket 客户端数</summary>
    public Int32 ClientCount => _streamer.ClientCount;

    /// <summary>已推送帧数</summary>
    public Int64 FrameCount => _frameCount;

    /// <summary>最近一次错误信息</summary>
    public String LastError { get; private set; }

    /// <summary>创建 RTSP→WebSocket 桥接服务</summary>
    /// <param name="rtspUrl">RTSP 地址</param>
    /// <param name="port">WebSocket 监听端口</param>
    /// <param name="username">RTSP 用户名，可为 null</param>
    /// <param name="password">RTSP 密码，可为 null</param>
    /// <exception cref="ArgumentNullException">RTSP 地址为空</exception>
    public RtspToWebSocketBridge(String rtspUrl, Int32 port = 8080, String username = null, String password = null)
    {
        if (rtspUrl == null) throw new ArgumentNullException(nameof(rtspUrl));

        RtspUrl = rtspUrl;
        Port = port;
        Username = username;
        Password = password;
        _streamer = new Fmp4WebSocketStreamer(port);
    }

    /// <summary>启动桥接服务（WebSocket 监听 + RTSP 拉流）</summary>
    public void Start()
    {
        if (_running) return;

        _running = true;
        _streamer.Start();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _loop = Task.Run(() => ReceiveLoop(token), token);
    }

    /// <summary>停止桥接服务</summary>
    public void Stop()
    {
        if (!_running) return;

        _running = false;
        _cts?.Cancel();

        // 关闭活动连接，打断阻塞中的读帧
        try
        {
            _client?.Dispose();
        }
        catch { }

        try
        {
            _loop?.Wait(2000);
        }
        catch { }

        _cts?.Dispose();
        _cts = null;
        _loop = null;
        _streamer.Stop();
    }

    /// <summary>释放资源</summary>
    public void Dispose() => Stop();

    #region 辅助
    /// <summary>拉流循环：连接成功后持续读帧推送，异常或断流后按间隔重连</summary>
    private async Task ReceiveLoop(CancellationToken token)
    {
        while (_running && !token.IsCancellationRequested)
        {
            RtspClient client = null;
            try
            {
                client = new RtspClient(RtspUrl, Username, Password);
                _client = client;
                if (!await client.ConnectAsync().ConfigureAwait(false)) break;
                await client.SetupAsync().ConfigureAwait(false);
                await client.PlayAsync().ConfigureAwait(false);
                LastError = null;

                while (_running && !token.IsCancellationRequested)
                {
                    var packet = await client.ReadFrameAsync(token).ConfigureAwait(false);
                    if (packet == null) break;

                    _streamer.PushFrame(packet, Width, Height, FrameRate);
                    Interlocked.Increment(ref _frameCount);
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                LastError = ex.Message;
                VideoLog.Write(LogLevel.Warn, "[RTSP]", "RTSP bridge read failed: {0}", ex.Message);
            }
            finally
            {
                client?.Dispose();
                if (ReferenceEquals(_client, client)) _client = null;
            }

            if (!_running || token.IsCancellationRequested) break;

            try
            {
                await Task.Delay(ReconnectDelay, token).ConfigureAwait(false);
            }
            catch
            {
                break;
            }
        }
    }
    #endregion
}

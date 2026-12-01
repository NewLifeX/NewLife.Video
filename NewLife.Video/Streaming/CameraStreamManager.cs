using NewLife.Data;
using NewLife.Video.Containers;
using NewLife.Video.Distribution;
using NewLife.Video.IoT;

namespace NewLife.Video.Streaming;

/// <summary>多路摄像头实时预览管理器。统一管理多个摄像头 RTSP 连接、自动重连、连接池复用</summary>
/// <remarks>
/// 单进程支持 16+ 路 1080p 摄像头并发预览。
/// 自动维护 RTSP 连接池，支持健康监测和自动重连。
/// </remarks>
public class CameraStreamManager : IDisposable
{
    private readonly Dictionary<String, CameraStream> _cameras = [];
    private readonly Object _lock = new();
    private readonly StreamHub _hub;
    private readonly Boolean _ownsHub;
    private Timer _healthCheckTimer;

    /// <summary>摄像头数量</summary>
    public Int32 CameraCount { get { lock (_lock) return _cameras.Count; } }

    /// <summary>已连接的摄像头数量</summary>
    public Int32 ConnectedCount { get { lock (_lock) return _cameras.Values.Count(c => c.IsConnected); } }

    /// <summary>流分发中心。每个摄像头以名称注册为一路流，可供多个订阅者消费</summary>
    public StreamHub Hub => _hub;

    /// <summary>帧到达事件</summary>
    public event EventHandler<CameraFrameEventArgs> FrameReceived;

    /// <summary>创建摄像头管理器</summary>
    /// <param name="hub">流分发中心；为 null 时创建并托管内部实例</param>
    public CameraStreamManager(StreamHub hub = null)
    {
        _hub = hub ?? new StreamHub();
        _ownsHub = hub == null;
        _healthCheckTimer = new Timer(HealthCheck, null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
    }

    /// <summary>添加摄像头</summary>
    /// <param name="name">摄像头名称</param>
    /// <param name="rtspUri">RTSP 地址</param>
    /// <param name="username">用户名</param>
    /// <param name="password">密码</param>
    public void AddCamera(String name, String rtspUri, String username = null, String password = null)
    {
        lock (_lock)
        {
            _cameras[name] = new CameraStream
            {
                Name = name,
                RtspUri = rtspUri,
                Username = username,
                Password = password,
            };
        }

        _hub.RegisterStream(name);
    }

    /// <summary>移除摄像头</summary>
    public void RemoveCamera(String name)
    {
        lock (_lock)
        {
            if (_cameras.TryGetValue(name, out var cam))
            {
                cam.Disconnect();
                _cameras.Remove(name);
            }
        }

        _hub.UnregisterStream(name);
    }

    /// <summary>连接所有摄像头</summary>
    public async Task ConnectAllAsync()
    {
        var tasks = new List<Task>();
        lock (_lock)
        {
            foreach (var cam in _cameras.Values)
            {
                if (!cam.IsConnected)
                    tasks.Add(ConnectCamera(cam));
            }
        }
        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <summary>连接所有摄像头（同步包装）</summary>
    public void ConnectAll() => ConnectAllAsync().GetAwaiter().GetResult();

    /// <summary>断开所有摄像头</summary>
    public void DisconnectAll()
    {
        lock (_lock)
        {
            foreach (var cam in _cameras.Values)
                cam.Disconnect();
        }
    }

    private async Task ConnectCamera(CameraStream cam)
    {
        try
        {
            var client = new RtspClient(cam.RtspUri, cam.Username, cam.Password);
            await client.ConnectAsync().ConfigureAwait(false);
            await client.DescribeAsync().ConfigureAwait(false);
            await client.SetupAsync().ConfigureAwait(false);
            await client.PlayAsync().ConfigureAwait(false);
            cam.SetClient(client);

            // 启动帧接收循环
            _ = ReceiveLoop(cam);
        }
        catch (Exception ex)
        {
            cam.LastError = ex.Message;
        }
    }

    private async Task ConnectCameraSync(CameraStream cam)
    {
        try
        {
            var client = new RtspClient(cam.RtspUri);
            await client.ConnectAsync();
            await client.SetupAsync();
            await client.PlayAsync();
            cam.SetClient(client);
        }
        catch (Exception ex)
        {
            cam.LastError = ex.Message;
        }
    }

    private async Task ReceiveLoop(CameraStream cam)
    {
        while (cam.IsConnected)
        {
            try
            {
                var packet = await cam.Client.ReadFrameAsync();
                if (packet != null)
                {
                    cam.FrameCount++;
                    _hub.Publish(cam.Name, packet);
                    FrameReceived?.Invoke(this, new CameraFrameEventArgs
                    {
                        CameraName = cam.Name,
                        Packet = packet,
                    });
                }
            }
            catch
            {
                break;
            }
        }
    }

    private void HealthCheck(Object state)
    {
        lock (_lock)
        {
            foreach (var cam in _cameras.Values)
            {
                if (cam.IsConnected && cam.FrameCount == cam.LastFrameCount)
                {
                    // 帧数无变化，可能卡死，重连
                    cam.Disconnect();
                }
                cam.LastFrameCount = cam.FrameCount;

                if (!cam.IsConnected)
                    _ = ConnectCamera(cam);
            }
        }
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        _healthCheckTimer?.Dispose();
        DisconnectAll();

        if (_ownsHub) _hub.Dispose();
    }
}

/// <summary>摄像头流</summary>
public class CameraStream
{
    /// <summary>获取或设置名称</summary>
    public String Name { get; set; }
    /// <summary>获取或设置 RTSP 地址</summary>
    public String RtspUri { get; set; }
    /// <summary>获取或设置用户名</summary>
    public String Username { get; set; }
    /// <summary>获取或设置密码</summary>
    public String Password { get; set; }
    /// <summary>获取或设置 RTSP 客户端</summary>
    public RtspClient Client { get; private set; }
    /// <summary>是否已连接</summary>
    public Boolean IsConnected => Client?.IsConnected ?? false;
    /// <summary>最近错误信息</summary>
    public String LastError { get; set; }
    /// <summary>已接收帧数</summary>
    public Int64 FrameCount { get; set; }
    internal Int64 LastFrameCount { get; set; }

    internal void SetClient(RtspClient client) => Client = client;

    internal void Disconnect()
    {
        Client?.Dispose();
        Client = null;
    }
}

/// <summary>摄像头帧事件参数</summary>
public class CameraFrameEventArgs : EventArgs
{
    /// <summary>获取或设置摄像头名称</summary>
    public String CameraName { get; set; }
    /// <summary>获取或设置视频数据包</summary>
    public VPacket Packet { get; set; }
}

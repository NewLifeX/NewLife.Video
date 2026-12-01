using NewLife.Video.Streaming;
using Xunit;

namespace XUnitTest.Streaming;

public class RtspToWebSocketBridgeTests
{
    [Fact(DisplayName = "桥接服务 RTSP 地址为空抛异常")]
    public void Constructor_NullUrl_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new RtspToWebSocketBridge(null));
    }

    [Fact(DisplayName = "桥接服务保存地址与默认元数据")]
    public void Properties_Defaults()
    {
        using var bridge = new RtspToWebSocketBridge("rtsp://127.0.0.1:1/none", 0);

        Assert.Equal("rtsp://127.0.0.1:1/none", bridge.RtspUrl);
        Assert.Equal(1920, bridge.Width);
        Assert.Equal(1080, bridge.Height);
        Assert.Equal(30, bridge.FrameRate);
        Assert.Equal(0, bridge.ClientCount);
        Assert.False(bridge.IsRunning);
    }

    [Fact(DisplayName = "桥接服务可启动与停止")]
    public void StartStop_Lifecycle()
    {
        using var bridge = new RtspToWebSocketBridge("rtsp://127.0.0.1:1/none", 0) { ReconnectDelay = 50 };

        bridge.Start();
        Assert.True(bridge.IsRunning);

        // 重复启动安全
        bridge.Start();
        Assert.True(bridge.IsRunning);

        bridge.Stop();
        Assert.False(bridge.IsRunning);

        // 停止后再次启动
        bridge.Start();
        Assert.True(bridge.IsRunning);

        bridge.Stop();
        Assert.False(bridge.IsRunning);
    }

    [Fact(DisplayName = "桥接服务未启动时停止安全")]
    public void Stop_WhenIdle_Safe()
    {
        using var bridge = new RtspToWebSocketBridge("rtsp://127.0.0.1:1/none", 0);

        bridge.Stop();

        Assert.False(bridge.IsRunning);
        Assert.Equal(0, bridge.FrameCount);
    }
}

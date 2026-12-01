using NewLife;
using NewLife.Video;
using NewLife.Video.Devices;
using Xunit;

namespace XUnitTest.Devices;

public class V4L2BackendTests
{
    [Fact(DisplayName = "V4L2Backend Name 返回 V4L2")]
    public void Name_ReturnsV4L2()
    {
        var backend = new V4L2Backend();
        Assert.Equal("V4L2", backend.Name);
    }

    [Fact(DisplayName = "V4L2Backend EnumerateDevices 返回数组")]
    public void EnumerateDevices_ReturnsArray()
    {
        var backend = new V4L2Backend();
        var devices = backend.EnumerateDevices();

        Assert.NotNull(devices);
        // Windows 上返回空数组，Linux 上返回 /dev/video* 设备列表
    }

    [Fact(DisplayName = "V4L2Backend 非Linux平台创建设备抛NotSupportedException")]
    public void CreateCaptureDevice_NonLinux_Throws()
    {
        if (Runtime.Linux) return;

        var ex = Assert.Throws<NotSupportedException>(() =>
            new V4L2Backend().CreateCaptureDevice("/dev/video0", 640, 480, 30, VideoTypes.YUV420P));

        Assert.Contains("V4L2", ex.Message);
    }

    [Fact(DisplayName = "V4L2Backend 空设备ID返回null")]
    public void CreateCaptureDevice_EmptyId_ReturnsNull()
    {
        var device = new V4L2Backend().CreateCaptureDevice("", 640, 480, 30, VideoTypes.YUV420P);

        Assert.Null(device);
    }

    [Fact(DisplayName = "V4L2Backend Linux上不存在的设备节点返回null")]
    public void CreateCaptureDevice_MissingNode_ReturnsNull()
    {
        if (!Runtime.Linux) return;

        var device = new V4L2Backend().CreateCaptureDevice("/dev/video199", 640, 480, 30, VideoTypes.YUV420P);

        Assert.Null(device);
    }

    [Fact(DisplayName = "V4L2Backend 实现 IVideoBackend 接口")]
    public void Implements_IVideoBackend()
    {
        var backend = new V4L2Backend();
        Assert.IsAssignableFrom<IVideoBackend>(backend);
    }
}

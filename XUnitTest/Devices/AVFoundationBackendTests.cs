using NewLife;
using NewLife.Video;
using NewLife.Video.Devices;
using Xunit;

namespace XUnitTest.Devices;

public class AVFoundationBackendTests
{
    [Fact(DisplayName = "AVFoundationBackend 实现 IVideoBackend 接口")]
    public void Implements_IVideoBackend()
    {
        var backend = new AVFoundationBackend();

        Assert.IsAssignableFrom<IVideoBackend>(backend);
        Assert.Equal("AVFoundation", backend.Name);
    }

    [Fact(DisplayName = "AVFoundationBackend 非macOS枚举为空")]
    public void EnumerateDevices_NonMac_Empty()
    {
        var backend = new AVFoundationBackend();
        var devices = backend.EnumerateDevices();

        Assert.NotNull(devices);
        if (!Runtime.OSX) Assert.Empty(devices);
    }

    [Fact(DisplayName = "AVFoundationBackend 非macOS创建设备抛NotSupported")]
    public void CreateCaptureDevice_NonMac_Throws()
    {
        if (Runtime.OSX) return;

        var ex = Assert.Throws<NotSupportedException>(() =>
            new AVFoundationBackend().CreateCaptureDevice("0", 640, 480, 30, VideoTypes.RGB24));

        Assert.Contains("macOS", ex.Message);
    }

    [Fact(DisplayName = "AVFoundationBackend 空设备ID返回null")]
    public void CreateCaptureDevice_EmptyId_ReturnsNull()
    {
        var device = new AVFoundationBackend().CreateCaptureDevice("", 640, 480, 30, VideoTypes.RGB24);

        Assert.Null(device);
    }

    [Fact(DisplayName = "AVFoundationBackend 解析ffmpeg设备清单")]
    public void ParseDevices_ExtractsVideoDevices()
    {
        const String output = """
            [AVFoundation indev @ 0x7f8] AVFoundation video devices:
            [AVFoundation indev @ 0x7f8] [0] FaceTime HD Camera
            [AVFoundation indev @ 0x7f8] [1] Capture screen 0
            [AVFoundation indev @ 0x7f8] AVFoundation audio devices:
            [AVFoundation indev @ 0x7f8] [0] MacBook Pro Microphone
            """;

        var devices = AVFoundationBackend.ParseDevices(output);

        Assert.Equal(2, devices.Length);
        Assert.Equal("FaceTime HD Camera", devices[0].Name);
        Assert.Equal("0", devices[0].DeviceId);
        Assert.Equal("AVFoundation", devices[0].BackendType);
        Assert.Equal("Capture screen 0", devices[1].Name);
        Assert.Equal("1", devices[1].DeviceId);
        Assert.DoesNotContain(devices, d => d.Name.Contains("Microphone"));
    }

    [Fact(DisplayName = "AVFoundationBackend 解析空输出返回空数组")]
    public void ParseDevices_Empty()
    {
        Assert.Empty(AVFoundationBackend.ParseDevices(null));
        Assert.Empty(AVFoundationBackend.ParseDevices(""));
    }

    [Fact(DisplayName = "AVFoundationBackend 可在VideoDeviceManager中注册")]
    public void RegisterInVideoDeviceManager()
    {
        var manager = new VideoDeviceManager();
        manager.RegisterBackend(new AVFoundationBackend());

        var devices = manager.GetDevices();
        Assert.NotNull(devices);
    }
}

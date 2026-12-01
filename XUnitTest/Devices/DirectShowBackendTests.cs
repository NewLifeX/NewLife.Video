using NewLife;
using NewLife.Video;
using NewLife.Video.Devices;
using NewLife.Video.FFmpeg;
using Xunit;

namespace XUnitTest.Devices;

public class DirectShowBackendTests
{
    [Fact(DisplayName = "DirectShowBackend Name 返回 DirectShow")]
    public void Name_ReturnsDirectShow()
    {
        var backend = new DirectShowBackend();
        Assert.Equal("DirectShow", backend.Name);
    }

    [Fact(DisplayName = "DirectShowBackend 枚举设备不抛异常")]
    public void EnumerateDevices_DoesNotThrow()
    {
        var backend = new DirectShowBackend();
        var devices = backend.EnumerateDevices();

        Assert.NotNull(devices);
        // 非 Windows 或缺少 ffmpeg 时为空数组，Windows 且已装 ffmpeg 时可能返回摄像头
    }

    [Fact(DisplayName = "DirectShowBackend 非Windows平台创建设备抛NotSupportedException")]
    public void CreateCaptureDevice_NonWindows_Throws()
    {
        if (Runtime.Windows) return;

        var ex = Assert.Throws<NotSupportedException>(() =>
            new DirectShowBackend().CreateCaptureDevice("camera", 640, 480, 30, VideoTypes.RGB24));

        Assert.Contains("Windows", ex.Message);
    }

    [Fact(DisplayName = "DirectShowBackend 空设备ID返回null")]
    public void CreateCaptureDevice_EmptyId_ReturnsNull()
    {
        var device = new DirectShowBackend().CreateCaptureDevice("", 640, 480, 30, VideoTypes.RGB24);

        Assert.Null(device);
    }

    [Fact(DisplayName = "DirectShowBackend 屏幕设备ID不被摄像头后端接管")]
    public void CreateCaptureDevice_ScreenId_ReturnsNull()
    {
        if (!Runtime.Windows) return;

        var device = new DirectShowBackend().CreateCaptureDevice("screen:0", 640, 480, 30, VideoTypes.BGRA32);

        Assert.Null(device);
    }

    [Fact(DisplayName = "DirectShowBackend 缺少ffmpeg时创建设备给出明确错误")]
    public void CreateCaptureDevice_NoFFmpeg_Throws()
    {
        if (!Runtime.Windows) return;
        if (FFmpegSetup.GetFFmpegPath() != null) return;

        var ex = Assert.Throws<InvalidOperationException>(() =>
            new DirectShowBackend().CreateCaptureDevice("camera", 640, 480, 30, VideoTypes.YUV420P));

        Assert.Contains("FFmpeg", ex.Message);
    }

    [Fact(DisplayName = "DirectShowBackend 解析ffmpeg设备清单行")]
    public void ParseDeviceLine_ExtractsVideoDevice()
    {
        var info = DirectShowBackend.ParseDeviceLine("[dshow @ 000001]   \"Integrated Camera\" (video)", "DirectShow");

        Assert.NotNull(info);
        Assert.Equal("Integrated Camera", info.Name);
        Assert.Equal("Integrated Camera", info.DeviceId);
        Assert.Equal("DirectShow", info.BackendType);
        Assert.NotEmpty(info.SupportedFormats);
    }

    [Fact(DisplayName = "DirectShowBackend 忽略音频设备行与无引号行")]
    public void ParseDeviceLine_IgnoresNonVideo()
    {
        Assert.Null(DirectShowBackend.ParseDeviceLine("[dshow @ 000001]   \"Microphone\" (audio)", "DirectShow"));
        Assert.Null(DirectShowBackend.ParseDeviceLine("dummy: Immediate exit requested", "DirectShow"));
    }

    [Fact(DisplayName = "DirectShowBackend 实现 IVideoBackend")]
    public void Implements_IVideoBackend()
    {
        var backend = new DirectShowBackend();
        Assert.IsAssignableFrom<IVideoBackend>(backend);
    }
}

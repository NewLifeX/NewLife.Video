using NewLife.Video;
using NewLife.Video.Devices;
using NewLife.Video.FFmpeg;
using Xunit;

namespace XUnitTest.Devices;

public class FFmpegCaptureDeviceTests
{
    [Fact(DisplayName = "FFmpegCaptureDevice 构造时修正非法尺寸与帧率")]
    public void Constructor_FixesInvalidFormat()
    {
        var device = new FFmpegCaptureDevice(VideoCaptureSources.V4L2, "/dev/video0", null, 0, -1, 0, VideoTypes.YUV420P);

        Assert.Equal("/dev/video0", device.Name);
        Assert.Equal(1280, device.VideoWidth);
        Assert.Equal(720, device.VideoHeight);
        Assert.Equal(25, device.FrameRate);
        Assert.Equal(VideoTypes.YUV420P, device.PixelFormat);
        Assert.NotEmpty(device.SupportedFormats);
    }

    [Fact(DisplayName = "FFmpegCaptureDevice 设备ID为空抛异常")]
    public void Constructor_NullId_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new FFmpegCaptureDevice(VideoCaptureSources.DirectShow, null, "camera", 640, 480, 30, VideoTypes.YUV420P));
    }

    [Fact(DisplayName = "FFmpegCaptureDevice 非法宽高启动采集被拒绝")]
    public void StartCapture_InvalidSize_Throws()
    {
        using var device = new FFmpegCaptureDevice(VideoCaptureSources.V4L2, "/dev/video0", "camera", 640, 480, 30, VideoTypes.YUV420P);

        Assert.Throws<ArgumentOutOfRangeException>(() => device.StartCapture(0, 480, 30, VideoTypes.YUV420P));
        Assert.Throws<ArgumentOutOfRangeException>(() => device.StartCapture(640, 0, 30, VideoTypes.YUV420P));
    }

    [Fact(DisplayName = "FFmpegCaptureDevice 非法帧率启动采集被拒绝")]
    public void StartCapture_InvalidFrameRate_Throws()
    {
        using var device = new FFmpegCaptureDevice(VideoCaptureSources.V4L2, "/dev/video0", "camera", 640, 480, 30, VideoTypes.YUV420P);

        Assert.Throws<ArgumentOutOfRangeException>(() => device.StartCapture(640, 480, 0, VideoTypes.YUV420P));
    }

    [Fact(DisplayName = "FFmpegCaptureDevice 未采集时状态为停止且可重复停止")]
    public void StopCapture_WhenIdle_IsSafe()
    {
        var device = new FFmpegCaptureDevice(VideoCaptureSources.V4L2, "/dev/video0", "camera", 640, 480, 30, VideoTypes.YUV420P);

        Assert.False(device.IsCapturing);

        device.StopCapture();
        device.StopCapture();

        Assert.False(device.IsCapturing);
        device.Dispose();
    }

    [Fact(DisplayName = "FFmpegCaptureDevice 缺少ffmpeg时启动采集抛明确错误")]
    public void StartCapture_NoFFmpeg_Throws()
    {
        if (FFmpegSetup.GetFFmpegPath() != null) return;

        using var device = new FFmpegCaptureDevice(VideoCaptureSources.V4L2, "/dev/video0", "camera", 640, 480, 30, VideoTypes.YUV420P);

        var ex = Assert.Throws<InvalidOperationException>(() => device.StartCapture());
        Assert.Contains("FFmpeg", ex.Message);
    }

    [Fact(DisplayName = "FFmpegCaptureDevice 设备不可用时可启动并安全停止")]
    public void StartCapture_NoSuchDevice_StopSafely()
    {
        if (FFmpegSetup.GetFFmpegPath() == null) return;

        var source = NewLife.Runtime.Windows ? VideoCaptureSources.DirectShow
            : NewLife.Runtime.Linux ? VideoCaptureSources.V4L2
            : VideoCaptureSources.AVFoundation;
        var id = source switch
        {
            VideoCaptureSources.DirectShow => "NewLife.Video.NoSuchCamera",
            VideoCaptureSources.V4L2 => "/dev/video199",
            _ => "99:none",
        };

        var device = new FFmpegCaptureDevice(source, id, "missing", 320, 240, 15, VideoTypes.YUV420P);
        device.StartCapture();
        device.StopCapture();

        Assert.False(device.IsCapturing);
        device.Dispose();
    }
}

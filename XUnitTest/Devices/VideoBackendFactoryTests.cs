using NewLife;
using NewLife.Video.Devices;
using Xunit;

namespace XUnitTest.Devices;

public class VideoBackendFactoryTests
{
    [Fact(DisplayName = "VideoBackendFactory 默认后端包含屏幕捕获")]
    public void CreateDefaults_ContainsScreenCapture()
    {
        var backends = VideoBackendFactory.CreateDefaults();

        Assert.Contains(backends, e => e is ScreenCaptureBackend);
    }

    [Fact(DisplayName = "VideoBackendFactory 按平台返回对应摄像头后端")]
    public void CreatePlatformBackend_MatchesPlatform()
    {
        var backend = VideoBackendFactory.CreatePlatformBackend();

        if (Runtime.Windows)
            Assert.IsType<DirectShowBackend>(backend);
        else if (Runtime.Linux)
            Assert.IsType<V4L2Backend>(backend);
        else if (Runtime.OSX)
            Assert.IsType<AVFoundationBackend>(backend);
        else
            Assert.Null(backend);
    }

    [Fact(DisplayName = "VideoBackendFactory 默认后端数量随平台递增")]
    public void CreateDefaults_Count()
    {
        var backends = VideoBackendFactory.CreateDefaults();

        var expected = VideoBackendFactory.CreatePlatformBackend() != null ? 2 : 1;
        Assert.Equal(expected, backends.Count);
    }
}

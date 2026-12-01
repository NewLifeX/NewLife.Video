namespace NewLife.Video.Devices;

/// <summary>视频后端工厂。按当前平台创建采集后端</summary>
/// <remarks>
/// 平台映射：Windows → <see cref="DirectShowBackend"/>，Linux → <see cref="V4L2Backend"/>，
/// macOS → <see cref="AVFoundationBackend"/>。采集本身统一由 <see cref="FFmpegCaptureDevice"/> 完成。
/// </remarks>
public static class VideoBackendFactory
{
    /// <summary>创建当前平台的摄像头后端</summary>
    /// <returns>平台后端；未知平台返回 null</returns>
    public static IVideoBackend CreatePlatformBackend()
    {
        if (Runtime.Windows) return new DirectShowBackend();
        if (Runtime.Linux) return new V4L2Backend();
        if (Runtime.OSX) return new AVFoundationBackend();

        return null;
    }

    /// <summary>创建默认后端集合</summary>
    /// <returns>屏幕捕获后端 + 当前平台摄像头后端</returns>
    public static IList<IVideoBackend> CreateDefaults()
    {
        var list = new List<IVideoBackend> { new ScreenCaptureBackend() };

        var backend = CreatePlatformBackend();
        if (backend != null) list.Add(backend);

        return list;
    }
}

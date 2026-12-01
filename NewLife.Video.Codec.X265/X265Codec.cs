using NewLife.Video;
using NewLife.Video.Codecs;
using NewLife.Video.Native;

namespace NewLife.Video.Codec.X265;

/// <summary>x265（H.265/HEVC）编解码包注册入口</summary>
/// <remarks>
/// 检测系统 libx265；可用时确保 H.265 解码路径就绪，并通过 <see cref="CreateEncoder"/> 提供 x265 编码器。
/// 不可用时返回 false 并通过 <see cref="UnavailableReason"/> 给出明确原因，不静默降级。
/// </remarks>
public static class X265Codec
{
    /// <summary>最近一次不可用原因</summary>
    public static String UnavailableReason { get; private set; }

    /// <summary>是否检测到 libx265</summary>
    public static Boolean IsAvailable => NativeLibraryRegistry.IsAvailable("x265");

    static X265Codec()
    {
        // 注册 x265 探测项（Native 包未预置时补上）
        NativeLibraryRegistry.Register("x265", "H.265/HEVC 编码", 95,
            "libx265.dll", "x265.dll", "libx265.so.199", "libx265.so", "libx265.dylib");
    }

    /// <summary>向编解码工厂注册 H.265 编解码路径</summary>
    /// <param name="factory">编解码工厂</param>
    /// <returns>libx265 可用返回 true；缺失返回 false</returns>
    /// <exception cref="ArgumentNullException">工厂为空</exception>
    public static Boolean Register(VideoCodecFactory factory)
    {
        if (factory == null) throw new ArgumentNullException(nameof(factory));

        if (!IsAvailable)
        {
            UnavailableReason = NativeLibraryRegistry.GetUnavailableReason("x265") ?? "libx265 is not installed.";
            return false;
        }

        UnavailableReason = null;

        // 解码侧统一走 FFmpeg hevc（libx265 仅提供编码能力），编码侧由 CreateEncoder 按尺寸创建
        factory.RegisterFactory(VideoTypes.H265, () => new FFmpegH265Decoder());

        return true;
    }

    /// <summary>按尺寸创建 x265 编码器</summary>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="bitrate">码率（kbps）</param>
    /// <param name="frameRate">帧率</param>
    /// <returns>H.265 编码器（libx265）</returns>
    /// <exception cref="InvalidOperationException">libx265 不可用</exception>
    public static IVideoCodec CreateEncoder(Int32 width, Int32 height, Int32 bitrate = 2000, Int32 frameRate = 25)
    {
        if (!IsAvailable)
        {
            UnavailableReason = NativeLibraryRegistry.GetUnavailableReason("x265") ?? "libx265 is not installed.";
            throw new InvalidOperationException(UnavailableReason);
        }

        return new FFmpegH265Encoder(width, height, bitrate, frameRate, encoderName: "libx265");
    }
}

using NewLife.Video.Codecs;
using NewLife.Video.FFmpeg;
using NewLife.Video.Native;

namespace NewLife.Video.Codec.VVC;

/// <summary>VVC（H.266）编解码包注册入口</summary>
/// <remarks>
/// 检测系统 vvenc/vvdec 与 FFmpeg 的 VVC 编解码器；可用时把 <see cref="VideoTypes.VVC"/> 的编解码路径
/// 指向 libvvenc（编码）与 vvdec/原生 vvc（解码）。不可用时返回 false 并通过 <see cref="UnavailableReason"/> 说明原因。
/// 编码输出容器默认取 FFmpeg 的 vvc 封装器，缺失时由调用方通过 <see cref="FFmpegCodecOptions.OutputFormat"/> 指定。
/// </remarks>
public static class VvcCodec
{
    private static readonly FFmpegInvoker _invoker = new();

    /// <summary>最近一次不可用原因</summary>
    public static String UnavailableReason { get; private set; }

    /// <summary>是否检测到 vvenc 或 vvdec 原生库</summary>
    public static Boolean IsAvailable => NativeLibraryRegistry.IsAvailable("vvenc") || NativeLibraryRegistry.IsAvailable("vvdec");

    static VvcCodec()
    {
        // 注册探测项（Native 包未预置时补上）
        NativeLibraryRegistry.Register("vvenc", "VVC/H.266 编码", 40,
            "vvenc.dll", "libvvenc.dll", "libvvenc.so.1", "libvvenc.so", "libvvenc.dylib");
        NativeLibraryRegistry.Register("vvdec", "VVC/H.266 解码", 40,
            "vvdec.dll", "libvvdec.dll", "libvvdec.so.1", "libvvdec.so", "libvvdec.dylib");
    }

    /// <summary>是否具备编码能力（FFmpeg 构建含 libvvenc）</summary>
    /// <returns>可用返回 true</returns>
    public static Boolean CanEncode() => HasCodec("-encoders", "libvvenc");

    /// <summary>是否具备解码能力（FFmpeg 构建含 libvvdec 或原生 vvc 解码器）</summary>
    /// <returns>可用返回 true</returns>
    public static Boolean CanDecode() => HasCodec("-decoders", "libvvdec") || HasCodec("-decoders", "vvc");

    /// <summary>向编解码工厂注册 VVC 编解码路径</summary>
    /// <param name="factory">编解码工厂</param>
    /// <returns>可编码或可解码返回 true；都不可用返回 false</returns>
    /// <exception cref="ArgumentNullException">工厂为空</exception>
    public static Boolean Register(VideoCodecFactory factory)
    {
        if (factory == null) throw new ArgumentNullException(nameof(factory));

        var canEncode = CanEncode();
        var canDecode = CanDecode();
        if (!canEncode && !canDecode)
        {
            UnavailableReason = BuildReason();
            return false;
        }

        UnavailableReason = null;

        var options = new FFmpegCodecOptions
        {
            DecoderName = canDecode ? (HasCodec("-decoders", "libvvdec") ? "libvvdec" : "vvc") : null,
            EncoderName = canEncode ? "libvvenc" : null,
            OutputFormat = FindMuxer(),
        };

        factory.RegisterFactory(VideoTypes.VVC, () => new FFmpegGenericCodec(VideoTypes.VVC, options: options));

        return true;
    }

    /// <summary>创建 VVC 编码器</summary>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="bitrate">码率（kbps）</param>
    /// <param name="frameRate">帧率</param>
    /// <param name="options">额外选项，可为 null</param>
    /// <returns>VVC 编码器（libvvenc）</returns>
    /// <exception cref="InvalidOperationException">FFmpeg 构建缺少 libvvenc</exception>
    public static IVideoCodec CreateEncoder(Int32 width, Int32 height, Int32 bitrate = 2000, Int32 frameRate = 25, FFmpegCodecOptions options = null)
    {
        if (!CanEncode())
        {
            UnavailableReason = BuildReason();
            throw new InvalidOperationException(UnavailableReason);
        }

        options ??= new FFmpegCodecOptions();
        options.EncoderName = "libvvenc";
        options.BitRate = bitrate;
        options.FrameRate = frameRate;
        options.OutputFormat ??= FindMuxer();

        return new FFmpegGenericCodec(VideoTypes.VVC, options: options, width: width, height: height);
    }

    /// <summary>创建 VVC 解码器</summary>
    /// <param name="width">已知宽度（0 表示解码时自动探测）</param>
    /// <param name="height">已知高度（0 表示解码时自动探测）</param>
    /// <param name="options">额外选项，可为 null</param>
    /// <returns>VVC 解码器（libvvdec 或原生 vvc）</returns>
    /// <exception cref="InvalidOperationException">FFmpeg 构建缺少 VVC 解码器</exception>
    public static IVideoCodec CreateDecoder(Int32 width = 0, Int32 height = 0, FFmpegCodecOptions options = null)
    {
        if (!CanDecode())
        {
            UnavailableReason = BuildReason();
            throw new InvalidOperationException(UnavailableReason);
        }

        options ??= new FFmpegCodecOptions();
        options.DecoderName ??= HasCodec("-decoders", "libvvdec") ? "libvvdec" : "vvc";

        return new FFmpegGenericCodec(VideoTypes.VVC, options: options, width: width, height: height);
    }

    #region 辅助
    private static Boolean HasCodec(String flag, String name)
    {
        try
        {
            return _invoker.Query(flag).Contains(name);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>查找 FFmpeg 的 vvc 原始流封装器</summary>
    private static String FindMuxer() => _invoker.Query("-muxers").Contains("vvc") ? "vvc" : null;

    private static String BuildReason()
    {
        if (!NativeLibraryRegistry.IsAvailable("vvenc") && !NativeLibraryRegistry.IsAvailable("vvdec"))
            return "libvvenc/libvvdec are not installed and this FFmpeg build has no VVC codec. Install vvenc/vvdec or use an FFmpeg build with VVC support.";

        return "This FFmpeg build has no VVC codec. Use an FFmpeg build with libvvenc/libvvdec.";
    }
    #endregion
}

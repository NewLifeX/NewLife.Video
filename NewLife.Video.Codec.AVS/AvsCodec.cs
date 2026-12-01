using NewLife.Video.Codecs;
using NewLife.Video.FFmpeg;
using NewLife.Video.Native;

namespace NewLife.Video.Codec.AVS;

/// <summary>AVS2/AVS3 编解码包注册入口</summary>
/// <remarks>
/// 检测系统 xavs2/davs2/xavs3/uavs3d 与 FFmpeg 的 AVS 编解码器；可用时把
/// <see cref="VideoTypes.AVS2"/> 与 <see cref="VideoTypes.AVS3"/> 的编解码路径指向对应实现。
/// 不可用时返回 false 并通过 <see cref="UnavailableReason"/> 说明原因，不静默降级。
/// </remarks>
public static class AvsCodec
{
    private static readonly FFmpegInvoker _invoker = new();

    /// <summary>最近一次不可用原因</summary>
    public static String UnavailableReason { get; private set; }

    /// <summary>是否检测到任一 AVS 原生库</summary>
    public static Boolean IsAvailable =>
        NativeLibraryRegistry.IsAvailable("xavs2") || NativeLibraryRegistry.IsAvailable("davs2") ||
        NativeLibraryRegistry.IsAvailable("xavs3") || NativeLibraryRegistry.IsAvailable("uavs3d");

    static AvsCodec()
    {
        // 注册探测项（Native 包未预置时补上）
        NativeLibraryRegistry.Register("xavs2", "AVS2 编码", 30,
            "xavs2.dll", "libxavs2.dll", "libxavs2.so", "libxavs2.dylib");
        NativeLibraryRegistry.Register("davs2", "AVS2 解码", 30,
            "davs2.dll", "libdavs2.dll", "libdavs2.so", "libdavs2.dylib");
        NativeLibraryRegistry.Register("xavs3", "AVS3 编码", 30,
            "xavs3.dll", "libxavs3.dll", "libxavs3.so", "libxavs3.dylib");
        NativeLibraryRegistry.Register("uavs3d", "AVS3 解码", 30,
            "uavs3d.dll", "libuavs3d.dll", "libuavs3d.so", "libuavs3d.dylib");
    }

    /// <summary>判断指定 AVS 版本是否具备编码能力</summary>
    /// <param name="videoType">AVS2 或 AVS3</param>
    /// <returns>可用返回 true</returns>
    public static Boolean CanEncode(VideoTypes videoType) => videoType switch
    {
        VideoTypes.AVS2 => HasCodec("-encoders", "libxavs2"),
        VideoTypes.AVS3 => HasCodec("-encoders", "libxavs3"),
        _ => false,
    };

    /// <summary>判断指定 AVS 版本是否具备解码能力</summary>
    /// <param name="videoType">AVS2 或 AVS3</param>
    /// <returns>可用返回 true</returns>
    public static Boolean CanDecode(VideoTypes videoType) => videoType switch
    {
        VideoTypes.AVS2 => HasCodec("-decoders", "libdavs2"),
        VideoTypes.AVS3 => HasCodec("-decoders", "libuavs3d") || HasCodec("-decoders", "libdavs3"),
        _ => false,
    };

    /// <summary>向编解码工厂注册 AVS2/AVS3 编解码路径</summary>
    /// <param name="factory">编解码工厂</param>
    /// <returns>至少一个版本可编码或可解码返回 true；都不可用返回 false</returns>
    /// <exception cref="ArgumentNullException">工厂为空</exception>
    public static Boolean Register(VideoCodecFactory factory)
    {
        if (factory == null) throw new ArgumentNullException(nameof(factory));

        var avs2 = RegisterVersion(factory, VideoTypes.AVS2, "libxavs2", "libdavs2");
        var avs3 = RegisterVersion(factory, VideoTypes.AVS3, "libxavs3", HasCodec("-decoders", "libuavs3d") ? "libuavs3d" : "libdavs3");

        if (!avs2 && !avs3)
        {
            UnavailableReason = BuildReason();
            return false;
        }

        UnavailableReason = null;
        return true;
    }

    /// <summary>创建指定 AVS 版本的编码器</summary>
    /// <param name="videoType">AVS2 或 AVS3</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="bitrate">码率（kbps）</param>
    /// <param name="frameRate">帧率</param>
    /// <param name="options">额外选项，可为 null</param>
    /// <returns>AVS 编码器</returns>
    /// <exception cref="InvalidOperationException">FFmpeg 构建缺少对应编码器</exception>
    public static IVideoCodec CreateEncoder(VideoTypes videoType, Int32 width, Int32 height, Int32 bitrate = 2000, Int32 frameRate = 25, FFmpegCodecOptions options = null)
    {
        if (!CanEncode(videoType))
        {
            UnavailableReason = BuildReason();
            throw new InvalidOperationException(UnavailableReason);
        }

        options ??= new FFmpegCodecOptions();
        options.EncoderName = videoType == VideoTypes.AVS2 ? "libxavs2" : "libxavs3";
        options.BitRate = bitrate;
        options.FrameRate = frameRate;
        options.OutputFormat ??= FindMuxer(videoType);

        return new FFmpegGenericCodec(videoType, options: options, width: width, height: height);
    }

    /// <summary>创建指定 AVS 版本的解码器</summary>
    /// <param name="videoType">AVS2 或 AVS3</param>
    /// <param name="width">已知宽度（0 表示解码时自动探测）</param>
    /// <param name="height">已知高度（0 表示解码时自动探测）</param>
    /// <param name="options">额外选项，可为 null</param>
    /// <returns>AVS 解码器</returns>
    /// <exception cref="InvalidOperationException">FFmpeg 构建缺少对应解码器</exception>
    public static IVideoCodec CreateDecoder(VideoTypes videoType, Int32 width = 0, Int32 height = 0, FFmpegCodecOptions options = null)
    {
        if (!CanDecode(videoType))
        {
            UnavailableReason = BuildReason();
            throw new InvalidOperationException(UnavailableReason);
        }

        options ??= new FFmpegCodecOptions();
        options.DecoderName ??= videoType == VideoTypes.AVS2
            ? "libdavs2"
            : HasCodec("-decoders", "libuavs3d") ? "libuavs3d" : "libdavs3";

        return new FFmpegGenericCodec(videoType, options: options, width: width, height: height);
    }

    #region 辅助
    private static Boolean RegisterVersion(VideoCodecFactory factory, VideoTypes videoType, String encoderName, String decoderName)
    {
        var canEncode = HasCodec("-encoders", encoderName);
        var canDecode = HasCodec("-decoders", decoderName);
        if (!canEncode && !canDecode) return false;

        var options = new FFmpegCodecOptions
        {
            EncoderName = canEncode ? encoderName : null,
            DecoderName = canDecode ? decoderName : null,
            OutputFormat = FindMuxer(videoType),
        };

        factory.RegisterFactory(videoType, () => new FFmpegGenericCodec(videoType, options: options));
        return true;
    }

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

    /// <summary>查找 FFmpeg 的原始流封装器</summary>
    private static String FindMuxer(VideoTypes videoType)
    {
        var name = videoType == VideoTypes.AVS2 ? "avs2" : "avs3";
        return _invoker.Query("-muxers").Contains(name) ? name : null;
    }

    private static String BuildReason() =>
        "This FFmpeg build has no AVS2/AVS3 codec. Use an FFmpeg build with libxavs2/libdavs2/libxavs3/libuavs3d, or install the matching native libraries.";
    #endregion
}

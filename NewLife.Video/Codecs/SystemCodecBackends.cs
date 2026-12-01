using NewLife;
using NewLife.Video.Codecs;
using System.Runtime.InteropServices;

namespace NewLife.Video.Codecs;

/// <summary>系统原生编解码后端接口。封装平台自带编解码能力（Media Foundation / VideoToolbox / VAAPI）</summary>
public interface IVideoCodecBackend
{
    /// <summary>后端名称</summary>
    String Name { get; }

    /// <summary>适用平台</summary>
    String Platform { get; }

    /// <summary>是否可用（运行时探测系统组件与驱动能力）</summary>
    Boolean IsAvailable { get; }

    /// <summary>不可用原因；可用时为 null</summary>
    String UnavailableReason { get; }

    /// <summary>支持的编码类型</summary>
    IReadOnlyCollection<VideoTypes> SupportedTypes { get; }

    /// <summary>创建解码器</summary>
    /// <param name="type">编码类型</param>
    /// <param name="width">视频宽度（0 表示自动）</param>
    /// <param name="height">视频高度（0 表示自动）</param>
    /// <returns>解码器；后端不支持该类型或不可用返回 null</returns>
    IVideoCodec CreateDecoder(VideoTypes type, Int32 width, Int32 height);
}

/// <summary>Windows Media Foundation 编解码后端。H.264/H.265/MPEG-2 走系统硬件解码（DXVA/D3D11）</summary>
/// <remarks>
/// 运行时探测 mfplat.dll / mf.dll 是否存在；可用时通过 FFmpeg 的 d3d11va/dxva2 硬件加速解码与 h264_mf/hevc_mf 硬件编码，
/// 直接复用系统编解码组件；缺失时后端不可用，调用方回退 FFmpeg 软件编解码。
/// </remarks>
public class MediaFoundationBackend : IVideoCodecBackend
{
    /// <summary>后端名称</summary>
    public String Name => "Windows Media Foundation";

    /// <summary>适用平台</summary>
    public String Platform => "windows";

    /// <summary>是否可用</summary>
    public Boolean IsAvailable => _availableLazy.Value;

    /// <summary>不可用原因</summary>
    public String UnavailableReason { get; private set; }

    /// <summary>支持的编码类型</summary>
    public IReadOnlyCollection<VideoTypes> SupportedTypes => [VideoTypes.H264, VideoTypes.H265, VideoTypes.MPEG2];

    private readonly Lazy<Boolean> _availableLazy;

    /// <summary>创建 Media Foundation 后端并探测系统组件</summary>
    public MediaFoundationBackend()
    {
        _availableLazy = new Lazy<Boolean>(Probe);
    }

    /// <summary>创建解码器（DXVA/D3D11 硬件加速）</summary>
    /// <param name="type">编码类型</param>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <returns>解码器；不支持或不可用返回 null</returns>
    public IVideoCodec CreateDecoder(VideoTypes type, Int32 width, Int32 height)
    {
        if (!IsAvailable || !SupportedTypes.Contains(type)) return null;

        var options = new FFmpegCodecOptions { HwAccel = "d3d11va", OutputPixelFormat = VideoTypes.NV12 };
        return type == VideoTypes.H265
            ? new FFmpegH265Decoder(width: width, height: height, options: options)
            : new FFmpegH264Decoder(width: width, height: height, options: options);
    }

    /// <summary>创建编码器（h264_mf 系统硬件编码）</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <param name="bitrate">码率（kbps）</param>
    /// <param name="frameRate">帧率</param>
    /// <returns>编码器；不可用返回 null</returns>
    public IVideoCodec CreateEncoder(Int32 width, Int32 height, Int32 bitrate = 2000, Int32 frameRate = 25)
    {
        if (!IsAvailable) return null;

        return new FFmpegH264Encoder(width, height, bitrate, frameRate, encoderName: "h264_mf");
    }

    private Boolean Probe()
    {
        if (!PlatformHelper.IsWindows)
        {
            UnavailableReason = "Not running on Windows.";
            return false;
        }

        // 系统自带 Media Foundation 平台库
        if (!IsLibraryPresent("mfplat.dll") || !IsLibraryPresent("mf.dll"))
        {
            UnavailableReason = "Media Foundation runtime (mfplat.dll/mf.dll) is missing.";
            return false;
        }

        return true;
    }

    private static Boolean IsLibraryPresent(String name)
    {
        try
        {
            return NativeLoader.TryLoad(name);
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>跨目标框架的原生库加载探测</summary>
internal static class NativeLoader
{
    /// <summary>尝试加载原生库（仅探测，不保留句柄）</summary>
    /// <param name="name">库名</param>
    /// <returns>可加载返回 true</returns>
    public static Boolean TryLoad(String name)
    {
#if NETCOREAPP || NET5_0_OR_GREATER
        return System.Runtime.InteropServices.NativeLibrary.TryLoad(name, out _);
#else
        if (PlatformHelper.IsWindows)
        {
            var handle = LoadLibrary(name);
            return handle != IntPtr.Zero;
        }

        // 非 Windows 且无 NativeLibrary 时按常见库目录探测
        foreach (var dir in new[] { "/usr/lib", "/usr/lib64", "/usr/local/lib", "/lib", "/lib64" })
        {
            if (File.Exists(Path.Combine(dir, name))) return true;
        }
        return false;
#endif
    }

#if !NETCOREAPP && !NET5_0_OR_GREATER
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadLibrary(String fileName);
#endif
}

/// <summary>Apple VideoToolbox 编解码后端。H.264/H.265/ProRes 走系统硬件编解码</summary>
/// <remarks>仅 macOS 可用；通过 FFmpeg 的 videotoolbox 硬件加速与 h264_videotoolbox/hevc_videotoolbox 编码器实现。</remarks>
public class VideoToolboxBackend : IVideoCodecBackend
{
    /// <summary>后端名称</summary>
    public String Name => "Apple VideoToolbox";

    /// <summary>适用平台</summary>
    public String Platform => "macos";

    /// <summary>是否可用</summary>
    public Boolean IsAvailable => _availableLazy.Value;

    /// <summary>不可用原因</summary>
    public String UnavailableReason { get; private set; }

    /// <summary>支持的编码类型</summary>
    public IReadOnlyCollection<VideoTypes> SupportedTypes => [VideoTypes.H264, VideoTypes.H265, VideoTypes.ProRes];

    private readonly Lazy<Boolean> _availableLazy;

    /// <summary>创建 VideoToolbox 后端</summary>
    public VideoToolboxBackend() => _availableLazy = new Lazy<Boolean>(Probe);

    /// <summary>创建解码器（videotoolbox 硬件加速）</summary>
    /// <param name="type">编码类型</param>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <returns>解码器；不支持或不可用返回 null</returns>
    public IVideoCodec CreateDecoder(VideoTypes type, Int32 width, Int32 height)
    {
        if (!IsAvailable || !SupportedTypes.Contains(type)) return null;

        var options = new FFmpegCodecOptions { HwAccel = "videotoolbox", OutputPixelFormat = VideoTypes.NV12 };
        return type == VideoTypes.H265
            ? new FFmpegH265Decoder(width: width, height: height, options: options)
            : new FFmpegH264Decoder(width: width, height: height, options: options);
    }

    /// <summary>创建编码器（h264_videotoolbox）</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <param name="bitrate">码率（kbps）</param>
    /// <param name="frameRate">帧率</param>
    /// <returns>编码器；不可用返回 null</returns>
    public IVideoCodec CreateEncoder(Int32 width, Int32 height, Int32 bitrate = 2000, Int32 frameRate = 25)
    {
        if (!IsAvailable) return null;

        return new FFmpegH264Encoder(width, height, bitrate, frameRate, encoderName: "h264_videotoolbox");
    }

    private Boolean Probe()
    {
        if (!PlatformHelper.IsMacOs)
        {
            UnavailableReason = "Not running on macOS.";
            return false;
        }

        try
        {
            if (!NativeLoader.TryLoad("/System/Library/Frameworks/VideoToolbox.framework/VideoToolbox"))
            {
                UnavailableReason = "VideoToolbox framework is missing.";
                return false;
            }
            return true;
        }
        catch
        {
            UnavailableReason = "Failed to load VideoToolbox framework.";
            return false;
        }
    }
}

/// <summary>Linux VAAPI 编解码后端。H.264/H.265/VP8/VP9/AV1 硬件编解码</summary>
/// <remarks>探测 libva.so 与 /dev/dri/renderD128 设备节点；通过 FFmpeg 的 vaapi 硬件加速实现。</remarks>
public class VaapiBackend : IVideoCodecBackend
{
    /// <summary>后端名称</summary>
    public String Name => "Linux VAAPI";

    /// <summary>适用平台</summary>
    public String Platform => "linux";

    /// <summary>是否可用</summary>
    public Boolean IsAvailable => _availableLazy.Value;

    /// <summary>不可用原因</summary>
    public String UnavailableReason { get; private set; }

    /// <summary>支持的编码类型</summary>
    public IReadOnlyCollection<VideoTypes> SupportedTypes => [VideoTypes.H264, VideoTypes.H265, VideoTypes.VP8, VideoTypes.VP9, VideoTypes.AV1];

    private readonly Lazy<Boolean> _availableLazy;

    /// <summary>创建 VAAPI 后端</summary>
    public VaapiBackend() => _availableLazy = new Lazy<Boolean>(Probe);

    /// <summary>创建解码器（vaapi 硬件加速）</summary>
    /// <param name="type">编码类型</param>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <returns>解码器；不支持或不可用返回 null</returns>
    public IVideoCodec CreateDecoder(VideoTypes type, Int32 width, Int32 height)
    {
        if (!IsAvailable || !SupportedTypes.Contains(type)) return null;

        var options = new FFmpegCodecOptions { HwAccel = "vaapi", DeviceId = 0 };
        return type switch
        {
            VideoTypes.H265 => new FFmpegH265Decoder(width: width, height: height, options: options),
            VideoTypes.VP8 => new FFmpegVP8Decoder(width, height, options),
            VideoTypes.VP9 => new FFmpegVP9Decoder(width, height, options),
            VideoTypes.AV1 => new FFmpegAV1Decoder(width: width, height: height, options: options),
            _ => new FFmpegH264Decoder(width: width, height: height, options: options),
        };
    }

    /// <summary>创建编码器（h264_vaapi）</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <param name="bitrate">码率（kbps）</param>
    /// <param name="frameRate">帧率</param>
    /// <returns>编码器；不可用返回 null</returns>
    public IVideoCodec CreateEncoder(Int32 width, Int32 height, Int32 bitrate = 2000, Int32 frameRate = 25)
    {
        if (!IsAvailable) return null;

        return new FFmpegH264Encoder(width, height, bitrate, frameRate, encoderName: "h264_vaapi");
    }

    private Boolean Probe()
    {
        if (!PlatformHelper.IsLinux)
        {
            UnavailableReason = "Not running on Linux.";
            return false;
        }

        var hasVa = false;
        foreach (var name in new[] { "libva.so.2", "libva.so.1", "libva.so" })
        {
            if (NativeLoader.TryLoad(name)) { hasVa = true; break; }
        }
        if (!hasVa)
        {
            UnavailableReason = "libva is not installed.";
            return false;
        }

        if (!Directory.Exists("/dev/dri"))
        {
            UnavailableReason = "/dev/dri is missing (no GPU render node).";
            return false;
        }

        return true;
    }
}

/// <summary>系统原生后端注册表。按平台与优先级选择可用后端，全部不可用时可回退 FFmpeg</summary>
public static class SystemCodecBackends
{
    private static readonly List<IVideoCodecBackend> _backends = [];

    static SystemCodecBackends()
    {
        Register(new MediaFoundationBackend());
        Register(new VideoToolboxBackend());
        Register(new VaapiBackend());
    }

    /// <summary>已注册后端（按优先级）</summary>
    public static IReadOnlyList<IVideoCodecBackend> Backends => _backends;

    /// <summary>注册自定义后端（追加到末尾，优先级低于系统后端）</summary>
    /// <param name="backend">后端实例</param>
    public static void Register(IVideoCodecBackend backend)
    {
        if (backend == null) throw new ArgumentNullException(nameof(backend));
        if (!_backends.Contains(backend)) _backends.Add(backend);
    }

    /// <summary>获取第一个可用后端</summary>
    /// <returns>可用后端；无可用返回 null</returns>
    public static IVideoCodecBackend GetAvailable()
    {
        foreach (var backend in _backends)
        {
            if (backend.IsAvailable) return backend;
        }
        return null;
    }

    /// <summary>枚举各后端可用性与原因</summary>
    /// <returns>后端状态列表</returns>
    public static IList<(String Name, Boolean Available, String Reason)> GetStatus()
    {
        var list = new List<(String, Boolean, String)>();
        foreach (var backend in _backends) list.Add((backend.Name, backend.IsAvailable, backend.UnavailableReason));
        return list;
    }

    /// <summary>创建指定编码类型的解码器，优先系统后端，失败回退 FFmpeg 软件解码</summary>
    /// <param name="type">编码类型</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <returns>解码器实例</returns>
    public static IVideoCodec CreateDecoder(VideoTypes type, Int32 width = 0, Int32 height = 0)
    {
        var backend = GetAvailable();
        if (backend != null && backend.SupportedTypes.Contains(type))
        {
            var codec = backend.CreateDecoder(type, width, height);
            if (codec != null) return codec;
        }

        return type switch
        {
            VideoTypes.H265 => new FFmpegH265Decoder(width: width, height: height),
            _ => new FFmpegH264Decoder(width: width, height: height),
        };
    }
}

/// <summary>跨目标框架的运行时平台判定</summary>
internal static class PlatformHelper
{
    /// <summary>是否 Windows</summary>
    public static Boolean IsWindows
    {
        get
        {
#if NETCOREAPP || NET5_0_OR_GREATER
            return RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
#else
            return Environment.OSVersion.Platform == PlatformID.Win32NT;
#endif
        }
    }

    /// <summary>是否 macOS</summary>
    public static Boolean IsMacOs
    {
        get
        {
#if NETCOREAPP || NET5_0_OR_GREATER
            return RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
#else
            return Environment.OSVersion.Platform == PlatformID.MacOSX;
#endif
        }
    }

    /// <summary>是否 Linux</summary>
    public static Boolean IsLinux
    {
        get
        {
#if NETCOREAPP || NET5_0_OR_GREATER
            return RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
#else
            return Environment.OSVersion.Platform == PlatformID.Unix;
#endif
        }
    }
}
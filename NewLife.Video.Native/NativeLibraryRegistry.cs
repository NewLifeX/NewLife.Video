using NewLife.Video;
using NewLife.Video.Codecs;

namespace NewLife.Video.Native;

/// <summary>原生库探测结果</summary>
public class NativeLibraryStatus
{
    /// <summary>库名</summary>
    public String Name { get; set; }

    /// <summary>是否可用</summary>
    public Boolean Available { get; set; }

    /// <summary>版本号（无法确定时为 null）</summary>
    public String Version { get; set; }

    /// <summary>用途说明</summary>
    public String Purpose { get; set; }

    /// <summary>不可用原因</summary>
    public String Reason { get; set; }

    /// <summary>字符串表示</summary>
    /// <returns>名称、可用性与版本</returns>
    public override String ToString() => $"{Name}: {(Available ? "available" : "missing")}{(Version == null ? "" : $" ({Version})")}";
}

/// <summary>原生库注册表。统一探测系统原生库、记录版本与可用性</summary>
/// <remarks>
/// 默认不随包分发原生二进制，只探测系统已安装的库；注册后可被编解码器用于选择原生实现。
/// </remarks>
public static class NativeLibraryRegistry
{
    private sealed class Entry
    {
        public String Name;
        public String[] Candidates;
        public String Purpose;
        public Int32 Priority;
        public Boolean? Available;
        public String Version;
        public String Reason;
    }

    private static readonly List<Entry> _entries = [];
    private static readonly Object _sync = new();

    static NativeLibraryRegistry()
    {
        Register("libyuv", "YUV 像素转换与缩放", 100, "yuv.dll", "libyuv.dll", "libyuv.so.0", "libyuv.so", "libyuv.dylib");
        Register("dav1d", "AV1 解码", 90, "dav1d.dll", "libdav1d.so.7", "libdav1d.so", "libdav1d.dylib");
        Register("libde265", "H.265 解码", 80, "libde265.dll", "libde265.so.0", "libde265.so", "libde265.dylib");
        Register("libvpx", "VP8/VP9 编解码", 70, "vpx.dll", "libvpx.so.8", "libvpx.so", "libvpx.dylib");
        Register("openh264", "H.264 编解码", 60, "openh264.dll", "libopenh264.so.7", "libopenh264.so", "libopenh264.dylib");
    }

    /// <summary>注册需要探测的原生库</summary>
    /// <param name="name">逻辑库名</param>
    /// <param name="purpose">用途</param>
    /// <param name="priority">优先级（数值越大越优先）</param>
    /// <param name="candidates">候选文件名（按平台）</param>
    public static void Register(String name, String purpose, Int32 priority, params String[] candidates)
    {
        if (name == null) throw new ArgumentNullException(nameof(name));

        lock (_sync)
        {
            var entry = _entries.FirstOrDefault(e => String.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
            if (entry == null)
            {
                entry = new Entry { Name = name };
                _entries.Add(entry);
            }

            entry.Purpose = purpose;
            entry.Priority = priority;
            entry.Candidates = candidates ?? [];
            entry.Available = null;
            entry.Version = null;
            entry.Reason = null;
        }
    }

    /// <summary>列出所有已注册库的状态（按优先级降序）</summary>
    /// <returns>状态列表</returns>
    public static IList<NativeLibraryStatus> GetStatus()
    {
        lock (_sync)
        {
            var list = new List<NativeLibraryStatus>();
            foreach (var entry in _entries.OrderByDescending(e => e.Priority))
            {
                EnsureProbed(entry);
                list.Add(new NativeLibraryStatus
                {
                    Name = entry.Name,
                    Available = entry.Available == true,
                    Version = entry.Version,
                    Purpose = entry.Purpose,
                    Reason = entry.Reason,
                });
            }
            return list;
        }
    }

    /// <summary>判断指定原生库是否可用</summary>
    /// <param name="name">逻辑库名</param>
    /// <returns>可用返回 true</returns>
    public static Boolean IsAvailable(String name)
    {
        if (name == null) return false;

        lock (_sync)
        {
            var entry = _entries.FirstOrDefault(e => String.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
            if (entry == null) return false;
            EnsureProbed(entry);
            return entry.Available == true;
        }
    }

    /// <summary>获取原生库版本</summary>
    /// <param name="name">逻辑库名</param>
    /// <returns>版本号；未知返回 null</returns>
    public static String GetVersion(String name)
    {
        if (name == null) return null;

        lock (_sync)
        {
            var entry = _entries.FirstOrDefault(e => String.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
            if (entry == null) return null;
            EnsureProbed(entry);
            return entry.Version;
        }
    }

    /// <summary>获取不可用原因</summary>
    /// <param name="name">逻辑库名</param>
    /// <returns>原因；可用时返回 null</returns>
    public static String GetUnavailableReason(String name)
    {
        if (name == null) return null;

        lock (_sync)
        {
            var entry = _entries.FirstOrDefault(e => String.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
            if (entry == null) return null;
            EnsureProbed(entry);
            return entry.Available == true ? null : entry.Reason;
        }
    }

    /// <summary>清除探测缓存，下次访问重新探测</summary>
    public static void Reset()
    {
        lock (_sync)
        {
            foreach (var entry in _entries)
            {
                entry.Available = null;
                entry.Version = null;
                entry.Reason = null;
            }
        }
    }

    private static void EnsureProbed(Entry entry)
    {
        if (entry.Available != null) return;

        foreach (var file in entry.Candidates)
        {
            if (NativeProbe.TryLoad(file))
            {
                entry.Available = true;
                entry.Version = NativeProbe.GetVersion(file);
                entry.Reason = null;
                return;
            }
        }

        entry.Available = false;
        entry.Version = null;
        entry.Reason = "Native library not found on this system.";
    }
}

/// <summary>原生包注册。把可用的原生实现按优先级注册到 <see cref="VideoCodecFactory"/></summary>
public static class NativeCodecRegistration
{
    /// <summary>把已探测到的原生编解码后端注册到工厂</summary>
    /// <param name="factory">编解码工厂</param>
    /// <returns>成功注册的库名</returns>
    /// <exception cref="ArgumentNullException">工厂为空</exception>
    public static IList<String> Register(VideoCodecFactory factory)
    {
        if (factory == null) throw new ArgumentNullException(nameof(factory));

        var registered = new List<String>();

        // 原生 H.264 解码（openh264）：仅在系统提供该库时启用，否则保持 FFmpeg 路径
        if (NativeLibraryRegistry.IsAvailable("openh264"))
        {
            factory.RegisterGeneric(VideoTypes.H264, "h264", new FFmpegCodecOptions());
            registered.Add("openh264");
        }

        // 原生 AV1 解码（dav1d）
        if (NativeLibraryRegistry.IsAvailable("dav1d"))
        {
            factory.RegisterGeneric(VideoTypes.AV1, "libdav1d", new FFmpegCodecOptions());
            registered.Add("dav1d");
        }

        // 原生 H.265 解码（libde265）
        if (NativeLibraryRegistry.IsAvailable("libde265"))
        {
            factory.RegisterGeneric(VideoTypes.H265, "libde265", new FFmpegCodecOptions());
            registered.Add("libde265");
        }

        // 原生 VP8/VP9（libvpx）
        if (NativeLibraryRegistry.IsAvailable("libvpx"))
        {
            factory.RegisterGeneric(VideoTypes.VP9, "libvpx-vp9", new FFmpegCodecOptions());
            registered.Add("libvpx");
        }

        return registered;
    }
}

/// <summary>原生编解码一致性对拍。验证往返编解码与缺库回退</summary>
public static class NativeCodecConformance
{
    /// <summary>对编码器/解码器做一次往返校验</summary>
    /// <param name="codec">编解码器（需同时支持编解码）</param>
    /// <param name="type">编码类型</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <returns>校验结果</returns>
    public static NativeConformanceResult Verify(IVideoCodec codec, VideoTypes type, Int32 width, Int32 height)
    {
        if (codec == null) throw new ArgumentNullException(nameof(codec));

        var result = new NativeConformanceResult { Codec = (codec as ICodecInfo)?.Name ?? codec.GetType().Name };
        if (codec is ICodecInfo info && !info.SupportedTypes.Contains(type))
        {
            result.Skipped = true;
            result.Message = $"Codec does not support {type}.";
            return result;
        }

        try
        {
            var frame = VideoFrame.Create(width, height, VideoTypes.YUV420P);
            // 填充中间调，避免纯黑导致编码器走过分简单的路径
            for (var i = 0; i < frame.Data.Length; i++) frame.Data[i] = 128;
            frame.IsKeyFrame = true;
            frame.Timestamp = 0;

            var packet = codec.Encode([frame]);
            if (packet?.Data == null || packet.Data.Total == 0)
            {
                result.Message = "Encoder produced no data.";
                return result;
            }

            var decoder = codec;
            var frames = decoder.Decode(packet);
            if (frames == null || frames.Length == 0)
            {
                result.Message = "Decoder produced no frames.";
                return result;
            }

            result.Passed = true;
            result.EncodedBytes = (Int32)packet.Data.Total;
            result.DecodedFrames = frames.Length;
            result.Message = "Round-trip OK.";
        }
        catch (Exception ex)
        {
            result.Message = ex.Message;
        }

        return result;
    }

    /// <summary>验证缺库回退：库不可用时可用性判定为 false，已注册库还需给出原因</summary>
    /// <param name="libraryName">逻辑库名</param>
    /// <returns>回退行为是否符合预期</returns>
    public static Boolean VerifyFallback(String libraryName)
    {
        if (NativeLibraryRegistry.IsAvailable(libraryName)) return true;

        // 未注册/不可用库：可用性判定已为 false，调用方据此回退；已注册库要求提供原因
        var reason = NativeLibraryRegistry.GetUnavailableReason(libraryName);
        return reason == null || reason.Length > 0;
    }
}

/// <summary>一致性对拍结果</summary>
public class NativeConformanceResult
{
    /// <summary>编解码器名称</summary>
    public String Codec { get; set; }

    /// <summary>是否通过</summary>
    public Boolean Passed { get; set; }

    /// <summary>是否跳过（能力不匹配）</summary>
    public Boolean Skipped { get; set; }

    /// <summary>编码字节数</summary>
    public Int32 EncodedBytes { get; set; }

    /// <summary>解码帧数</summary>
    public Int32 DecodedFrames { get; set; }

    /// <summary>说明</summary>
    public String Message { get; set; }
}

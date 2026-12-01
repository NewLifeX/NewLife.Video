using NewLife;
using NewLife.Video.Containers;
using NewLife.Video.FFmpeg;
using NewLife.Video.FMp4;

namespace NewLife.Video;

/// <summary>媒体信息探测结果。封装容器、时长、码率与音视频流信息</summary>
public class MediaInfo
{
    /// <summary>文件路径</summary>
    public String FilePath { get; set; }

    /// <summary>容器格式（如 mp4/ts/flv）</summary>
    public String Container { get; set; }

    /// <summary>文件大小（字节）</summary>
    public Int64 Size { get; set; }

    /// <summary>时长（毫秒）；未知为 0</summary>
    public Int64 Duration { get; set; }

    /// <summary>总码率（bps）；未知为 0</summary>
    public Int64 BitRate { get; set; }

    /// <summary>视频流信息</summary>
    public List<MediaStreamInfo> VideoStreams { get; set; } = [];

    /// <summary>音频流信息</summary>
    public List<MediaStreamInfo> AudioStreams { get; set; } = [];

    /// <summary>是否包含视频流</summary>
    public Boolean HasVideo => VideoStreams.Count > 0;

    /// <summary>是否包含音频流</summary>
    public Boolean HasAudio => AudioStreams.Count > 0;
}

/// <summary>媒体流信息</summary>
public class MediaStreamInfo
{
    /// <summary>流序号</summary>
    public Int32 Index { get; set; }

    /// <summary>流类型（video/audio）</summary>
    public String Type { get; set; }

    /// <summary>编码名称（如 h264/hevc/aac）</summary>
    public String CodecName { get; set; }

    /// <summary>编码长名称</summary>
    public String CodecLongName { get; set; }

    /// <summary>视频宽度</summary>
    public Int32 Width { get; set; }

    /// <summary>视频高度</summary>
    public Int32 Height { get; set; }

    /// <summary>视频帧率</summary>
    public Double FrameRate { get; set; }

    /// <summary>流码率（bps）</summary>
    public Int64 BitRate { get; set; }

    /// <summary>音频采样率</summary>
    public Int32 SampleRate { get; set; }

    /// <summary>音频声道数</summary>
    public Int32 Channels { get; set; }
}

/// <summary>媒体信息探测。优先使用 ffprobe，缺失时回退到内置容器解析</summary>
/// <remarks>
/// ffprobe 路径产出最完整的信息（含码率、编码长名称）；无 ffprobe 时用内置读取器解析
/// MP4/TS/FLV/AVI/MKV 的编码、宽高、帧率、时长，并补充 MP4 音轨信息。
/// </remarks>
public static class MediaInfoProbe
{
    /// <summary>探测媒体信息</summary>
    /// <param name="filePath">媒体文件路径</param>
    /// <param name="ffprobePath">ffprobe 路径，可为空</param>
    /// <param name="preferFFprobe">是否优先使用 ffprobe（默认 true）</param>
    /// <returns>媒体信息；文件不存在抛异常</returns>
    /// <exception cref="ArgumentNullException">路径为空</exception>
    /// <exception cref="FileNotFoundException">文件不存在</exception>
    public static MediaInfo Probe(String filePath, String ffprobePath = null, Boolean preferFFprobe = true)
    {
        if (filePath == null) throw new ArgumentNullException(nameof(filePath));
        if (!File.Exists(filePath)) throw new FileNotFoundException(L.T("Media file not found: {0}.", filePath), filePath);

        if (preferFFprobe)
        {
            var info = TryProbeByFFprobe(filePath, ffprobePath);
            if (info != null) return info;
        }

        return ProbeByContainer(filePath);
    }

    /// <summary>使用 ffprobe 探测；不可用或失败返回 null</summary>
    /// <param name="filePath">媒体文件路径</param>
    /// <param name="ffprobePath">ffprobe 路径，可为空</param>
    /// <returns>媒体信息；失败返回 null</returns>
    public static MediaInfo TryProbeByFFprobe(String filePath, String ffprobePath = null)
    {
        var invoker = new FFmpegInvoker(ffprobePath);
        if (!invoker.IsProbeAvailable()) return null;

        try
        {
            var result = invoker.Execute(BuildFFprobeArgs(filePath));
            if (!result.Success) return null;

            return ParseFFprobeText(result.Output, filePath);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>构建 ffprobe 探测参数（key=value 输出，便于解析）</summary>
    /// <param name="filePath">媒体文件路径</param>
    /// <returns>ffprobe 参数串</returns>
    public static String BuildFFprobeArgs(String filePath)
    {
        const String entries = "format=format_name,duration,bit_rate:stream=index,codec_type,codec_name,codec_long_name,width,height,r_frame_rate,bit_rate,sample_rate,channels";
        var path = filePath != null && filePath.Contains(' ') ? $"\"{filePath}\"" : filePath;
        return $"-v error -of default=noprint_wrappers=1 -show_entries {entries} -i {path}";
    }

    /// <summary>解析 ffprobe key=value 文本输出</summary>
    /// <param name="output">ffprobe 标准输出</param>
    /// <param name="filePath">媒体文件路径</param>
    /// <returns>媒体信息</returns>
    public static MediaInfo ParseFFprobeText(String output, String filePath)
    {
        var info = new MediaInfo { FilePath = filePath };
        if (File.Exists(filePath)) info.Size = new FileInfo(filePath).Length;

        MediaStreamInfo current = null;
        var inStream = false;

        foreach (var raw in (output ?? String.Empty).Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;

            if (line == "[STREAM]") { inStream = true; current = new MediaStreamInfo(); continue; }
            if (line == "[/STREAM]")
            {
                if (current != null) (current.Type == "audio" ? info.AudioStreams : info.VideoStreams).Add(current);
                current = null;
                inStream = false;
                continue;
            }

            var idx = line.IndexOf('=');
            if (idx <= 0) continue;

            var key = line.Substring(0, idx);
            var value = line.Substring(idx + 1);

            if (inStream && current != null)
            {
                switch (key)
                {
                    case "index": current.Index = value.ToInt(); break;
                    case "codec_type": current.Type = value; break;
                    case "codec_name": current.CodecName = value; break;
                    case "codec_long_name": current.CodecLongName = value; break;
                    case "width": current.Width = value.ToInt(); break;
                    case "height": current.Height = value.ToInt(); break;
                    case "r_frame_rate": current.FrameRate = ParseRate(value); break;
                    case "bit_rate": current.BitRate = value.ToLong(); break;
                    case "sample_rate": current.SampleRate = value.ToInt(); break;
                    case "channels": current.Channels = value.ToInt(); break;
                }
            }
            else
            {
                switch (key)
                {
                    case "format_name": info.Container = value; break;
                    case "duration": info.Duration = (Int64)(value.ToDouble() * 1000); break;
                    case "bit_rate": info.BitRate = value.ToLong(); break;
                }
            }
        }

        return info;
    }

    /// <summary>使用内置容器读取器探测（无 ffprobe 时的回退）</summary>
    /// <param name="filePath">媒体文件路径</param>
    /// <returns>媒体信息</returns>
    public static MediaInfo ProbeByContainer(String filePath)
    {
        var info = new MediaInfo
        {
            FilePath = filePath,
            Size = new FileInfo(filePath).Length,
            Container = Path.GetExtension(filePath)?.TrimStart('.').ToLowerInvariant(),
        };

        try
        {
            using var reader = VideoContainerFactory.CreateReader(filePath);
            if (reader != null)
            {
                info.VideoStreams.Add(new MediaStreamInfo
                {
                    Index = 0,
                    Type = "video",
                    CodecName = reader.VideoCodecType.ToString().ToLowerInvariant(),
                    Width = reader.VideoWidth,
                    Height = reader.VideoHeight,
                    FrameRate = reader.FrameRate,
                });
                if (reader.Duration > 0) info.Duration = reader.Duration;
            }
        }
        catch
        {
            // 容器解析失败不阻塞信息返回，保留文件级信息
        }

        // MP4 家族补充音轨信息
        var ext = Path.GetExtension(filePath)?.ToLowerInvariant();
        if (ext is ".mp4" or ".m4v" or ".mov" or ".3gp" or ".3g2")
        {
            try
            {
                using var audio = new Mp4AudioReader(filePath);
                if (audio.AudioInfo.IsValid)
                {
                    info.AudioStreams.Add(new MediaStreamInfo
                    {
                        Index = info.VideoStreams.Count,
                        Type = "audio",
                        CodecName = "aac",
                        SampleRate = audio.AudioInfo.SampleRate,
                        Channels = audio.AudioInfo.Channels,
                    });
                }
            }
            catch
            {
                // 无音轨或格式异常时忽略
            }
        }

        if (info.Duration > 0 && info.Size > 0)
            info.BitRate = info.Duration > 0 ? info.Size * 8 * 1000 / info.Duration : 0;

        return info;
    }

    private static Double ParseRate(String value)
    {
        if (value.IsNullOrEmpty()) return 0;
        var idx = value.IndexOf('/');
        if (idx <= 0) return value.ToDouble();

        var num = value.Substring(0, idx).ToDouble();
        var den = value.Substring(idx + 1).ToDouble();
        return den > 0 ? num / den : 0;
    }
}

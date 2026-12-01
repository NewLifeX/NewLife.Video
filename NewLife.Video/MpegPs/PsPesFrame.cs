namespace NewLife.Video.MpegPs;

/// <summary>MPEG-PS 流类型</summary>
public enum PsStreamType : byte
{
    /// <summary>未知</summary>
    Unknown = 0x00,

    /// <summary>H.264 视频（ISO/IEC 14496-10）</summary>
    H264 = 0x1B,

    /// <summary>H.265/HEVC 视频（ISO/IEC 23008-2）</summary>
    H265 = 0x24,

    /// <summary>AAC 音频（ISO/IEC 13818-7）</summary>
    Aac = 0x0F,

    /// <summary>G.711 A-law 音频</summary>
    G711A = 0x90,

    /// <summary>G.711 μ-law 音频</summary>
    G711U = 0x91,
}

/// <summary>PS 载荷类型</summary>
public enum PsStreamKind
{
    /// <summary>视频</summary>
    Video,

    /// <summary>音频</summary>
    Audio,
}

/// <summary>MPEG-PS 解封装得到的一个 PES 帧</summary>
public class PsPesFrame
{
    /// <summary>载荷类型</summary>
    public PsStreamKind Kind { get; init; }

    /// <summary>PS 流类型</summary>
    public PsStreamType StreamType { get; init; }

    /// <summary>视频编码类型；音频为 <see cref="VideoTypes.Unknown"/></summary>
    public VideoTypes VideoType => StreamType switch
    {
        PsStreamType.H264 => VideoTypes.H264,
        PsStreamType.H265 => VideoTypes.H265,
        _ => VideoTypes.Unknown,
    };

    /// <summary>ES 数据。视频为 Annex B 码流，音频为裸帧</summary>
    public Byte[] Data { get; init; }

    /// <summary>显示时间戳（90kHz）</summary>
    public Int64 Pts { get; init; }

    /// <summary>解码时间戳（90kHz）</summary>
    public Int64 Dts { get; init; }

    /// <summary>显示时间戳（毫秒）</summary>
    public Int64 PtsMs => Pts / 90;

    /// <summary>是否为关键帧</summary>
    public Boolean IsKeyFrame { get; init; }
}

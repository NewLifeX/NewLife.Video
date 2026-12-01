namespace NewLife.Video.Distribution;

/// <summary>流信息快照。描述一路媒体流的编码、参数集与发布统计</summary>
public class StreamInfo
{
    /// <summary>流标识</summary>
    public String StreamId { get; init; }

    /// <summary>视频编码类型</summary>
    public VideoTypes CodecType { get; init; }

    /// <summary>视频宽度（像素），未知时为 0</summary>
    public Int32 Width => VideoConfig?.Width ?? 0;

    /// <summary>视频高度（像素），未知时为 0</summary>
    public Int32 Height => VideoConfig?.Height ?? 0;

    /// <summary>解码器配置（SPS/PPS/VPS 与配置记录）</summary>
    public VideoCodecConfig VideoConfig { get; init; }

    /// <summary>是否已收到关键帧</summary>
    public Boolean HasKeyFrame { get; init; }

    /// <summary>最后一帧的显示时间戳（毫秒）</summary>
    public Int64 LastPts { get; init; }

    /// <summary>最近一次发布时间</summary>
    public DateTime LastPublishTime { get; init; }

    /// <summary>已发布帧数</summary>
    public Int64 PublishedFrames { get; init; }

    /// <summary>因队列溢出丢弃的帧数</summary>
    public Int64 DroppedFrames { get; init; }

    /// <summary>当前订阅者数量</summary>
    public Int32 SubscriberCount { get; init; }

    /// <summary>建议帧率，用于 FLV 元数据</summary>
    public Double FrameRate { get; init; } = 25;

    /// <summary>是否已具备输出条件（有解码器配置且收到关键帧）</summary>
    public Boolean IsReady => HasKeyFrame && VideoConfig != null && VideoConfig.IsValid;
}

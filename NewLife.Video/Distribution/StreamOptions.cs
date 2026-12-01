namespace NewLife.Video.Distribution;

/// <summary>流分发选项</summary>
public class StreamOptions
{
    /// <summary>每个订阅者的队列容量（帧）。默认 32</summary>
    public Int32 QueueCapacity { get; set; } = 32;

    /// <summary>队列溢出时是否丢弃旧帧并等待关键帧。默认 true</summary>
    public Boolean DropStaleFrames { get; set; } = true;

    /// <summary>建议帧率，用于 FLV 元数据。默认 25</summary>
    public Double FrameRate { get; set; } = 25;
}

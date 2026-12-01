namespace NewLife.Video.Processing;

/// <summary>视频处理管线。链式组合多个 IVideoProcessor，自身也是 IVideoProcessor</summary>
/// <remarks>
/// 使用流畅 API：new VideoPipeline().Append(resizer).Append(adjuster).ProcessFrame(frame)
/// 支持动态添加/移除处理器。
/// </remarks>
public class VideoPipeline : IVideoProcessor
{
    private readonly List<IVideoProcessor> _processors = [];

    /// <summary>支持的输入格式（取第一个处理器的支持格式，若无处理器则支持所有）</summary>
    public VideoTypes[] SupportedInputFormats =>
        _processors.Count > 0 ? _processors[0].SupportedInputFormats : [];

    /// <summary>输出格式（取最后一个处理器的输出格式，若无处理器则原样输出）</summary>
    public VideoTypes OutputFormat =>
        _processors.Count > 0 ? _processors[^1].OutputFormat : VideoTypes.RGB24;

    /// <summary>添加处理器到管线末尾</summary>
    /// <param name="processor">处理器</param>
    /// <returns>当前管线（支持链式调用）</returns>
    public VideoPipeline Append(IVideoProcessor processor)
    {
        if (processor == null) throw new ArgumentNullException(nameof(processor));
        _processors.Add(processor);
        return this;
    }

    /// <summary>移除处理器</summary>
    /// <param name="processor">要移除的处理器</param>
    /// <returns>当前管线</returns>
    public VideoPipeline Remove(IVideoProcessor processor)
    {
        _processors.Remove(processor);
        return this;
    }

    /// <summary>获取管线的处理器数量</summary>
    public Int32 Count => _processors.Count;

    /// <summary>处理视频帧，依次经过所有处理器</summary>
    /// <remarks>处理器输入格式不匹配时自动插入 <see cref="ColorSpaceProcessor"/> 做格式转换（仅 RGB24/BGRA32 目标）</remarks>
    /// <param name="frame">输入帧</param>
    /// <returns>处理后的帧</returns>
    public VideoFrame ProcessFrame(VideoFrame frame)
    {
        if (frame == null) throw new ArgumentNullException(nameof(frame));

        var current = frame;
        foreach (var processor in _processors)
        {
            current = EnsureInputFormat(current, processor);
            current = processor.ProcessFrame(current);
        }
        return current;
    }

    /// <summary>按处理器要求自动补齐输入格式</summary>
    private static VideoFrame EnsureInputFormat(VideoFrame frame, IVideoProcessor processor)
    {
        var supported = processor.SupportedInputFormats;
        if (supported == null || supported.Length == 0) return frame;
        if (Array.IndexOf(supported, frame.PixelFormat) >= 0) return frame;

        // 优先转 RGB24，其次处理器声明的第一个格式；只处理处理器通用目标，其余交给处理器自行报错
        var target = Array.IndexOf(supported, VideoTypes.RGB24) >= 0 ? VideoTypes.RGB24 : supported[0];
        if (target != VideoTypes.RGB24 && target != VideoTypes.BGRA32) return frame;

        return new ColorSpaceProcessor(target).ProcessFrame(frame);
    }
}

namespace NewLife.Video.Processing;

/// <summary>色彩空间转换处理器。把 YUV/灰度/高位深帧转换为 RGB24 或 BGRA32，接入处理管线</summary>
/// <remarks>
/// 封装 <see cref="PixelFormatConverter"/> 的定点数批量转换；管线在处理器输入格式不匹配时会自动插入本处理器。
/// 目标格式只支持 RGB24 与 BGRA32（处理器通用形态），其它转换请直接调用 <see cref="PixelFormatConverter"/>。
/// </remarks>
public class ColorSpaceProcessor : IVideoProcessor
{
    /// <summary>目标像素格式（RGB24 或 BGRA32）</summary>
    public VideoTypes TargetFormat { get; }

    /// <summary>支持的输入格式</summary>
    public VideoTypes[] SupportedInputFormats =>
    [
        VideoTypes.RGB24, VideoTypes.BGR24, VideoTypes.BGRA32, VideoTypes.RGBA32, VideoTypes.GRAY8,
        VideoTypes.YUV420P, VideoTypes.NV12, VideoTypes.NV21,
        VideoTypes.P010, VideoTypes.YUV420P10LE, VideoTypes.YUV422P10LE, VideoTypes.YUV444P10LE, VideoTypes.YUV420P12LE,
    ];

    /// <summary>输出格式</summary>
    public VideoTypes OutputFormat => TargetFormat;

    /// <summary>创建色彩空间转换处理器</summary>
    /// <param name="targetFormat">目标像素格式，仅支持 RGB24 与 BGRA32</param>
    /// <exception cref="ArgumentOutOfRangeException">目标格式不受支持</exception>
    public ColorSpaceProcessor(VideoTypes targetFormat = VideoTypes.RGB24)
    {
        if (targetFormat != VideoTypes.RGB24 && targetFormat != VideoTypes.BGRA32)
            throw new ArgumentOutOfRangeException(nameof(targetFormat), L.T("Color space processor only supports RGB24 and BGRA32 targets."));

        TargetFormat = targetFormat;
    }

    /// <summary>处理帧</summary>
    /// <param name="frame">输入帧</param>
    /// <returns>目标格式的帧；输入已为目标格式时原样返回</returns>
    /// <exception cref="ArgumentNullException">帧为空</exception>
    public VideoFrame ProcessFrame(VideoFrame frame)
    {
        if (frame == null) throw new ArgumentNullException(nameof(frame));
        if (frame.PixelFormat == TargetFormat) return frame;

        VideoFrame result;
        if (TargetFormat == VideoTypes.RGB24)
            result = PixelFormatConverter.FromRgb24(PixelFormatConverter.ToRgb24(frame), frame.Width, frame.Height);
        else
            result = PixelFormatConverter.FromBGRA32(PixelFormatConverter.ToBGRA32(frame), frame.Width, frame.Height);

        result.Timestamp = frame.Timestamp;
        result.FrameIndex = frame.FrameIndex;
        result.IsKeyFrame = frame.IsKeyFrame;

        return result;
    }
}

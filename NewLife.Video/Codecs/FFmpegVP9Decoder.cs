using NewLife;
using NewLife.Data;
using NewLife.Video.FFmpeg;

namespace NewLife.Video.Codecs;

/// <summary>FFmpeg VP9 解码器。通过管道调用 ffmpeg 将 VP9 码流解码为原始帧</summary>
/// <remarks>支持硬件解码器与输出像素格式透传，见 <see cref="FFmpegCodecOptions"/>；10-bit VP9 可输出 YUV420P10LE。</remarks>
public class FFmpegVP9Decoder : IVideoCodec, ICodecInfo, IDisposable
{
    private readonly FFmpegInvoker _invoker;
    private readonly FFmpegCodecOptions _options;
    private Int32 _width;
    private Int32 _height;
    private Boolean _disposed;

    /// <summary>编解码器名称</summary>
    public String Name => "FFmpeg VP9 Decoder";

    /// <summary>版本</summary>
    public String Version => "1.0.0";

    /// <summary>支持的编码类型</summary>
    public IReadOnlyCollection<VideoTypes> SupportedTypes => [VideoTypes.VP9];

    /// <summary>有状态编解码器</summary>
    public Boolean IsStateful => true;

    /// <summary>编解码选项</summary>
    public FFmpegCodecOptions Options => _options;

    /// <summary>视频宽度</summary>
    public Int32 Width => _width;

    /// <summary>视频高度</summary>
    public Int32 Height => _height;

    /// <summary>创建 VP9 解码器</summary>
    /// <param name="width">视频宽度（已知时传入）</param>
    /// <param name="height">视频高度（已知时传入）</param>
    /// <param name="options">编解码选项</param>
    public FFmpegVP9Decoder(Int32 width = 0, Int32 height = 0, FFmpegCodecOptions options = null)
    {
        _options = options ?? new FFmpegCodecOptions();
        _invoker = FFmpegArgsBuilder.CreateInvoker(_options);
        _width = width;
        _height = height;
    }

    /// <summary>解码 VP9 数据为原始帧</summary>
    /// <param name="packet">VP9 编码数据包</param>
    /// <returns>解码后的原始帧数组</returns>
    public VideoFrame[] Decode(VPacket packet)
    {
        if (packet?.Data == null) return [];
        var data = packet.Data.GetMemory();
        if (data.Length == 0) return [];

        var args = FFmpegArgsBuilder.BuildDecodeArgs(VideoTypes.VP9, _options, _width, _height);
        var raw = _invoker.ExecutePipeAsync(args, data).GetAwaiter().GetResult();
        if (raw == null || raw.Length == 0) return [];

        var pixelFormat = _options.OutputPixelFormat;
        if (_width <= 0 || _height <= 0) (_width, _height) = GuessResolution(raw.Length, pixelFormat);
        if (_width <= 0 || _height <= 0) return [];

        var frameSize = VideoFrame.CalculateDataSize(_width, _height, pixelFormat);
        var count = raw.Length / frameSize;
        var frames = new VideoFrame[count];
        for (var i = 0; i < count; i++)
        {
            var f = VideoFrame.Create(_width, _height, pixelFormat);
            Array.Copy(raw, i * frameSize, f.Data, 0, Math.Min(frameSize, raw.Length - i * frameSize));
            f.Timestamp = packet.PTS + i * 40;
            f.FrameIndex = packet.FrameIndex + i;
            frames[i] = f;
        }
        return frames;
    }

    /// <summary>编码（未实现）</summary>
    /// <param name="frames">原始帧数组</param>
    /// <returns>永不返回</returns>
    /// <exception cref="NotSupportedException">解码器不支持编码</exception>
    public VPacket Encode(VideoFrame[] frames) => throw new NotSupportedException(L.T("The VP9 decoder does not support encoding."));

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
    }

    #region 辅助

    private static (Int32, Int32) GuessResolution(Int32 size, VideoTypes pixelFormat)
    {
        foreach (var (w, h) in new[] { (3840, 2160), (1920, 1080), (1280, 720), (640, 480), (352, 288) })
        {
            var frameSize = VideoFrame.CalculateDataSize(w, h, pixelFormat);
            if (frameSize > 0 && size % frameSize == 0) return (w, h);
        }
        return (640, 480);
    }

    #endregion
}

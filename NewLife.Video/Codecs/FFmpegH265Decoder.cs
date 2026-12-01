using NewLife;
using NewLife.Data;
using NewLife.Video.FFmpeg;

namespace NewLife.Video.Codecs;

/// <summary>FFmpeg H.265/HEVC 解码器。通过管道调用 ffmpeg 将 H.265 裸流解码为原始帧</summary>
/// <remarks>
/// 支持通过 <see cref="FFmpegCodecOptions.DecoderName"/> 指定 hevc_qsv/hevc_cuvid 等硬件解码器，
/// 通过 <see cref="FFmpegCodecOptions.HwAccel"/> 指定 d3d11va/dxva2 等加速后端，
/// 通过 <see cref="FFmpegCodecOptions.OutputPixelFormat"/> 获得 10-bit（YUV420P10LE）解码结果。
/// </remarks>
public class FFmpegH265Decoder : IVideoCodec, ICodecInfo, IDisposable
{
    private readonly FFmpegInvoker _invoker;
    private readonly FFmpegCodecOptions _options;
    private Int32 _width;
    private Int32 _height;
    private Boolean _disposed;

    /// <summary>编解码器名称</summary>
    public String Name => "FFmpeg H.265 Decoder";

    /// <summary>版本</summary>
    public String Version => "1.0.0";

    /// <summary>支持的编码类型</summary>
    public IReadOnlyCollection<VideoTypes> SupportedTypes => [VideoTypes.H265];

    /// <summary>有状态编解码器</summary>
    public Boolean IsStateful => true;

    /// <summary>编解码选项（硬件解码器、输出像素格式等）</summary>
    public FFmpegCodecOptions Options => _options;

    /// <summary>视频宽度</summary>
    public Int32 Width => _width;

    /// <summary>视频高度</summary>
    public Int32 Height => _height;

    /// <summary>创建 H.265 解码器</summary>
    /// <param name="ffmpegPath">FFmpeg 路径（可空，自动查找）</param>
    /// <param name="width">视频宽度（已知时传入）</param>
    /// <param name="height">视频高度（已知时传入）</param>
    /// <param name="options">编解码选项，可指定 hevc_qsv/hevc_cuvid 等硬件解码器</param>
    public FFmpegH265Decoder(String ffmpegPath = null, Int32 width = 0, Int32 height = 0, FFmpegCodecOptions options = null)
    {
        _options = options ?? new FFmpegCodecOptions();
        if (ffmpegPath != null) _options.FFmpegPath = ffmpegPath;
        _invoker = new FFmpegInvoker(ffmpegPath);
        _width = width;
        _height = height;
    }

    /// <summary>解码 H.265 数据为原始帧</summary>
    /// <param name="packet">H.265 编码数据包（裸流，不含容器）</param>
    /// <returns>解码后的原始帧数组</returns>
    public VideoFrame[] Decode(VPacket packet)
    {
        if (packet?.Data == null) return [];
        var data = packet.Data.GetMemory();
        if (data.Length == 0) return [];

        var args = FFmpegArgsBuilder.BuildDecodeArgs(VideoTypes.H265, _options, _width, _height);
        var raw = _invoker.ExecutePipeAsync(args, data).GetAwaiter().GetResult();
        if (raw == null || raw.Length == 0) return [];

        var pixelFormat = _options.OutputPixelFormat;
        if (_width == 0 || _height == 0) (_width, _height) = GuessResolution(raw.Length, pixelFormat);
        if (_width <= 0 || _height <= 0) return [];

        var frameSize = VideoFrame.CalculateDataSize(_width, _height, pixelFormat);
        var frameCount = raw.Length / frameSize;
        var frames = new VideoFrame[frameCount];

        for (var i = 0; i < frameCount; i++)
        {
            var frame = VideoFrame.Create(_width, _height, pixelFormat);
            Array.Copy(raw, i * frameSize, frame.Data, 0, Math.Min(frameSize, raw.Length - i * frameSize));
            frame.Timestamp = packet.PTS + i * 40;
            frame.IsKeyFrame = packet.IsKeyFrame && i == 0;
            frame.FrameIndex = packet.FrameIndex + i;
            frames[i] = frame;
        }
        return frames;
    }

    /// <summary>编码（未实现）</summary>
    /// <param name="frames">原始帧数组</param>
    /// <returns>永不返回</returns>
    /// <exception cref="NotSupportedException">解码器不支持编码</exception>
    public VPacket Encode(VideoFrame[] frames) => throw new NotSupportedException(L.T("The H.265 decoder does not support encoding."));

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
    }

    #region 辅助

    /// <summary>按输出数据量反推宽高</summary>
    private static (Int32, Int32) GuessResolution(Int32 size, VideoTypes pixelFormat)
    {
        foreach (var (w, h) in CommonResolutions)
        {
            var frameSize = VideoFrame.CalculateDataSize(w, h, pixelFormat);
            if (frameSize > 0 && size % frameSize == 0) return (w, h);
        }
        return (0, 0);
    }

    private static readonly (Int32 W, Int32 H)[] CommonResolutions =
    [
        (3840, 2160), (2560, 1440), (1920, 1080), (1280, 720), (640, 480), (352, 288),
    ];

    #endregion
}

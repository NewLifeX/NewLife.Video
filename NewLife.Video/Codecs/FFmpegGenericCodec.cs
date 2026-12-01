using NewLife;
using NewLife.Data;
using NewLife.Video.FFmpeg;

namespace NewLife.Video.Codecs;

/// <summary>通用 FFmpeg 编解码器。按编码器/解码器名称动态创建，覆盖 MPEG-2/MPEG-4/H.263/ProRes/DNxHD/AVS/VVC 等长尾格式</summary>
/// <remarks>
/// 与 <see cref="FFmpegH264Decoder"/> 等专用类相比，本类型不绑定具体编码标准：
/// 输入/输出封装与编解码器名称由 <see cref="FFmpegCodecOptions"/> 与 <c>codecName</c> 指定，
/// 像素格式支持 8-bit 与 10/12-bit（见 <see cref="VideoTypesHelper.IsHighBitDepth"/>）。
/// 编解码能力取决于用户安装的 FFmpeg 构建。
/// </remarks>
public class FFmpegGenericCodec : IVideoCodec, ICodecInfo, IDisposable
{
    private readonly FFmpegInvoker _invoker;
    private readonly FFmpegCodecOptions _options;
    private readonly VideoTypes _videoType;
    private readonly String _codecName;
    private Int32 _width;
    private Int32 _height;
    private Boolean _disposed;

    /// <summary>编解码器名称</summary>
    public String Name => $"FFmpeg Generic {_codecName ?? _videoType.ToString()} Codec";

    /// <summary>版本</summary>
    public String Version => "1.0.0";

    /// <summary>支持的编码类型</summary>
    public IReadOnlyCollection<VideoTypes> SupportedTypes => [_videoType];

    /// <summary>有状态编解码器</summary>
    public Boolean IsStateful => true;

    /// <summary>视频宽度（解码后可知）</summary>
    public Int32 Width => _width;

    /// <summary>视频高度（解码后可知）</summary>
    public Int32 Height => _height;

    /// <summary>编解码选项</summary>
    public FFmpegCodecOptions Options => _options;

    /// <summary>创建通用 FFmpeg 编解码器</summary>
    /// <param name="videoType">编码类型（长尾格式可用 <see cref="VideoTypes.Custom"/>）</param>
    /// <param name="codecName">FFmpeg 编解码器名称，如 mpeg2video/prores_ks；null 时按编码类型推断</param>
    /// <param name="width">宽度（0 表示解码时自动探测）</param>
    /// <param name="height">高度（0 表示解码时自动探测）</param>
    /// <param name="options">编解码选项，可为 null</param>
    public FFmpegGenericCodec(VideoTypes videoType, String codecName = null, Int32 width = 0, Int32 height = 0, FFmpegCodecOptions options = null)
    {
        _videoType = videoType;
        _codecName = codecName;
        _width = width;
        _height = height;
        _options = options ?? new FFmpegCodecOptions();
        _invoker = FFmpegArgsBuilder.CreateInvoker(_options);
    }

    /// <summary>解码编码流为原始帧</summary>
    /// <param name="packet">编码数据包</param>
    /// <returns>解码后的帧数组；FFmpeg 不可用或无输出时返回空数组</returns>
    public VideoFrame[] Decode(VPacket packet)
    {
        if (packet?.Data == null) return [];

        var data = packet.Data.GetMemory();
        if (data.Length == 0) return [];

        var options = _options.Clone();
        options.DecoderName ??= _codecName;

        var args = FFmpegArgsBuilder.BuildDecodeArgs(_videoType, options, _width, _height);
        var raw = _invoker.ExecutePipeAsync(args, data).GetAwaiter().GetResult();
        if (raw == null || raw.Length == 0) return [];

        if (_width <= 0 || _height <= 0)
            (_width, _height) = InferSize(raw.Length, options.OutputPixelFormat);
        if (_width <= 0 || _height <= 0) return [];

        var frameSize = VideoFrame.CalculateDataSize(_width, _height, options.OutputPixelFormat);
        if (frameSize <= 0) return [];

        var count = raw.Length / frameSize;
        var frames = new VideoFrame[count];
        for (var i = 0; i < count; i++)
        {
            var frame = VideoFrame.Create(_width, _height, options.OutputPixelFormat);
            Array.Copy(raw, i * frameSize, frame.Data, 0, Math.Min(frameSize, raw.Length - i * frameSize));
            frame.Timestamp = packet.PTS + i * 40;
            frame.IsKeyFrame = packet.IsKeyFrame && i == 0;
            frame.FrameIndex = packet.FrameIndex + i;
            frames[i] = frame;
        }

        return frames;
    }

    /// <summary>编码原始帧为编码流</summary>
    /// <param name="frames">原始帧数组，要求尺寸与像素格式一致</param>
    /// <returns>编码数据包</returns>
    /// <exception cref="ArgumentNullException">帧数组为空</exception>
    /// <exception cref="NotSupportedException">帧的尺寸或像素格式不一致</exception>
    /// <exception cref="InvalidOperationException">FFmpeg 未产出数据（编码器缺失或参数非法）</exception>
    public VPacket Encode(VideoFrame[] frames)
    {
        if (frames == null || frames.Length == 0) throw new ArgumentNullException(nameof(frames));

        var first = frames[0];
        if (first == null) throw new ArgumentNullException(nameof(frames));
        var pixelFormat = first.PixelFormat;
        var width = first.Width;
        var height = first.Height;

        foreach (var frame in frames)
        {
            if (frame.Width != width || frame.Height != height || frame.PixelFormat != pixelFormat)
                throw new NotSupportedException(L.T("All frames must share the same size and pixel format when using the generic FFmpeg codec."));
        }
        if (_width > 0 && _height > 0 && (width != _width || height != _height))
            throw new NotSupportedException(L.T("Frame size {0}x{1} does not match the codec size {2}x{3}.", width, height, _width, _height));

        var frameSize = VideoFrame.CalculateDataSize(width, height, pixelFormat);
        var raw = new Byte[frameSize * frames.Length];
        for (var i = 0; i < frames.Length; i++)
        {
            var frameData = frames[i].Data;
            if (frameData == null) throw new ArgumentNullException(nameof(frames));
            Array.Copy(frameData, 0, raw, i * frameSize, Math.Min(frameSize, frameData.Length));
        }

        var options = _options.Clone();
        options.InputPixelFormat = pixelFormat;
        options.EncoderName ??= _codecName;

        var args = FFmpegArgsBuilder.BuildEncodeArgs(_videoType, options, width, height);
        var encoded = _invoker.ExecutePipeAsync(args, raw).GetAwaiter().GetResult();
        if (encoded == null || encoded.Length == 0)
            throw new InvalidOperationException(L.T("FFmpeg produced no output. Check that the encoder [{0}] exists in your FFmpeg build.", options.EncoderName ?? _videoType.ToString()));

        return new VPacket
        {
            Data = new ArrayPacket(encoded),
            CodecType = _videoType,
            PTS = first.Timestamp,
            IsKeyFrame = true,
            FrameIndex = first.FrameIndex,
        };
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
    }

    #region 辅助

    /// <summary>按输出数据量与像素格式反推宽高</summary>
    private static (Int32 Width, Int32 Height) InferSize(Int32 length, VideoTypes pixelFormat)
    {
        foreach (var (w, h) in CommonResolutions)
        {
            var size = VideoFrame.CalculateDataSize(w, h, pixelFormat);
            if (size > 0 && length % size == 0) return (w, h);
        }
        return (0, 0);
    }

    private static readonly (Int32 W, Int32 H)[] CommonResolutions =
    [
        (3840, 2160), (2560, 1440), (1920, 1080), (1280, 720),
        (720, 576), (704, 576), (640, 480), (352, 288), (320, 240), (176, 144),
    ];

    #endregion
}

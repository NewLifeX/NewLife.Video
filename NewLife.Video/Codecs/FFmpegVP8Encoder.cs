using NewLife;
using NewLife.Data;
using NewLife.Video.FFmpeg;

namespace NewLife.Video.Codecs;

/// <summary>FFmpeg VP8 编码器。将 YUV420P 帧通过 FFmpeg 管道编码为 IVF/VP8 流</summary>
public class FFmpegVP8Encoder : IVideoCodec, ICodecInfo, IDisposable
{
    private readonly FFmpegInvoker _invoker;
    private Int32 _width;
    private Int32 _height;

    /// <summary>获取名称</summary>
    public String Name => "FFmpeg VP8 Encoder";
    /// <summary>获取版本号</summary>
    public String Version => "1.0.0";
    /// <summary>获取支持的编码类型</summary>
    public IReadOnlyCollection<VideoTypes> SupportedTypes => [VideoTypes.VP8];
    /// <summary>是否有状态编解码器</summary>
    public Boolean IsStateful => true;

    /// <summary>初始化 FFmpegVP8Encoder 实例</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    public FFmpegVP8Encoder(Int32 width = 640, Int32 height = 480)
    {
        _invoker = new FFmpegInvoker();
        _width = width;
        _height = height;
    }

    /// <summary>解码视频数据包</summary>
    /// <param name="packet">视频数据包</param>
    /// <returns>解码得到的视频帧</returns>
    public VideoFrame[] Decode(VPacket packet) => throw new NotSupportedException(L.T("The VP8 encoder does not support decoding."));

    /// <summary>编码视频帧</summary>
    /// <param name="frames">待编码的视频帧</param>
    /// <returns>编码后的视频数据包</returns>
    public VPacket Encode(VideoFrame[] frames)
    {
        if (frames == null || frames.Length == 0) return new VPacket { Data = new ArrayPacket(new Byte[0]), CodecType = VideoTypes.VP8 };

        var rawData = new Byte[frames.Length * _width * _height * 3 / 2];
        var offset = 0;
        foreach (var f in frames)
        {
            if (f.Data == null) continue;
            var len = Math.Min(f.Data.Length, _width * _height * 3 / 2);
            Array.Copy(f.Data, 0, rawData, offset, len);
            offset += len;
        }

        var args = $"-f rawvideo -pix_fmt yuv420p -s {_width}x{_height} -r 25 -i pipe:0 -c:v libvpx -f ivf pipe:1";
        var result = _invoker.ExecutePipeAsync(args, rawData).GetAwaiter().GetResult();

        return new VPacket
        {
            Data = result != null ? new ArrayPacket(result) : new ArrayPacket(new Byte[0]),
            CodecType = VideoTypes.VP8,
            IsKeyFrame = true,
            FrameIndex = frames.Length > 0 ? frames[0].FrameIndex : 0
        };
    }

    /// <summary>释放资源</summary>
    public void Dispose() { if (_disposed) return; _disposed = true; }
    private Boolean _disposed;
}

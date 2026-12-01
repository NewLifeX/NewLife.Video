using NewLife.Data;
using NewLife.Imaging;
using NewLife.Imaging.Codecs;
using NewLife.Video.Imaging;
using NewLife;

namespace NewLife.Video.Codecs;

/// <summary>MJPEG 编解码器。编解码委托 NewLife.Imaging，纯托管无原生依赖</summary>
/// <remarks>
/// 编码：RGB24/YUV420P → 彩色基线 JPEG（4:2:0），质量可配
/// 解码：JPEG → RGB24，1 分量灰度与 3 分量彩色均可
/// Video 侧 RGB24 采用 BGR 字节序，跨界时只改格式标签并在必要时做通道对齐
/// </remarks>
public class MjpegCodec : IVideoCodec, ICodecInfo
{
    private static readonly JpegCodec _jpegEncoder = new();

    #region ICodecInfo

    /// <summary>获取名称</summary>
    public String Name => "MJPEG";
    /// <summary>获取版本号</summary>
    public String Version => "1.2.0";
    /// <summary>获取支持的编码类型</summary>
    public IReadOnlyCollection<VideoTypes> SupportedTypes => [VideoTypes.MJPEG];
    /// <summary>是否有状态编解码器</summary>
    public Boolean IsStateful => false;

    #endregion

    #region 解码

    /// <summary>解码 MJPEG 数据为原始帧（RGB24）</summary>
    /// <param name="packet">JPEG 数据包</param>
    /// <returns>解码帧；数据非法时抛异常，内部解码失败时回退灰色占位帧</returns>
    /// <exception cref="InvalidOperationException">缺少 JPEG SOI 标记</exception>
    public VideoFrame[] Decode(VPacket packet)
    {
        if (packet?.Data == null) return [];
        var span = packet.Data.GetSpan();
        if (span.Length < 2 || span[0] != 0xFF || span[1] != 0xD8)
            throw new InvalidOperationException(L.T("Invalid JPEG: missing SOI marker."));

        try
        {
            // 按 BGR 解码，与 Video 侧 RGB24 的字节序对齐
            var image = ImageCodecs.Decode(packet.Data.GetMemory(), PixelFormat.Bgr24);
            var frame = image.ToVideoFrame();
            frame.PixelFormat = VideoTypes.RGB24;
            frame.Timestamp = packet.PTS;
            frame.IsKeyFrame = true;
            frame.FrameIndex = packet.FrameIndex;
            return [frame];
        }
        catch
        {
            // 解码失败时回退：返回灰色占位帧
            var (w, h) = ParseJpegDimensions(span);
            var frame = VideoFrame.Create(w, h, VideoTypes.RGB24);
            for (var i = 0; i < frame.Data.Length; i++) frame.Data[i] = 128;
            frame.Timestamp = packet.PTS;
            frame.IsKeyFrame = true;
            frame.FrameIndex = packet.FrameIndex;
            return [frame];
        }
    }

    /// <summary>快速解析 JPEG 尺寸（不解码图像数据）</summary>
    private static (Int32 Width, Int32 Height) ParseJpegDimensions(ReadOnlySpan<Byte> data)
    {
        var i = 2;
        while (i < data.Length - 1)
        {
            if (data[i] != 0xFF) break;
            var marker = data[i + 1];
            if (marker == 0xC0 || marker == 0xC2)
            {
                if (i + 7 < data.Length)
                    return ((data[i + 7] << 8) | data[i + 8], (data[i + 5] << 8) | data[i + 6]);
            }
            if (marker == 0xDA) break;
            if (marker == 0xD0 || (marker >= 0xD8 && marker <= 0xD9)) { i += 2; continue; }
            if (i + 2 < data.Length) { var sl = (data[i + 2] << 8) | data[i + 3]; i += 2 + sl; }
            else break;
        }
        return (640, 480);
    }

    #endregion

    #region 编码

    /// <summary>编码原始帧为 MJPEG</summary>
    /// <param name="frames">帧数组，取首帧</param>
    /// <returns>JPEG 数据包</returns>
    /// <exception cref="ArgumentNullException">帧数组为空</exception>
    /// <exception cref="NotSupportedException">像素格式不是 RGB24 或 YUV420P</exception>
    public VPacket Encode(VideoFrame[] frames)
    {
        if (frames == null || frames.Length == 0) throw new ArgumentNullException(nameof(frames));

        var jpeg = Encode(frames[0], 75);
        return new VPacket { Data = new ArrayPacket(jpeg), CodecType = VideoTypes.MJPEG, PTS = frames[0].Timestamp, IsKeyFrame = true, FrameIndex = frames[0].FrameIndex };
    }

    /// <summary>编码单帧为 JPEG 字节数组</summary>
    /// <param name="frame">帧（RGB24 或 YUV420P）</param>
    /// <param name="quality">JPEG 质量 1-100，默认 75</param>
    /// <returns>JPEG 数据</returns>
    /// <exception cref="ArgumentNullException">帧为空</exception>
    /// <exception cref="NotSupportedException">像素格式不支持</exception>
    public Byte[] Encode(VideoFrame frame, Int32 quality = 75)
    {
        if (frame == null) throw new ArgumentNullException(nameof(frame));
        if (frame.PixelFormat is not (VideoTypes.RGB24 or VideoTypes.YUV420P))
            throw new NotSupportedException(L.T("Unsupported pixel format: {0}.", frame.PixelFormat));

        if (quality < 1) quality = 1;
        else if (quality > 100) quality = 100;

        // 彩色基线 JPEG（4:2:0）由 NewLife.Imaging 编码；Video 侧 RGB24 为 BGR 序，此处只换格式标签
        return _jpegEncoder.Encode(ToBgrImage(frame), quality);
    }

    #endregion

    #region 辅助

    /// <summary>把视频帧包装为 BGR 字节序的图像帧，尽可能复用原缓冲</summary>
    /// <param name="frame">视频帧（RGB24 或 YUV420P）</param>
    /// <returns>图像帧</returns>
    private static ImageFrame ToBgrImage(VideoFrame frame)
    {
        var image = frame.ToImage();
        if (image.Format == PixelFormat.Bgr24) return image;

        // Video 的 RGB24 字节序为 B G R，与 Imaging 的 Rgb24 标签相反，此处只改标签不搬数据
        return new ImageFrame(image.Width, image.Height, PixelFormat.Bgr24, image.Stride, image.Data);
    }

    #endregion
}


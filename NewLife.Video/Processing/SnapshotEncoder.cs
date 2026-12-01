using NewLife.Data;
using NewLife.Imaging;
using NewLife.Imaging.Codecs;
using NewLife.Video.FFmpeg;
using NewLife.Video.Imaging;

namespace NewLife.Video.Processing;

/// <summary>快照格式编码器。将 VideoFrame 编码为 JPEG/PNG/WebP/BMP/TIFF/GIF/AVIF 等图像格式</summary>
/// <remarks>
/// 图像编码统一委托 NewLife.Imaging（PngCodec/GifCodec/WebPCodec/BmpCodec/TiffCodec/JpegCodec），Video 只做帧格式桥接；
/// AVIF 通过 FFmpeg 管道编码。支持将快照保存到文件或返回字节数组。
/// <para>使用示例：
/// <code>
/// var jpegBytes = SnapshotEncoder.EncodeToJpeg(frame, quality: 85);
/// var pngBytes = SnapshotEncoder.EncodeToPng(frame);
/// SnapshotEncoder.SaveSnapshot(frame, "snapshot.webp", SnapshotFormat.WebP);
/// </code>
/// </para>
/// </remarks>
public static class SnapshotEncoder
{
    /// <summary>将 VideoFrame 编码为 JPEG 字节数组</summary>
    /// <param name="frame">视频帧（需为 YUV420P 或 RGB24 格式）</param>
    /// <param name="quality">JPEG 质量 1-100（默认 85）</param>
    /// <returns>JPEG 字节数组</returns>
    public static Byte[] EncodeToJpeg(VideoFrame frame, Int32 quality = 85)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));

        // 使用内置 MjpegCodec 编码（内部委托 Imaging）
        var codec = new Codecs.MjpegCodec();
        return codec.Encode(frame, quality);
    }

    /// <summary>将 VideoFrame 编码为 PNG 字节数组</summary>
    /// <param name="frame">视频帧</param>
    /// <returns>PNG 字节数组</returns>
    public static Byte[] EncodeToPng(VideoFrame frame)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));
        return new PngCodec().Encode(PrepareImage(frame), 0);
    }

    /// <summary>将 VideoFrame 编码为 WebP 字节数组（Lossless）</summary>
    /// <param name="frame">视频帧</param>
    /// <param name="quality">质量参数（无损模式下无效，保留兼容）</param>
    /// <returns>WebP 字节数组</returns>
    public static Byte[] EncodeToWebP(VideoFrame frame, Int32 quality = 80)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));
        return new WebPCodec().Encode(PrepareImage(frame), quality);
    }

    /// <summary>将 VideoFrame 编码为 BMP 字节数组</summary>
    /// <param name="frame">视频帧（需为 RGB24 或 BGR24 格式）</param>
    /// <returns>BMP 字节数组</returns>
    public static Byte[] EncodeToBmp(VideoFrame frame)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));
        return new BmpCodec().Encode(PrepareImage(frame), 0);
    }

    /// <summary>将 VideoFrame 编码为 TIFF 字节数组</summary>
    /// <param name="frame">视频帧</param>
    /// <param name="compression">压缩算法（默认 none，可选 none/lzw/zip/jpeg，none 走纯托管）</param>
    /// <returns>TIFF 字节数组</returns>
    public static Byte[] EncodeToTiff(VideoFrame frame, String compression = "none")
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));

        // 无压缩时使用纯托管编码
        if (compression == "none" || compression.IsNullOrEmpty())
            return new TiffCodec().Encode(PrepareImage(frame), 0);

        // LZW/ZIP/JPEG 压缩通过 FFmpeg 管道
        return EncodeViaFFmpeg(frame, "tiff", $"-c:v tiff -compression_algo {compression}");
    }

    /// <summary>将 VideoFrame 编码为 GIF 字节数组</summary>
    /// <param name="frame">视频帧</param>
    /// <returns>GIF 字节数组</returns>
    public static Byte[] EncodeToGif(VideoFrame frame)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));
        return new GifCodec().Encode(PrepareImage(frame), 0);
    }

    /// <summary>将 VideoFrame 编码为 AVIF 字节数组（FFmpeg 管道，需 libaom-av1）</summary>
    /// <param name="frame">视频帧</param>
    /// <param name="quality">质量 1-100（默认 50，越高越好）</param>
    /// <returns>AVIF 字节数组</returns>
    public static Byte[] EncodeToAvif(VideoFrame frame, Int32 quality = 50)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));
        var crf = 63 - (Int32)(quality / 100.0 * 51); // 映射质量到 CRF 范围（12-63）
        if (crf < 12) crf = 12;
        if (crf > 63) crf = 63;
        return EncodeViaFFmpeg(frame, "avif", $"-c:v libaom-av1 -crf {crf} -still-picture 1 -cpu-used 4");
    }

    /// <summary>保存视频帧为图像文件</summary>
    /// <param name="frame">视频帧</param>
    /// <param name="filePath">输出文件路径</param>
    /// <param name="format">目标格式（默认根据扩展名自动推断）</param>
    /// <param name="quality">质量参数（JPEG/WebP 使用）</param>
    public static void SaveSnapshot(VideoFrame frame, String filePath, SnapshotFormat? format = null, Int32 quality = 85)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));
        if (String.IsNullOrEmpty(filePath)) throw new ArgumentNullException(nameof(filePath));

        var fmt = format ?? InferFormat(filePath);
        var data = fmt switch
        {
            SnapshotFormat.Jpeg => EncodeToJpeg(frame, quality),
            SnapshotFormat.Png => EncodeToPng(frame),
            SnapshotFormat.WebP => EncodeToWebP(frame, quality),
            SnapshotFormat.Bmp => EncodeToBmp(frame),
            SnapshotFormat.Tiff => EncodeToTiff(frame),
            SnapshotFormat.Gif => EncodeToGif(frame),
            SnapshotFormat.Avif => EncodeToAvif(frame, quality),
            _ => throw new NotSupportedException(L.T("Unsupported snapshot format: {0}.", fmt)),
        };

        File.WriteAllBytes(filePath, data);
    }

    #region 辅助

    /// <summary>通过 FFmpeg 管道编码单帧为指定图像格式</summary>
    private static Byte[] EncodeViaFFmpeg(VideoFrame frame, String ext, String codecArgs)
    {
        var (pixFmt, rawData) = PrepareRawData(frame);

        var invoker = new FFmpegInvoker();
        if (!invoker.IsAvailable()) return [];

        try
        {
            var args = $"-f rawvideo -pix_fmt {pixFmt} -s {frame.Width}x{frame.Height} -i pipe:0 -frames:v 1 {codecArgs} -f image2 pipe:1";
            return invoker.ExecutePipeAsync(args, rawData).GetAwaiter().GetResult() ?? [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>准备 rawvideo 格式数据，返回 (pix_fmt_name, raw_bytes)</summary>
    private static (String pixFmt, Byte[] data) PrepareRawData(VideoFrame frame)
    {
        if (frame.PixelFormat == VideoTypes.YUV420P)
        {
            var data = new Byte[frame.Data.Length];
            Array.Copy(frame.Data, data, frame.Data.Length);
            return ("yuv420p", data);
        }

        if (frame.PixelFormat == VideoTypes.RGB24)
        {
            var data = new Byte[frame.Data.Length];
            Array.Copy(frame.Data, data, frame.Data.Length);
            return ("rgb24", data);
        }

        if (frame.PixelFormat == VideoTypes.BGRA32)
        {
            var data = new Byte[frame.Data.Length];
            Array.Copy(frame.Data, data, frame.Data.Length);
            return ("bgra", data);
        }

        // 尝试通过 ffmpeg 转换为 yuv420p
        var pixFmt = frame.PixelFormat switch
        {
            VideoTypes.NV12 => "nv12",
            VideoTypes.NV21 => "nv21",
            _ => "yuv420p",
        };

        var raw = new Byte[frame.Data.Length];
        Array.Copy(frame.Data, raw, frame.Data.Length);

        var invoker = new FFmpegInvoker();
        if (!invoker.IsAvailable()) return ("yuv420p", raw);

        try
        {
            var args = $"-f rawvideo -pix_fmt {pixFmt} -s {frame.Width}x{frame.Height} -i pipe:0 -f rawvideo -pix_fmt yuv420p pipe:1";
            var converted = invoker.ExecutePipeAsync(args, raw).GetAwaiter().GetResult();
            return converted != null ? ("yuv420p", converted) : ("yuv420p", raw);
        }
        catch
        {
            return ("yuv420p", raw);
        }
    }

    /// <summary>把视频帧转换为 Imaging 图像帧，供各编码器统一使用</summary>
    /// <param name="frame">视频帧</param>
    /// <returns>图像帧</returns>
    internal static ImageFrame PrepareImage(VideoFrame frame)
    {
        switch (frame.PixelFormat)
        {
            case VideoTypes.RGB24:
            case VideoTypes.BGR24:
            case VideoTypes.BGRA32:
            case VideoTypes.RGBA32:
            case VideoTypes.GRAY8:
            case VideoTypes.YUV420P:
            case VideoTypes.NV12:
            case VideoTypes.NV21:
            case VideoTypes.YUV422P:
            case VideoTypes.YUV444P:
                return frame.ToImage();
            default:
                // 高位深等格式先转 RGB24 再交给 Imaging
                var rgb = PixelFormatConverter.ToRgb24(frame);
                return PixelFormatConverter.FromRgb24(rgb, frame.Width, frame.Height).ToImage();
        }
    }
    /// <summary>根据文件路径推断快照格式</summary>
    private static SnapshotFormat InferFormat(String filePath)
    {
        var ext = Path.GetExtension(filePath)?.ToLowerInvariant();
        return ext switch
        {
            ".jpg" or ".jpeg" => SnapshotFormat.Jpeg,
            ".png" => SnapshotFormat.Png,
            ".webp" => SnapshotFormat.WebP,
            ".bmp" => SnapshotFormat.Bmp,
            ".tif" or ".tiff" => SnapshotFormat.Tiff,
            ".gif" => SnapshotFormat.Gif,
            ".avif" => SnapshotFormat.Avif,
            _ => SnapshotFormat.Jpeg,
        };
    }

    #endregion
}

/// <summary>快照图像格式枚举</summary>
public enum SnapshotFormat
{
    /// <summary>JPEG 格式（纯托管编码）</summary>
    Jpeg,

    /// <summary>PNG 格式（FFmpeg 编码）</summary>
    Png,

    /// <summary>WebP 格式（FFmpeg 编码）</summary>
    WebP,

    /// <summary>BMP 格式（纯托管编码）</summary>
    Bmp,

    /// <summary>TIFF 格式（FFmpeg 管道编码）</summary>
    Tiff,

    /// <summary>GIF 格式（FFmpeg 管道编码，单帧）</summary>
    Gif,

    /// <summary>AVIF 格式（FFmpeg 管道编码，需 libaom-av1）</summary>
    Avif,
}

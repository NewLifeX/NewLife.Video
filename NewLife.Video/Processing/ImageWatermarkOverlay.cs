using NewLife.Imaging;
using NewLife.Imaging.Processing;
using NewLife.Video.Imaging;

namespace NewLife.Video.Processing;

/// <summary>图像水印叠加处理器。在视频帧上叠加 PNG/JPEG 等图像水印，支持 Alpha 混合、缩放与透明度</summary>
/// <remarks>
/// 图像解码、缩放与 Alpha 合成统一交给 NewLife.Imaging 完成（<see cref="ImageFile"/>、<see cref="ImageProcessor"/>），
/// Video 侧只负责 <see cref="VideoFrame"/> ↔ <see cref="ImageFrame"/> 的桥接，不重复实现图像编解码。
/// 水印图像在构造时一次性加载，处理帧时仅做合成，适合逐帧循环调用。
/// </remarks>
public class ImageWatermarkOverlay : IVideoProcessor, IDisposable
{
    private Boolean _disposed;

    /// <summary>支持的输入像素格式</summary>
    public VideoTypes[] SupportedInputFormats =>
    [
        VideoTypes.RGB24, VideoTypes.BGR24, VideoTypes.BGRA32, VideoTypes.RGBA32,
        VideoTypes.YUV420P, VideoTypes.NV12, VideoTypes.NV21,
    ];

    /// <summary>输出像素格式（BGRA32，与 Video 侧字节序一致）</summary>
    public VideoTypes OutputFormat => VideoTypes.BGRA32;

    /// <summary>水印图像（BGRA32，已应用透明度与缩放）</summary>
    public ImageFrame Watermark { get; }

    /// <summary>水印左上角 X 坐标</summary>
    public Int32 X { get; }

    /// <summary>水印左上角 Y 坐标</summary>
    public Int32 Y { get; }

    /// <summary>不透明度（0.0=全透明，1.0=不透明）</summary>
    public Double Opacity { get; }

    /// <summary>从图像文件创建图像水印</summary>
    /// <param name="imagePath">水印图像路径（PNG/JPEG/BMP/GIF/WebP/TIFF 等）</param>
    /// <param name="x">左上角 X 坐标</param>
    /// <param name="y">左上角 Y 坐标</param>
    /// <param name="opacity">不透明度，0.0~1.0</param>
    /// <param name="scale">缩放比例，1.0 表示原始尺寸</param>
    /// <exception cref="ArgumentNullException">路径为空</exception>
    /// <exception cref="FileNotFoundException">文件不存在</exception>
    public ImageWatermarkOverlay(String imagePath, Int32 x = 10, Int32 y = 10, Double opacity = 1.0, Double scale = 1.0)
        : this(LoadWatermark(imagePath), x, y, opacity, scale)
    {
    }

    /// <summary>从图像帧创建图像水印</summary>
    /// <param name="watermark">水印图像帧</param>
    /// <param name="x">左上角 X 坐标</param>
    /// <param name="y">左上角 Y 坐标</param>
    /// <param name="opacity">不透明度，0.0~1.0</param>
    /// <param name="scale">缩放比例，1.0 表示原始尺寸</param>
    /// <exception cref="ArgumentNullException">水印图像为空</exception>
    public ImageWatermarkOverlay(ImageFrame watermark, Int32 x = 10, Int32 y = 10, Double opacity = 1.0, Double scale = 1.0)
    {
        if (watermark == null) throw new ArgumentNullException(nameof(watermark));

        X = x;
        Y = y;
        Opacity = opacity < 0 ? 0 : opacity > 1 ? 1 : opacity;

        var image = watermark;
        if (scale > 0 && Math.Abs(scale - 1.0) > 0.001)
        {
            var width = Math.Max(1, (Int32)Math.Round(image.Width * scale));
            var height = Math.Max(1, (Int32)Math.Round(image.Height * scale));
            image = ImageProcessor.Resize(image, width, height, ImageResizeMode.Bilinear);
        }

        Watermark = image.Format == PixelFormat.Bgra32 ? image : ImageProcessor.Convert(image, PixelFormat.Bgra32);
        if (Opacity < 1.0) Watermark = WithOpacity(Watermark, Opacity);
    }

    /// <summary>叠加水印到视频帧</summary>
    /// <param name="frame">输入帧</param>
    /// <returns>叠加后的 BGRA32 帧，时间戳与关键帧标记沿用输入帧</returns>
    /// <exception cref="ArgumentNullException">帧为空</exception>
    /// <exception cref="NotSupportedException">像素格式不支持</exception>
    public VideoFrame ProcessFrame(VideoFrame frame)
    {
        if (frame == null) throw new ArgumentNullException(nameof(frame));
        if (!SupportedInputFormats.Contains(frame.PixelFormat))
            throw new NotSupportedException(L.T("Unsupported pixel format for image watermark: {0}.", frame.PixelFormat));

        // 统一为 BGRA32（NewLife.Imaging 与 Video 的 BGRA32 字节序一致），再交给 Imaging 合成
        var bgra = frame.PixelFormat == VideoTypes.BGRA32
            ? frame
            : PixelFormatConverter.FromBGRA32(PixelFormatConverter.ToBGRA32(frame), frame.Width, frame.Height);

        var background = bgra.ToImage();
        var composite = ImageProcessor.Composite(background, Watermark, X, Y, ImageBlendMode.SourceOver);
        var result = composite.ToVideoFrame();

        result.Timestamp = frame.Timestamp;
        result.IsKeyFrame = frame.IsKeyFrame;
        result.FrameIndex = frame.FrameIndex;

        return result;
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
    }

    #region 辅助

    private static ImageFrame LoadWatermark(String imagePath)
    {
        if (imagePath == null) throw new ArgumentNullException(nameof(imagePath));
        if (!File.Exists(imagePath)) throw new FileNotFoundException(L.T("Watermark image not found: {0}.", imagePath), imagePath);

        return ImageFile.Load(imagePath);
    }

    /// <summary>复制一份并缩放 Alpha 通道，实现整体透明度（不修改调用方图像）</summary>
    private static ImageFrame WithOpacity(ImageFrame image, Double opacity)
    {
        var factor = (Int32)Math.Round(opacity * 255);
        var result = ImageFrame.Create(image.Width, image.Height, PixelFormat.Bgra32);
        for (var y = 0; y < image.Height; y++)
        {
            var source = image.GetRowSpan(y);
            var target = result.GetRowSpan(y);
            source.CopyTo(target);
            for (var x = 3; x < target.Length; x += 4)
                target[x] = (Byte)(target[x] * factor / 255);
        }
        return result;
    }

    #endregion
}

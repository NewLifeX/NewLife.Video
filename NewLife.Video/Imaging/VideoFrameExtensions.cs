using NewLife.Imaging;
using NewLife.Imaging.Processing;
using NewLife.Video.Processing;

namespace NewLife.Video.Imaging;

/// <summary>视频帧与图像帧互转扩展</summary>
/// <remarks>
/// 只做像素数据搬运与格式映射，不复制时间戳、关键帧等视频语义。
/// YUV 平面格式统一转换为 RGB24 后交给 NewLife.Imaging，反向转换输出 8 位打包格式。
/// </remarks>
public static class VideoFrameExtensions
{
    /// <summary>将视频帧转换为图像帧</summary>
    /// <param name="frame">视频帧</param>
    /// <param name="matrix">YUV 转 RGB 使用的色彩矩阵，默认 BT.601</param>
    /// <returns>图像帧；打包格式在紧密排列时直接复用原缓冲区</returns>
    /// <exception cref="ArgumentNullException">帧为空</exception>
    /// <exception cref="ArgumentOutOfRangeException">宽度或高度不是正数</exception>
    /// <exception cref="ArgumentException">像素数据不完整</exception>
    /// <exception cref="NotSupportedException">像素格式不支持转换</exception>
    public static ImageFrame ToImage(this VideoFrame frame, YuvMatrix matrix = YuvMatrix.Bt601)
    {
        if (frame == null) throw new ArgumentNullException(nameof(frame));
        if (frame.Width <= 0) throw new ArgumentOutOfRangeException(nameof(frame), "Frame width must be positive");
        if (frame.Height <= 0) throw new ArgumentOutOfRangeException(nameof(frame), "Frame height must be positive");
        if (frame.Data == null) throw new ArgumentException("Frame data is null", nameof(frame));

        return frame.PixelFormat switch
        {
            VideoTypes.RGB24 => WrapPacked(frame, PixelFormat.Rgb24),
            VideoTypes.BGR24 => WrapPacked(frame, PixelFormat.Bgr24),
            VideoTypes.BGRA32 => WrapPacked(frame, PixelFormat.Bgra32),
            VideoTypes.RGBA32 => WrapPacked(frame, PixelFormat.Rgba32),
            VideoTypes.GRAY8 => WrapPacked(frame, PixelFormat.Gray8),
            VideoTypes.YUV420P => FromYuv420(frame, matrix, false),
            VideoTypes.NV12 => FromYuv420(frame, matrix, false),
            VideoTypes.NV21 => FromYuv420(frame, matrix, true),
            VideoTypes.YUV422P => FromYuvPlanar(frame, matrix, 2, 1),
            VideoTypes.YUV444P => FromYuvPlanar(frame, matrix, 1, 1),
            _ => throw new NotSupportedException($"Video pixel format {frame.PixelFormat} cannot be converted to ImageFrame."),
        };
    }

    /// <summary>将图像帧转换为视频帧</summary>
    /// <param name="image">图像帧</param>
    /// <returns>视频帧；像素数据按行紧密排列</returns>
    /// <exception cref="ArgumentNullException">图像帧为空</exception>
    /// <exception cref="NotSupportedException">像素格式不支持转换</exception>
    public static VideoFrame ToVideoFrame(this ImageFrame image)
    {
        if (image == null) throw new ArgumentNullException(nameof(image));

        var (videoFormat, targetFormat) = image.Format switch
        {
            PixelFormat.Gray8 => (VideoTypes.GRAY8, PixelFormat.Gray8),
            PixelFormat.Rgb24 => (VideoTypes.RGB24, PixelFormat.Rgb24),
            PixelFormat.Bgr24 => (VideoTypes.BGR24, PixelFormat.Bgr24),
            PixelFormat.Rgba32 => (VideoTypes.RGBA32, PixelFormat.Rgba32),
            PixelFormat.Bgra32 => (VideoTypes.BGRA32, PixelFormat.Bgra32),
            PixelFormat.Gray16 or PixelFormat.GrayFloat32 => (VideoTypes.GRAY8, PixelFormat.Gray8),
            PixelFormat.Rgb48 or PixelFormat.RgbFloat32 or PixelFormat.Cmyk32 => (VideoTypes.RGB24, PixelFormat.Rgb24),
            PixelFormat.Rgba64 or PixelFormat.RgbaFloat32 => (VideoTypes.RGBA32, PixelFormat.Rgba32),
            _ => throw new NotSupportedException($"Image pixel format {image.Format} cannot be converted to VideoFrame."),
        };

        var source = image.Format == targetFormat ? image : ImageProcessor.Convert(image, targetFormat);
        var bytesPerPixel = targetFormat.GetBytesPerPixel();
        var rowBytes = source.Width * bytesPerPixel;
        var data = new Byte[rowBytes * source.Height];
        for (var y = 0; y < source.Height; y++)
            source.GetRowSpan(y).CopyTo(data.AsSpan(y * rowBytes, rowBytes));

        return new VideoFrame
        {
            Width = source.Width,
            Height = source.Height,
            PixelFormat = videoFormat,
            Data = data,
            YStride = rowBytes,
            UVStride = source.Width / 2,
        };
    }

    private static ImageFrame WrapPacked(VideoFrame frame, PixelFormat format)
    {
        var rowBytes = frame.Width * format.GetBytesPerPixel();
        var stride = frame.YStride >= rowBytes ? frame.YStride : rowBytes;
        var offset = frame.YOffset > 0 ? frame.YOffset : 0;
        var length = (Int64)offset + (Int64)stride * (frame.Height - 1) + rowBytes;
        if (length > frame.Data.Length)
            throw new ArgumentException("Frame data is smaller than the image requires", nameof(frame));

        if (stride == rowBytes && offset == 0)
            return new ImageFrame(frame.Width, frame.Height, format, rowBytes, frame.Data.AsMemory(0, rowBytes * frame.Height));

        var data = new Byte[rowBytes * frame.Height];
        for (var y = 0; y < frame.Height; y++)
            frame.Data.AsSpan(offset + y * stride, rowBytes).CopyTo(data.AsSpan(y * rowBytes, rowBytes));

        return new ImageFrame(frame.Width, frame.Height, format, rowBytes, data);
    }

    private static ImageFrame FromYuv420(VideoFrame frame, YuvMatrix matrix, Boolean nv21)
    {
        var width = frame.Width;
        var height = frame.Height;
        if ((width & 1) != 0 || (height & 1) != 0)
            throw new NotSupportedException("YUV420 and NV12/NV21 require even width and height.");

        var ySize = width * height;
        var chromaWidth = width / 2;
        var chromaHeight = height / 2;
        var chromaSize = chromaWidth * chromaHeight;
        var packed = new Byte[ySize + chromaSize * 2];

        CopyPlane(frame, frame.YOffset, frame.YStride, width, height, packed, 0, width);

        if (frame.PixelFormat is VideoTypes.NV12 or VideoTypes.NV21)
        {
            var uvRowBytes = width;
            var uvStride = frame.UVStride >= uvRowBytes ? frame.UVStride : uvRowBytes;
            var uvOffset = frame.UOffset > 0 ? frame.UOffset : ySize;
            for (var y = 0; y < chromaHeight; y++)
                frame.Data.AsSpan(uvOffset + y * uvStride, uvRowBytes).CopyTo(packed.AsSpan(ySize + y * uvRowBytes, uvRowBytes));

            var rgb = nv21
                ? PixelFormatConverter.NV21ToRGB24(packed, width, height, matrix)
                : PixelFormatConverter.NV12ToRGB24(packed, width, height, matrix);
            return new ImageFrame(width, height, PixelFormat.Rgb24, width * 3, rgb);
        }

        var uOffset = frame.UOffset > 0 ? frame.UOffset : ySize;
        var vOffset = frame.VOffset > 0 ? frame.VOffset : ySize + chromaSize;
        CopyPlane(frame, uOffset, frame.UVStride, chromaWidth, chromaHeight, packed, ySize, chromaWidth);
        CopyPlane(frame, vOffset, frame.UVStride, chromaWidth, chromaHeight, packed, ySize + chromaSize, chromaWidth);

        var yuvRgb = PixelFormatConverter.YUV420PToRGB24(packed, width, height, matrix);
        return new ImageFrame(width, height, PixelFormat.Rgb24, width * 3, yuvRgb);
    }

    private static ImageFrame FromYuvPlanar(VideoFrame frame, YuvMatrix matrix, Int32 horizontalSubsample, Int32 verticalSubsample)
    {
        var width = frame.Width;
        var height = frame.Height;
        var chromaWidth = horizontalSubsample == 1 ? width : (width + 1) / 2;
        var chromaHeight = verticalSubsample == 1 ? height : (height + 1) / 2;
        var uvStride = frame.UVStride >= chromaWidth ? frame.UVStride : chromaWidth;
        var uOffset = frame.UOffset > 0 ? frame.UOffset : width * height;
        var vOffset = frame.VOffset > 0 ? frame.VOffset : uOffset + chromaWidth * chromaHeight;
        var (c0, c1, c2, c3, c4, shift) = GetCoefficients(matrix);

        var rgb = new Byte[width * height * 3];
        for (var y = 0; y < height; y++)
        {
            var yRow = frame.YOffset + y * (frame.YStride >= width ? frame.YStride : width);
            var uRow = uOffset + y / verticalSubsample * uvStride;
            var vRow = vOffset + y / verticalSubsample * uvStride;
            var dstRow = y * width * 3;
            for (var x = 0; x < width; x++)
            {
                var c = frame.Data[yRow + x] - 16;
                var d = frame.Data[uRow + x / horizontalSubsample] - 128;
                var e = frame.Data[vRow + x / horizontalSubsample] - 128;

                var di = dstRow + x * 3;
                rgb[di] = Clamp((c0 * c + c1 * e + shift) >> 8);
                rgb[di + 1] = Clamp((c0 * c - c2 * d - c3 * e + shift) >> 8);
                rgb[di + 2] = Clamp((c0 * c + c4 * d + shift) >> 8);
            }
        }

        return new ImageFrame(width, height, PixelFormat.Rgb24, width * 3, rgb);
    }

    private static void CopyPlane(VideoFrame frame, Int32 offset, Int32 stride, Int32 width, Int32 height, Byte[] destination, Int32 destinationOffset, Int32 destinationStride)
    {
        if (offset < 0) offset = 0;
        if (stride < width) stride = width;
        var required = (Int64)offset + (Int64)stride * (height - 1) + width;
        if (required > frame.Data.Length)
            throw new ArgumentException("Frame plane data is incomplete", nameof(frame));

        for (var y = 0; y < height; y++)
            frame.Data.AsSpan(offset + y * stride, width).CopyTo(destination.AsSpan(destinationOffset + y * destinationStride, width));
    }

    private static (Int32 c0, Int32 c1, Int32 c2, Int32 c3, Int32 c4, Int32 shift) GetCoefficients(YuvMatrix matrix) => matrix switch
    {
        YuvMatrix.Bt709 => (313, 446, 108, 226, 564, 128),
        _ => (298, 409, 100, 208, 517, 128),
    };

    private static Byte Clamp(Int32 value) => (Byte)(value < 0 ? 0 : value > 255 ? 255 : value);
}

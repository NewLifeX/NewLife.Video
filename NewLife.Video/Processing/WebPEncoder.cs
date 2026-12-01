using NewLife.Imaging;
using NewLife.Imaging.Codecs;
using NewLife.Video.Imaging;

namespace NewLife.Video.Processing;

/// <summary>WebP 编码器（兼容转发）。编码已下沉到 NewLife.Imaging 的 WebPCodec（Lossless）</summary>
/// <remarks>保留公开 API 供既有调用方过渡；新代码请直接使用 NewLife.Imaging。</remarks>
[Obsolete("Use NewLife.Imaging.Codecs.WebPCodec instead.")]
public static class WebPEncoder
{
    /// <summary>将 RGB24 字节数组编码为 WebP Lossless</summary>
    /// <param name="rgbData">RGB24 像素数据（长度不小于 width*height*3）</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <returns>WebP 字节数组</returns>
    /// <exception cref="ArgumentNullException">数据为空</exception>
    /// <exception cref="ArgumentOutOfRangeException">宽高非正数</exception>
    /// <exception cref="ArgumentException">数据长度不足</exception>
    public static Byte[] Encode(Byte[] rgbData, Int32 width, Int32 height)
    {
        if (rgbData == null) throw new ArgumentNullException(nameof(rgbData));
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (rgbData.Length < width * height * 3) throw new ArgumentException(L.T("Insufficient data length."), nameof(rgbData));

        return EncodeFrame(PixelFormatConverter.FromRgb24(rgbData, width, height));
    }

    /// <summary>将视频帧编码为 WebP Lossless</summary>
    /// <param name="frame">视频帧</param>
    /// <returns>WebP 字节数组</returns>
    /// <exception cref="ArgumentNullException">帧为空</exception>
    public static Byte[] EncodeFrame(VideoFrame frame)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));

        return new WebPCodec().Encode(SnapshotEncoder.PrepareImage(frame), 0);
    }
}

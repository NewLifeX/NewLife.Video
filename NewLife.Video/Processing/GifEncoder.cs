using NewLife.Imaging;
using NewLife.Imaging.Codecs;
using NewLife.Video.Imaging;

namespace NewLife.Video.Processing;

/// <summary>GIF 编码器（兼容转发）。编码已下沉到 NewLife.Imaging 的 GifCodec</summary>
/// <remarks>保留公开 API 供既有调用方过渡；新代码请直接使用 NewLife.Imaging。</remarks>
[Obsolete("Use NewLife.Imaging.Codecs.GifCodec instead.")]
public static class GifEncoder
{
    /// <summary>将 RGB24 字节数组编码为单帧 GIF</summary>
    /// <param name="rgbData">RGB24 像素数据（长度不小于 width*height*3）</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <returns>GIF 字节数组</returns>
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

    /// <summary>将视频帧编码为单帧 GIF</summary>
    /// <param name="frame">视频帧</param>
    /// <returns>GIF 字节数组</returns>
    /// <exception cref="ArgumentNullException">帧为空</exception>
    public static Byte[] EncodeFrame(VideoFrame frame)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));

        return new GifCodec().Encode(SnapshotEncoder.PrepareImage(frame), 0);
    }

    /// <summary>将多帧 RGB24 数据编码为 GIF 动画</summary>
    /// <param name="frames">帧序列（每帧长度不小于 width*height*3）</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="delayCentiseconds">每帧延时（百分之一秒，默认 10 即 100ms）</param>
    /// <param name="loopCount">循环次数，0 表示无限循环</param>
    /// <returns>GIF 动画字节数组</returns>
    /// <exception cref="ArgumentNullException">帧序列或某一帧为空</exception>
    /// <exception cref="ArgumentException">帧序列为空或数据长度不足</exception>
    public static Byte[] EncodeAnimation(IReadOnlyList<Byte[]> frames, Int32 width, Int32 height, Int32 delayCentiseconds = 10, Int32 loopCount = 0)
    {
        if (frames == null) throw new ArgumentNullException(nameof(frames));
        if (frames.Count == 0) throw new ArgumentException(L.T("Insufficient data length."), nameof(frames));

        var images = new List<ImageFrame>(frames.Count);
        foreach (var data in frames)
        {
            if (data == null) throw new ArgumentNullException(nameof(frames));
            if (data.Length < width * height * 3) throw new ArgumentException(L.T("Insufficient data length."), nameof(frames));

            images.Add(PixelFormatConverter.FromRgb24(data, width, height).ToImage());
        }

        var gif = new GifCodec().EncodeAnimation(images, delayCentiseconds * 10, loopCount);

        // Imaging 当前写入 87a 头但同时写入 NETSCAPE/GCE 扩展，按 GIF89a 规范修正版本字节
        if (gif.Length >= 6 && gif[4] == 0x37) gif[4] = 0x39;

        return gif;
    }
}

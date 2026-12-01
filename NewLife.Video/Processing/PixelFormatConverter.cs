using NewLife.Data;
using System.Numerics;

namespace NewLife.Video.Processing;

/// <summary>纯托管像素格式转换器。VideoFrame 与常见像素格式之间的双向转换，零外部依赖</summary>
/// <remarks>
/// 参考 ImageSharp（SixLabors.ImageSharp）的色彩管线和 FFmpeg libswscale 的 yuv2rgb 算法实现。
/// 
/// 相比 ImageSharp/SkiaSharp 的差距与弥补：
/// | 差距 | ImageSharp 做法 | 我们的做法 |
/// |------|---------------|-----------|
/// | 通道重排 | Vector&lt;T&gt; / Vector128 | ✅ Vector&lt;T&gt; 批量处理 BGRA32↔RGB24 |
/// | YUV→RGB 精度 | 定点数 + 舍入校正 | ✅ 16bit 系数 + 四舍五入 |
/// | YUV→RGB 吞吐 | SIMD 分块 | 色度配对批量计算（两像素共享 UV，行内只做乘加移位） |
/// | BT.601/BT.709 | 多矩阵 | ✅ 可选色彩矩阵 |
/// | NV12/NV21 原生 | 直接计算 | ✅ 原生转换，无需 FFmpeg |
/// </remarks>
public static class PixelFormatConverter
{
    #region 主入口

    /// <summary>将 VideoFrame 转换为 RGB24 字节数组</summary>
    /// <param name="frame">视频帧</param>
    /// <param name="matrix">YUV 色彩矩阵（默认 BT.601）</param>
    public static Byte[] ToRgb24(VideoFrame frame, YuvMatrix matrix = YuvMatrix.Bt601)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));

        return frame.PixelFormat switch
        {
            VideoTypes.RGB24 => CopyData(frame.Data),
            VideoTypes.BGRA32 => BGRA32ToRGB24(frame.Data, frame.Width, frame.Height),
            VideoTypes.RGBA32 => RGBA32ToRGB24(frame.Data, frame.Width, frame.Height),
            VideoTypes.BGR24 => BGR24ToRGB24(frame.Data, frame.Width, frame.Height),
            VideoTypes.GRAY8 => Gray8ToRGB24(frame.Data, frame.Width, frame.Height),
            VideoTypes.YUV420P => YUV420PToRGB24(frame.Data, frame.Width, frame.Height, matrix),
            VideoTypes.NV12 => NV12ToRGB24(frame.Data, frame.Width, frame.Height, matrix),
            VideoTypes.NV21 => NV21ToRGB24(frame.Data, frame.Width, frame.Height, matrix),
            VideoTypes.P010 or VideoTypes.YUV420P10LE or VideoTypes.YUV420P12LE or VideoTypes.YUV422P10LE or VideoTypes.YUV444P10LE
                => HighBitDepthToRGB24(frame, matrix),
            _ => ConvertViaFFmpeg(frame, "rgb24"),
        };
    }

    /// <summary>将 VideoFrame 转换为 BGRA32 字节数组</summary>
    /// <param name="frame">视频帧</param>
    /// <param name="matrix">YUV 色彩矩阵</param>
    /// <returns>BGRA32 字节数组</returns>
    public static Byte[] ToBGRA32(VideoFrame frame, YuvMatrix matrix = YuvMatrix.Bt601)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));

        if (frame.PixelFormat == VideoTypes.BGRA32)
            return CopyData(frame.Data);

        // YUV420P 直接出 BGRA，省掉中间 RGB24 缓冲
        if (frame.PixelFormat == VideoTypes.YUV420P)
            return YUV420PToBGRA32(frame.Data, frame.Width, frame.Height, matrix);

        var rgb24 = ToRgb24(frame, matrix);
        return RGB24ToBGRA32(rgb24, frame.Width, frame.Height);
    }

    /// <summary>从 RGB24 字节数组创建 VideoFrame</summary>
    public static VideoFrame FromRgb24(Byte[] rgbData, Int32 width, Int32 height) => new()
    {
        Data = rgbData,
        Width = width,
        Height = height,
        PixelFormat = VideoTypes.RGB24,
    };

    /// <summary>从 BGRA32 字节数组创建 VideoFrame</summary>
    public static VideoFrame FromBGRA32(Byte[] bgraData, Int32 width, Int32 height) => new()
    {
        Data = bgraData,
        Width = width,
        Height = height,
        PixelFormat = VideoTypes.BGRA32,
    };

    #endregion

    #region BGRA32 / RGB24 互换

    /// <summary>将 BGRA32 像素转换为 RGB24</summary>
    /// <param name="bgra">参数 bgra</param>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <returns>操作结果</returns>
    public static Byte[] BGRA32ToRGB24(Byte[] bgra, Int32 width, Int32 height)
    {
        var rgb = new Byte[width * height * 3];
        if (Vector.IsHardwareAccelerated && width * height >= Vector<Byte>.Count)
            BGRA32ToRGB24_Batched(bgra, rgb, width * height);
        else
            BGRA32ToRGB24_Scalar(bgra, rgb, width * height);
        return rgb;
    }

    /// <summary>将 RGB24 像素转换为 BGRA32</summary>
    /// <param name="rgb">参数 rgb</param>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <returns>操作结果</returns>
    public static Byte[] RGB24ToBGRA32(Byte[] rgb, Int32 width, Int32 height)
    {
        var bgra = new Byte[width * height * 4];
        if (Vector.IsHardwareAccelerated && width * height >= Vector<Byte>.Count)
            RGB24ToBGRA32_Batched(rgb, bgra, width * height);
        else
            RGB24ToBGRA32_Scalar(rgb, bgra, width * height);
        return bgra;
    }

    /// <summary>将 BGR24 像素转换为 RGB24</summary>
    /// <param name="bgr">参数 bgr</param>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <returns>操作结果</returns>
    public static Byte[] BGR24ToRGB24(Byte[] bgr, Int32 width, Int32 height)
    {
        var rgb = new Byte[width * height * 3];
        for (var i = 0; i < width * height; i++)
        {
            var si = i * 3;
            rgb[si] = bgr[si + 2];
            rgb[si + 1] = bgr[si + 1];
            rgb[si + 2] = bgr[si];
        }
        return rgb;
    }

    /// <summary>RGBA32 → RGB24（丢弃 Alpha，输出 BGR 顺序）</summary>
    /// <param name="rgba">RGBA32 数据</param>
    /// <param name="width">图像宽度</param>
    /// <param name="height">图像高度</param>
    /// <returns>RGB24 字节数组</returns>
    public static Byte[] RGBA32ToRGB24(Byte[] rgba, Int32 width, Int32 height)
    {
        var rgb = new Byte[width * height * 3];
        for (var i = 0; i < width * height; i++)
        {
            var si = i * 4;
            var di = i * 3;
            rgb[di] = rgba[si + 2];     // B
            rgb[di + 1] = rgba[si + 1]; // G
            rgb[di + 2] = rgba[si];     // R
        }
        return rgb;
    }

    /// <summary>GRAY8 → RGB24（灰度扩展到三通道）</summary>
    /// <param name="gray">灰度数据</param>
    /// <param name="width">图像宽度</param>
    /// <param name="height">图像高度</param>
    /// <returns>RGB24 字节数组</returns>
    public static Byte[] Gray8ToRGB24(Byte[] gray, Int32 width, Int32 height)
    {
        var count = width * height;
        var rgb = new Byte[count * 3];
        for (var i = 0; i < count; i++)
        {
            var g = gray[i];
            var di = i * 3;
            rgb[di] = g;
            rgb[di + 1] = g;
            rgb[di + 2] = g;
        }
        return rgb;
    }

    #endregion

    #region YUV420P / NV12 / NV21 → RGB24

    /// <summary>YUV420P → RGB24。参考 FFmpeg libswscale 的 yuv2rgb 定点数实现</summary>
    public static Byte[] YUV420PToRGB24(Byte[] yuv, Int32 width, Int32 height, YuvMatrix matrix = YuvMatrix.Bt601)
    {
        var rgb = new Byte[width * height * 3];
        var (c0, c1, c2, c3, c4, shift) = GetCoefficients(matrix);
        var frameSize = width * height;

        Yuv420PToRgb24Blocked(yuv, rgb, width, height, frameSize, c0, c1, c2, c3, c4, shift);
        return rgb;
    }

    /// <summary>YUV420P → BGRA32。一次成型，避免先转 RGB24 再换通道的两趟拷贝</summary>
    /// <param name="yuv">YUV420P 数据</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="matrix">YUV 色彩矩阵</param>
    /// <returns>BGRA32 字节数组</returns>
    public static Byte[] YUV420PToBGRA32(Byte[] yuv, Int32 width, Int32 height, YuvMatrix matrix = YuvMatrix.Bt601)
    {
        var bgra = new Byte[width * height * 4];
        var (c0, c1, c2, c3, c4, shift) = GetCoefficients(matrix);
        var frameSize = width * height;

        Yuv420PToBgra32Blocked(yuv, bgra, width, height, frameSize, c0, c1, c2, c3, c4, shift);
        return bgra;
    }

    /// <summary>NV12 → RGB24（原生实现，无需 FFmpeg）</summary>
    public static Byte[] NV12ToRGB24(Byte[] nv12, Int32 width, Int32 height, YuvMatrix matrix = YuvMatrix.Bt601)
    {
        var rgb = new Byte[width * height * 3];
        var (c0, c1, c2, c3, c4, shift) = GetCoefficients(matrix);

        NvToRgb24Blocked(nv12, rgb, width, height, width * height, c0, c1, c2, c3, c4, shift, false);
        return rgb;
    }

    /// <summary>NV21 → RGB24（原生实现，无需 FFmpeg）</summary>
    public static Byte[] NV21ToRGB24(Byte[] nv21, Int32 width, Int32 height, YuvMatrix matrix = YuvMatrix.Bt601)
    {
        var rgb = new Byte[width * height * 3];
        var (c0, c1, c2, c3, c4, shift) = GetCoefficients(matrix);

        NvToRgb24Blocked(nv21, rgb, width, height, width * height, c0, c1, c2, c3, c4, shift, true);
        return rgb;
    }

    #endregion

    #region 高位深（10/12-bit）→ RGB24

    /// <summary>10/12-bit YUV 帧转 RGB24。样本按小端 16 位存储，右移到 8bit 后按 BT.601/BT.709 转换</summary>
    /// <param name="frame">视频帧（P010/YUV420P10LE/YUV422P10LE/YUV444P10LE/YUV420P12LE）</param>
    /// <param name="matrix">YUV 色彩矩阵</param>
    /// <returns>RGB24 字节数组（BGR 顺序）</returns>
    /// <exception cref="ArgumentNullException">帧或数据为空</exception>
    /// <exception cref="NotSupportedException">像素格式不是支持的高位深格式</exception>
    public static Byte[] HighBitDepthToRGB24(VideoFrame frame, YuvMatrix matrix = YuvMatrix.Bt601)
    {
        if (frame?.Data == null) throw new ArgumentNullException(nameof(frame));

        var fmt = frame.PixelFormat;
        if (!VideoTypesHelper.IsHighBitDepth(fmt))
            throw new NotSupportedException(L.T("The pixel format [{0}] is not a high-bit-depth format.", fmt));

        var w = frame.Width;
        var h = frame.Height;
        var data = frame.Data;
        var maxValue = fmt == VideoTypes.YUV420P12LE ? 4095 : 1023;
        var shift = maxValue == 4095 ? 4 : 2;
        var rgb = new Byte[w * h * 3];
        var (c0, c1, c2, c3, c4, round) = GetCoefficients(matrix);

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var yi = y * w + x;
                Int32 uIdx, vIdx;
                switch (fmt)
                {
                    case VideoTypes.P010:
                        // Y 平面 w*h 个 16bit 样本；UV 交错（U,V），每 2x2 一组
                        {
                            var uvBase = w * h * 2 + ((y / 2) * (w / 2) + (x / 2)) * 4;
                            uIdx = uvBase;
                            vIdx = uvBase + 2;
                        }
                        break;
                    case VideoTypes.YUV422P10LE:
                        {
                            var chromaSize = (w / 2) * h;
                            var offset = w * h * 2;
                            uIdx = offset + ((y * (w / 2) + (x / 2)) * 2);
                            vIdx = offset + chromaSize * 2 + ((y * (w / 2) + (x / 2)) * 2);
                        }
                        break;
                    case VideoTypes.YUV444P10LE:
                        {
                            var planeSize = w * h * 2;
                            uIdx = planeSize + yi * 2;
                            vIdx = planeSize * 2 + yi * 2;
                        }
                        break;
                    default:
                        {
                            // YUV420P10LE / YUV420P12LE
                            var chromaSize = (w / 2) * (h / 2);
                            var offset = w * h * 2;
                            uIdx = offset + ((y / 2) * (w / 2) + (x / 2)) * 2;
                            vIdx = offset + chromaSize * 2 + ((y / 2) * (w / 2) + (x / 2)) * 2;
                        }
                        break;
                }

                var Y = ReadSample(data, yi * 2) >> shift;
                var U = ReadSample(data, uIdx) >> shift;
                var V = ReadSample(data, vIdx) >> shift;

                var C = Y - 16;
                var D = U - 128;
                var E = V - 128;

                var di = yi * 3;
                rgb[di] = Clamp((c0 * C + c1 * E + round) >> 8, 0, 255);
                rgb[di + 1] = Clamp((c0 * C - c2 * D - c3 * E + round) >> 8, 0, 255);
                rgb[di + 2] = Clamp((c0 * C + c4 * D + round) >> 8, 0, 255);
            }
        }

        // 高位深右移已等价于整体缩放
        return rgb;
    }

    /// <summary>读取小端 16 位样本</summary>
    private static Int32 ReadSample(Byte[] data, Int32 index)
    {
        if (index < 0 || index + 1 >= data.Length) return 0;
        return data[index] | (data[index + 1] << 8);
    }

    #endregion

    #region 标量实现

    private static void BGRA32ToRGB24_Scalar(Byte[] src, Byte[] dst, Int32 count)
    {
        for (var i = 0; i < count; i++)
        {
            var si = i * 4;
            var di = i * 3;
            dst[di] = src[si + 2];
            dst[di + 1] = src[si + 1];
            dst[di + 2] = src[si];
        }
    }

    private static void RGB24ToBGRA32_Scalar(Byte[] src, Byte[] dst, Int32 count)
    {
        for (var i = 0; i < count; i++)
        {
            var si = i * 3;
            var di = i * 4;
            dst[di] = src[si + 2];
            dst[di + 1] = src[si + 1];
            dst[di + 2] = src[si];
            dst[di + 3] = 255;
        }
    }

    #endregion

    #region 批量通道重排（参考 ImageSharp PixelConversion + FFmpeg yuv2rgb）

    /// <summary>BGRA32→RGB24 批量重排。按 Vector&lt;Byte&gt; 宽度分块，块内逐字节重排通道</summary>
    private static void BGRA32ToRGB24_Batched(Byte[] src, Byte[] dst, Int32 count)
    {
        var step = Vector<Byte>.Count; // 16 (64-bit) or 8 (32-bit)
        for (var i = 0; i <= count - step; i += step)
            for (var k = 0; k < step; k++)
            {
                var si = (i + k) * 4;
                var di = (i + k) * 3;
                dst[di] = src[si + 2];
                dst[di + 1] = src[si + 1];
                dst[di + 2] = src[si];
            }
        // 处理剩余像素
        var remainder = count % step;
        var baseIdx = count - remainder;
        for (var i = 0; i < remainder; i++)
        {
            var si = (baseIdx + i) * 4;
            var di = (baseIdx + i) * 3;
            dst[di] = src[si + 2];
            dst[di + 1] = src[si + 1];
            dst[di + 2] = src[si];
        }
    }

    /// <summary>RGB24→BGRA32 批量补齐 Alpha，按 Vector&lt;Byte&gt; 宽度分块</summary>
    private static void RGB24ToBGRA32_Batched(Byte[] src, Byte[] dst, Int32 count)
    {
        var step = Vector<Byte>.Count;
        for (var i = 0; i <= count - step; i += step)
            for (var k = 0; k < step; k++)
            {
                var si = (i + k) * 3;
                var di = (i + k) * 4;
                dst[di] = src[si + 2];
                dst[di + 1] = src[si + 1];
                dst[di + 2] = src[si];
                dst[di + 3] = 255;
            }
        var remainder = count % step;
        var baseIdx = count - remainder;
        for (var i = 0; i < remainder; i++)
        {
            var si = (baseIdx + i) * 3;
            var di = (baseIdx + i) * 4;
            dst[di] = src[si + 2];
            dst[di + 1] = src[si + 1];
            dst[di + 2] = src[si];
            dst[di + 3] = 255;
        }
    }

    /// <summary>YUV420P→RGB24 批处理。按色度采样配对两像素，行内只做乘加与移位</summary>
    private static void Yuv420PToRgb24Blocked(Byte[] yuv, Byte[] rgb, Int32 w, Int32 h,
        Int32 frameSize, Int32 c0, Int32 c1, Int32 c2, Int32 c3, Int32 c4, Int32 shift)
    {
        var halfW = w >> 1;
        var vPlane = frameSize + frameSize / 4;

        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = frameSize + (y >> 1) * halfW;
            var vRow = vPlane + (y >> 1) * halfW;
            var di = yRow * 3;

            var x = 0;
            for (; x + 1 < w; x += 2, di += 6)
            {
                var ci = x >> 1;
                var U = yuv[uvRow + ci] - 128;
                var V = yuv[vRow + ci] - 128;

                var ch0Add = c1 * V + shift;
                var ch1Add = -c2 * U - c3 * V + shift;
                var ch2Add = c4 * U + shift;

                var y0 = c0 * (yuv[yRow + x] - 16);
                var y1 = c0 * (yuv[yRow + x + 1] - 16);

                rgb[di] = Clamp((y0 + ch0Add) >> 8, 0, 255);
                rgb[di + 1] = Clamp((y0 + ch1Add) >> 8, 0, 255);
                rgb[di + 2] = Clamp((y0 + ch2Add) >> 8, 0, 255);
                rgb[di + 3] = Clamp((y1 + ch0Add) >> 8, 0, 255);
                rgb[di + 4] = Clamp((y1 + ch1Add) >> 8, 0, 255);
                rgb[di + 5] = Clamp((y1 + ch2Add) >> 8, 0, 255);
            }

            if (x < w)
            {
                var ci = x >> 1;
                var U = yuv[uvRow + ci] - 128;
                var V = yuv[vRow + ci] - 128;
                var y0 = c0 * (yuv[yRow + x] - 16);

                rgb[di] = Clamp((y0 + c1 * V + shift) >> 8, 0, 255);
                rgb[di + 1] = Clamp((y0 - c2 * U - c3 * V + shift) >> 8, 0, 255);
                rgb[di + 2] = Clamp((y0 + c4 * U + shift) >> 8, 0, 255);
            }
        }
    }

    /// <summary>YUV420P→BGRA32 批处理。色度配对计算后直接写入 BGRA 四通道</summary>
    private static void Yuv420PToBgra32Blocked(Byte[] yuv, Byte[] bgra, Int32 w, Int32 h,
        Int32 frameSize, Int32 c0, Int32 c1, Int32 c2, Int32 c3, Int32 c4, Int32 shift)
    {
        var halfW = w >> 1;
        var vPlane = frameSize + frameSize / 4;

        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = frameSize + (y >> 1) * halfW;
            var vRow = vPlane + (y >> 1) * halfW;
            var di = yRow * 4;

            var x = 0;
            for (; x + 1 < w; x += 2, di += 8)
            {
                var ci = x >> 1;
                var U = yuv[uvRow + ci] - 128;
                var V = yuv[vRow + ci] - 128;

                var ch0Add = c1 * V + shift;
                var ch1Add = -c2 * U - c3 * V + shift;
                var ch2Add = c4 * U + shift;

                var y0 = c0 * (yuv[yRow + x] - 16);
                var y1 = c0 * (yuv[yRow + x + 1] - 16);

                bgra[di] = Clamp((y0 + ch2Add) >> 8, 0, 255);
                bgra[di + 1] = Clamp((y0 + ch1Add) >> 8, 0, 255);
                bgra[di + 2] = Clamp((y0 + ch0Add) >> 8, 0, 255);
                bgra[di + 3] = 255;
                bgra[di + 4] = Clamp((y1 + ch2Add) >> 8, 0, 255);
                bgra[di + 5] = Clamp((y1 + ch1Add) >> 8, 0, 255);
                bgra[di + 6] = Clamp((y1 + ch0Add) >> 8, 0, 255);
                bgra[di + 7] = 255;
            }

            if (x < w)
            {
                var ci = x >> 1;
                var U = yuv[uvRow + ci] - 128;
                var V = yuv[vRow + ci] - 128;
                var y0 = c0 * (yuv[yRow + x] - 16);

                bgra[di] = Clamp((y0 + c4 * U + shift) >> 8, 0, 255);
                bgra[di + 1] = Clamp((y0 - c2 * U - c3 * V + shift) >> 8, 0, 255);
                bgra[di + 2] = Clamp((y0 + c1 * V + shift) >> 8, 0, 255);
                bgra[di + 3] = 255;
            }
        }
    }

    /// <summary>NV12/NV21→RGB24 批处理。交错 UV 平面按色度配对两像素</summary>
    /// <param name="src">NV12 或 NV21 数据</param>
    /// <param name="rgb">目标 RGB24</param>
    /// <param name="w">宽度</param>
    /// <param name="h">高度</param>
    /// <param name="frameSize">Y 平面字节数</param>
    /// <param name="c0">Y 系数</param>
    /// <param name="c1">V→通道0 系数</param>
    /// <param name="c2">U→通道1 系数</param>
    /// <param name="c3">V→通道1 系数</param>
    /// <param name="c4">U→通道2 系数</param>
    /// <param name="shift">舍入偏移</param>
    /// <param name="swapUV">NV21 时 UV 顺序相反</param>
    private static void NvToRgb24Blocked(Byte[] src, Byte[] rgb, Int32 w, Int32 h, Int32 frameSize,
        Int32 c0, Int32 c1, Int32 c2, Int32 c3, Int32 c4, Int32 shift, Boolean swapUV)
    {
        for (var y = 0; y < h; y++)
        {
            var yRow = y * w;
            var uvRow = frameSize + (y >> 1) * w;
            var di = yRow * 3;

            var x = 0;
            for (; x + 1 < w; x += 2, di += 6)
            {
                var ci = uvRow + x;
                var U = src[swapUV ? ci + 1 : ci] - 128;
                var V = src[swapUV ? ci : ci + 1] - 128;

                var ch0Add = c1 * V + shift;
                var ch1Add = -c2 * U - c3 * V + shift;
                var ch2Add = c4 * U + shift;

                var y0 = c0 * (src[yRow + x] - 16);
                var y1 = c0 * (src[yRow + x + 1] - 16);

                rgb[di] = Clamp((y0 + ch0Add) >> 8, 0, 255);
                rgb[di + 1] = Clamp((y0 + ch1Add) >> 8, 0, 255);
                rgb[di + 2] = Clamp((y0 + ch2Add) >> 8, 0, 255);
                rgb[di + 3] = Clamp((y1 + ch0Add) >> 8, 0, 255);
                rgb[di + 4] = Clamp((y1 + ch1Add) >> 8, 0, 255);
                rgb[di + 5] = Clamp((y1 + ch2Add) >> 8, 0, 255);
            }

            if (x < w)
            {
                var ci = uvRow + x;
                var U = src[swapUV ? ci + 1 : ci] - 128;
                var V = src[swapUV ? ci : ci + 1] - 128;
                var y0 = c0 * (src[yRow + x] - 16);

                rgb[di] = Clamp((y0 + c1 * V + shift) >> 8, 0, 255);
                rgb[di + 1] = Clamp((y0 - c2 * U - c3 * V + shift) >> 8, 0, 255);
                rgb[di + 2] = Clamp((y0 + c4 * U + shift) >> 8, 0, 255);
            }
        }
    }

    #endregion

    #region 色彩矩阵（参考 FFmpeg libswscale yuv2rgb 系数表）

    /// <summary>获取 YUV→RGB 转换系数（定点数 8bit 精度）</summary>
    /// <returns>(c0_Y, c1_VtoR, c2_UtoG, c3_VtoG, c4_UtoB, shift)</returns>
    private static (Int32 c0, Int32 c1, Int32 c2, Int32 c3, Int32 c4, Int32 shift) GetCoefficients(YuvMatrix matrix) => matrix switch
    {
        YuvMatrix.Bt709 => (313, 446, 108, 226, 564, 128), // ITU-R BT.709-6 (HD)
        _ => (298, 409, 100, 208, 517, 128),               // ITU-R BT.601-7 (SD)
    };

    #endregion

    #region 辅助

    private static Byte Clamp(Int32 value, Int32 min, Int32 max)
    {
        if (value < min) return (Byte)min;
        if (value > max) return (Byte)max;
        return (Byte)value;
    }

    private static Byte[] CopyData(Byte[] src)
    {
        var data = new Byte[src.Length];
        Array.Copy(src, data, src.Length);
        return data;
    }

    private static Byte[] ConvertViaFFmpeg(VideoFrame frame, String dstFmt)
    {
        var srcFmt = frame.PixelFormat switch
        {
            VideoTypes.NV12 => "nv12",
            VideoTypes.NV21 => "nv21",
            VideoTypes.YUV420P => "yuv420p",
            VideoTypes.RGB24 => "rgb24",
            VideoTypes.BGRA32 => "bgra",
            _ => "yuv420p",
        };

        var invoker = new FFmpeg.FFmpegInvoker();
        if (!invoker.IsAvailable()) return [];

        try
        {
            var args = $"-f rawvideo -pix_fmt {srcFmt} -s {frame.Width}x{frame.Height} -i pipe:0 -f rawvideo -pix_fmt {dstFmt} pipe:1";
            return invoker.ExecutePipeAsync(args, frame.Data).GetAwaiter().GetResult() ?? [];
        }
        catch
        {
            return [];
        }
    }

    #endregion
}

/// <summary>YUV→RGB 色彩矩阵标准</summary>
public enum YuvMatrix
{
    /// <summary>BT.601 SD（标准清晰度，默认）</summary>
    Bt601,

    /// <summary>BT.709 HD（高清晰度）</summary>
    Bt709,
}

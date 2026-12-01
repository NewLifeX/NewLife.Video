using NewLife.Imaging;
using NewLife.Video;
using NewLife.Video.Imaging;
using Xunit;

namespace XUnitTest.Imaging;

public class VideoFrameExtensionsTests
{
    [Fact(DisplayName = "RGB24 视频帧往返转换保持像素不变")]
    public void Rgb24_RoundTrip_PreservesPixels()
    {
        var frame = new VideoFrame
        {
            Width = 2,
            Height = 2,
            PixelFormat = VideoTypes.RGB24,
            Data = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12],
            YStride = 6,
        };

        var image = frame.ToImage();

        Assert.Equal(PixelFormat.Rgb24, image.Format);
        Assert.Equal(frame.Data, image.Data.ToArray());

        var back = image.ToVideoFrame();
        Assert.Equal(VideoTypes.RGB24, back.PixelFormat);
        Assert.Equal(frame.Width, back.Width);
        Assert.Equal(frame.Height, back.Height);
        Assert.Equal(frame.Data, back.Data);
    }

    [Fact(DisplayName = "BGRA32 视频帧往返转换保留 Alpha 通道")]
    public void Bgra32_RoundTrip_PreservesAlpha()
    {
        var frame = new VideoFrame
        {
            Width = 1,
            Height = 2,
            PixelFormat = VideoTypes.BGRA32,
            Data = [10, 20, 30, 40, 50, 60, 70, 80],
            YStride = 4,
        };

        var image = frame.ToImage();

        Assert.Equal(PixelFormat.Bgra32, image.Format);
        Assert.Equal([10, 20, 30, 40, 50, 60, 70, 80], image.Data.ToArray());

        var back = image.ToVideoFrame();
        Assert.Equal(VideoTypes.BGRA32, back.PixelFormat);
        Assert.Equal(frame.Data, back.Data);
    }

    [Fact(DisplayName = "BGR24 视频帧往返转换保持像素不变")]
    public void Bgr24_RoundTrip_PreservesPixels()
    {
        var frame = new VideoFrame
        {
            Width = 1,
            Height = 1,
            PixelFormat = VideoTypes.BGR24,
            Data = [3, 2, 1],
            YStride = 3,
        };

        var image = frame.ToImage();

        Assert.Equal(PixelFormat.Bgr24, image.Format);
        Assert.Equal(frame.Data, image.Data.ToArray());
        Assert.Equal(frame.Data, image.ToVideoFrame().Data);
    }

    [Fact(DisplayName = "RGBA32 视频帧往返转换保留 Alpha 通道")]
    public void Rgba32_RoundTrip_PreservesAlpha()
    {
        var frame = new VideoFrame
        {
            Width = 1,
            Height = 1,
            PixelFormat = VideoTypes.RGBA32,
            Data = [1, 2, 3, 4],
            YStride = 4,
        };

        var image = frame.ToImage();

        Assert.Equal(PixelFormat.Rgba32, image.Format);
        Assert.Equal(frame.Data, image.Data.ToArray());
        Assert.Equal(frame.Data, image.ToVideoFrame().Data);
    }

    [Fact(DisplayName = "GRAY8 视频帧往返转换保持灰度值")]
    public void Gray8_RoundTrip_PreservesPixels()
    {
        var frame = new VideoFrame
        {
            Width = 2,
            Height = 1,
            PixelFormat = VideoTypes.GRAY8,
            Data = [17, 231],
            YStride = 2,
        };

        var image = frame.ToImage();

        Assert.Equal(PixelFormat.Gray8, image.Format);
        Assert.Equal(frame.Data, image.Data.ToArray());
        Assert.Equal(frame.Data, image.ToVideoFrame().Data);
    }

    [Fact(DisplayName = "RGB24 行跨度大于有效数据时跳过行尾填充")]
    public void Rgb24_StridedFrame_IgnoresPadding()
    {
        var frame = new VideoFrame
        {
            Width = 2,
            Height = 2,
            PixelFormat = VideoTypes.RGB24,
            Data =
            [
                1, 2, 3, 4, 5, 6, 99, 99,
                7, 8, 9, 10, 11, 12, 88, 88,
            ],
            YStride = 8,
        };

        var image = frame.ToImage();

        Assert.Equal(1, image.GetRowSpan(0)[0]);
        Assert.Equal(6, image.GetRowSpan(0)[5]);
        Assert.Equal(7, image.GetRowSpan(1)[0]);
        Assert.Equal(12, image.GetRowSpan(1)[5]);
        Assert.Equal(12, image.Data.Length);
    }

    [Fact(DisplayName = "YUV420P 纯红帧转换为 RGB24")]
    public void Yuv420P_RedFrame_ConvertsToRgb()
    {
        var frame = VideoFrame.Create(2, 2, VideoTypes.YUV420P);
        frame.Data.AsSpan(0, 4).Fill(81);
        frame.Data[frame.UOffset] = 90;
        frame.Data[frame.VOffset] = 240;

        var image = frame.ToImage();

        Assert.Equal(PixelFormat.Rgb24, image.Format);
        var pixel = image.GetPixelSpan();
        Assert.InRange(pixel[0], 250, 255);
        Assert.InRange(pixel[1], 0, 5);
        Assert.InRange(pixel[2], 0, 5);
    }

    [Fact(DisplayName = "YUV444P 黑色帧转换为 RGB24")]
    public void Yuv444P_BlackFrame_ConvertsToBlack()
    {
        var frame = VideoFrame.Create(2, 2, VideoTypes.YUV444P);
        frame.Data.AsSpan(0, 4).Fill(16);
        frame.Data.AsSpan(4, 8).Fill(128);

        var image = frame.ToImage();

        Assert.All(image.GetPixelSpan().ToArray(), v => Assert.InRange(v, 0, 2));
    }

    [Fact(DisplayName = "YUV420P 纯黑帧转换为 RGB24 全零")]
    public void Yuv420P_BlackFrame_ConvertsToBlack()
    {
        var frame = VideoFrame.Create(4, 4, VideoTypes.YUV420P);
        frame.Data.AsSpan(0, 16).Fill(16);
        frame.Data.AsSpan(16).Fill(128);

        var image = frame.ToImage();

        Assert.All(image.GetPixelSpan().ToArray(), v => Assert.InRange(v, 0, 2));
    }

    [Fact(DisplayName = "NV21 纯黑帧转换为 RGB24 全零")]
    public void Nv21_BlackFrame_ConvertsToBlack()
    {
        var frame = VideoFrame.Create(2, 2, VideoTypes.NV21);
        frame.Data.AsSpan(0, 4).Fill(16);
        frame.Data.AsSpan(4).Fill(128);

        var image = frame.ToImage();

        Assert.All(image.GetPixelSpan().ToArray(), v => Assert.InRange(v, 0, 2));
    }

    [Fact(DisplayName = "YUV422P 纯黑帧转换为 RGB24 全零")]
    public void Yuv422P_BlackFrame_ConvertsToBlack()
    {
        var frame = VideoFrame.Create(2, 2, VideoTypes.YUV422P);
        frame.Data.AsSpan(0, 4).Fill(16);
        frame.Data.AsSpan(4).Fill(128);

        var image = frame.ToImage();

        Assert.All(image.GetPixelSpan().ToArray(), v => Assert.InRange(v, 0, 2));
    }

    [Fact(DisplayName = "RGBA64 图像帧转换为 RGBA32 视频帧")]
    public void Rgba64_ToVideoFrame_ConvertsToRgba32()
    {
        var image = new ImageFrame(1, 1, PixelFormat.Rgba64);
        var data = image.GetPixelSpan();
        data[0] = 0x12;
        data[1] = 0x34;
        data[2] = 0x56;
        data[3] = 0x78;
        data[4] = 0x9A;
        data[5] = 0xBC;
        data[6] = 0xDE;
        data[7] = 0xF0;

        var frame = image.ToVideoFrame();

        Assert.Equal(VideoTypes.RGBA32, frame.PixelFormat);
        Assert.Equal([0x34, 0x78, 0xBC, 0xF0], frame.Data);
    }

    [Fact(DisplayName = "不支持的视频像素格式转换抛出异常")]
    public void UnsupportedVideoFormat_Throws()
    {
        var frame = new VideoFrame
        {
            Width = 1,
            Height = 1,
            PixelFormat = VideoTypes.H264,
            Data = [1, 2, 3],
        };

        Assert.Throws<NotSupportedException>(() => frame.ToImage());
    }
}

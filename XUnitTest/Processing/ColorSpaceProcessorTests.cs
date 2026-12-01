using NewLife.Video;
using NewLife.Video.Processing;
using Xunit;

namespace XUnitTest.Processing;

public class ColorSpaceProcessorTests
{
    private static VideoFrame CreateYuvGrayFrame(Int32 width, Int32 height)
    {
        var frame = VideoFrame.Create(width, height, VideoTypes.YUV420P);
        // Y=128 U=V=128 时为中性灰
        var ySize = width * height;
        for (var i = 0; i < ySize; i++) frame.Data[i] = 128;
        for (var i = ySize; i < frame.Data.Length; i++) frame.Data[i] = 128;
        return frame;
    }

    [Fact(DisplayName = "色彩空间处理器把YUV420P转为RGB24")]
    public void ProcessFrame_YuvToRgb_ReturnsRgb24()
    {
        var processor = new ColorSpaceProcessor();
        var frame = CreateYuvGrayFrame(16, 16);

        var result = processor.ProcessFrame(frame);

        Assert.Equal(VideoTypes.RGB24, result.PixelFormat);
        Assert.Equal(16, result.Width);
        Assert.Equal(16, result.Height);
        Assert.Equal(16 * 16 * 3, result.Data.Length);
        // 中性灰三通道接近 128
        Assert.InRange(result.Data[0], 120, 136);
        Assert.InRange(result.Data[1], 120, 136);
        Assert.InRange(result.Data[2], 120, 136);
    }

    [Fact(DisplayName = "色彩空间处理器目标为BGRA32时输出四通道")]
    public void ProcessFrame_ToBgra32()
    {
        var processor = new ColorSpaceProcessor(VideoTypes.BGRA32);
        var frame = CreateYuvGrayFrame(8, 8);

        var result = processor.ProcessFrame(frame);

        Assert.Equal(VideoTypes.BGRA32, result.PixelFormat);
        Assert.Equal(8 * 8 * 4, result.Data.Length);
        Assert.Equal(255, result.Data[3]);
    }

    [Fact(DisplayName = "色彩空间处理器输入已是目标格式时原样返回")]
    public void ProcessFrame_AlreadyTarget_ReturnsSame()
    {
        var processor = new ColorSpaceProcessor();
        var frame = VideoFrame.Create(4, 4, VideoTypes.RGB24);

        var result = processor.ProcessFrame(frame);

        Assert.Same(frame, result);
    }

    [Fact(DisplayName = "色彩空间处理器保留时间戳与帧序号")]
    public void ProcessFrame_KeepsMetadata()
    {
        var processor = new ColorSpaceProcessor();
        var frame = CreateYuvGrayFrame(8, 8);
        frame.Timestamp = 1234;
        frame.FrameIndex = 7;
        frame.IsKeyFrame = true;

        var result = processor.ProcessFrame(frame);

        Assert.Equal(1234, result.Timestamp);
        Assert.Equal(7, result.FrameIndex);
        Assert.True(result.IsKeyFrame);
    }

    [Fact(DisplayName = "色彩空间处理器拒绝非法目标格式")]
    public void Constructor_InvalidTarget_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ColorSpaceProcessor(VideoTypes.YUV420P));
    }

    [Fact(DisplayName = "色彩空间处理器空帧抛异常")]
    public void ProcessFrame_Null_Throws()
    {
        var processor = new ColorSpaceProcessor();

        Assert.Throws<ArgumentNullException>(() => processor.ProcessFrame(null));
    }
}

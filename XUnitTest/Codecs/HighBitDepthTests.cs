using NewLife.Video;
using NewLife.Video.Processing;
using Xunit;

namespace XUnitTest.Codecs;

public class HighBitDepthTests
{
    [Fact(DisplayName = "10bit 与 12bit 像素格式被识别为高位深")]
    public void VideoTypesHelper_DetectsHighBitDepth()
    {
        Assert.True(VideoTypesHelper.IsHighBitDepth(VideoTypes.P010));
        Assert.True(VideoTypesHelper.IsHighBitDepth(VideoTypes.YUV420P10LE));
        Assert.True(VideoTypesHelper.IsHighBitDepth(VideoTypes.YUV422P10LE));
        Assert.True(VideoTypesHelper.IsHighBitDepth(VideoTypes.YUV444P10LE));
        Assert.True(VideoTypesHelper.IsHighBitDepth(VideoTypes.YUV420P12LE));
        Assert.False(VideoTypesHelper.IsHighBitDepth(VideoTypes.YUV420P));
        Assert.False(VideoTypesHelper.IsHighBitDepth(VideoTypes.RGB24));
    }

    [Fact(DisplayName = "高位深像素格式每样本 2 字节")]
    public void VideoTypesHelper_BytesPerSample()
    {
        Assert.Equal(2, VideoTypesHelper.GetBytesPerSample(VideoTypes.P010));
        Assert.Equal(2, VideoTypesHelper.GetBytesPerSample(VideoTypes.YUV420P12LE));
        Assert.Equal(1, VideoTypesHelper.GetBytesPerSample(VideoTypes.NV12));
    }

    [Fact(DisplayName = "像素格式映射到 FFmpeg 名称")]
    public void VideoTypesHelper_MapsFFmpegNames()
    {
        Assert.Equal("p010le", VideoTypesHelper.ToFFmpegName(VideoTypes.P010));
        Assert.Equal("yuv420p10le", VideoTypesHelper.ToFFmpegName(VideoTypes.YUV420P10LE));
        Assert.Equal("yuv420p12le", VideoTypesHelper.ToFFmpegName(VideoTypes.YUV420P12LE));
        Assert.Equal("nv12", VideoTypesHelper.ToFFmpegName(VideoTypes.NV12));
        Assert.Equal("hevc", VideoTypesHelper.GetFFmpegDemuxer(VideoTypes.H265));
        Assert.Equal("libx265", VideoTypesHelper.GetFFmpegEncoder(VideoTypes.H265));
    }

    [Fact(DisplayName = "压缩与像素格式判定")]
    public void VideoTypesHelper_DistinguishesCompressed()
    {
        Assert.True(VideoTypesHelper.IsCompressed(VideoTypes.H264));
        Assert.True(VideoTypesHelper.IsCompressed(VideoTypes.ProRes));
        Assert.True(VideoTypesHelper.IsCompressed(VideoTypes.AVS3));
        Assert.False(VideoTypesHelper.IsCompressed(VideoTypes.YUV420P));
        Assert.False(VideoTypesHelper.IsCompressed(VideoTypes.P010));
    }

    [Theory(DisplayName = "高位深帧数据量按 16bit 样本计算")]
    [InlineData(VideoTypes.P010, 64, 48, 64 * 48 * 3)]
    [InlineData(VideoTypes.YUV420P10LE, 64, 48, 64 * 48 * 3)]
    [InlineData(VideoTypes.YUV420P12LE, 32, 32, 32 * 32 * 3)]
    [InlineData(VideoTypes.YUV422P10LE, 64, 48, 64 * 48 * 4)]
    [InlineData(VideoTypes.YUV444P10LE, 16, 16, 16 * 16 * 6)]
    public void VideoFrame_CalculateDataSize_HighBitDepth(VideoTypes fmt, Int32 width, Int32 height, Int32 expected)
    {
        Assert.Equal(expected, VideoFrame.CalculateDataSize(width, height, fmt));
    }

    [Fact(DisplayName = "P010 帧平面偏移按 16bit 布局")]
    public void VideoFrame_Create_P010_Offsets()
    {
        var frame = VideoFrame.Create(64, 48, VideoTypes.P010);

        Assert.Equal(0, frame.YOffset);
        Assert.Equal(64 * 48 * 2, frame.UOffset);
        Assert.Equal(frame.UOffset, frame.VOffset);
        Assert.Equal(64 * 2, frame.YStride);
        Assert.Equal(64 * 48 * 3, frame.Data.Length);
    }

    [Fact(DisplayName = "YUV420P10LE 帧平面偏移按 16bit 布局")]
    public void VideoFrame_Create_YUV420P10LE_Offsets()
    {
        var frame = VideoFrame.Create(64, 48, VideoTypes.YUV420P10LE);

        Assert.Equal(0, frame.YOffset);
        Assert.Equal(64 * 48 * 2, frame.UOffset);
        Assert.Equal(64 * 48 * 2 + (32 * 24 * 2), frame.VOffset);
        Assert.Equal(64 * 2, frame.YStride);
        Assert.Equal(64, frame.UVStride);
    }

    [Fact(DisplayName = "YUV420P10LE 黑色帧转 RGB24 为黑色")]
    public void PixelFormatConverter_YUV420P10LE_BlackFrame_ToBlackRGB()
    {
        var frame = VideoFrame.Create(8, 8, VideoTypes.YUV420P10LE);
        // BT.601 limited range 黑色：Y=64(10bit), U=V=512
        for (var i = 0; i < 8 * 8; i++)
        {
            frame.Data[i * 2] = 64;
            frame.Data[i * 2 + 1] = 0;
        }
        for (var i = 8 * 8 * 2; i < frame.Data.Length; i += 2)
        {
            frame.Data[i] = 0;
            frame.Data[i + 1] = 2; // 512 = 0x0200
        }

        var rgb = PixelFormatConverter.HighBitDepthToRGB24(frame);

        Assert.Equal(8 * 8 * 3, rgb.Length);
        for (var i = 0; i < rgb.Length; i++)
        {
            Assert.True(rgb[i] <= 2, $"像素 byte {i} 应为黑色周边值，实际 {rgb[i]}");
        }
    }

    [Fact(DisplayName = "P010 黑色帧转 RGB24 为黑色")]
    public void PixelFormatConverter_P010_BlackFrame_ToBlackRGB()
    {
        var frame = VideoFrame.Create(8, 8, VideoTypes.P010);
        for (var i = 0; i < 8 * 8; i++)
        {
            frame.Data[i * 2] = 64;
            frame.Data[i * 2 + 1] = 0;
        }
        for (var i = 8 * 8 * 2; i < frame.Data.Length; i += 2)
        {
            frame.Data[i] = 0;
            frame.Data[i + 1] = 2; // 512
        }

        var rgb = PixelFormatConverter.ToRgb24(frame);

        Assert.Equal(8 * 8 * 3, rgb.Length);
        for (var i = 0; i < rgb.Length; i++)
        {
            Assert.True(rgb[i] <= 2, $"像素 byte {i} 应为黑色周边值，实际 {rgb[i]}");
        }
    }

    [Fact(DisplayName = "非高位深帧调用高位深转换抛异常")]
    public void PixelFormatConverter_HighBitDepth_NonHighBitDepth_Throws()
    {
        var frame = VideoFrame.Create(4, 4, VideoTypes.YUV420P);

        Assert.Throws<NotSupportedException>(() => PixelFormatConverter.HighBitDepthToRGB24(frame));
    }
}

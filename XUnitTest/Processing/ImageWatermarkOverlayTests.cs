using NewLife.Video;
using NewLife.Video.Processing;
using Xunit;

namespace XUnitTest.Processing;

public class ImageWatermarkOverlayTests
{
    [Fact(DisplayName = "图像水印从文件加载并叠加改变像素")]
    public void ProcessFrame_FromFile_ChangesPixels()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nlvideo-wm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // 生成纯红色不透明水印
            var watermark = NewLife.Imaging.ImageFrame.Create(4, 4, NewLife.Imaging.PixelFormat.Bgra32);
            for (var y = 0; y < watermark.Height; y++)
            {
                var row = watermark.GetRowSpan(y);
                for (var x = 0; x < row.Length; x += 4)
                {
                    row[x] = 0;       // B
                    row[x + 1] = 0;   // G
                    row[x + 2] = 255; // R
                    row[x + 3] = 255; // A
                }
            }
            var path = Path.Combine(dir, "wm.png");
            NewLife.Imaging.ImageFile.Save(watermark, path);

            var overlay = new ImageWatermarkOverlay(path, 0, 0);
            var frame = VideoFrame.Create(16, 16, VideoTypes.RGB24);
            var result = overlay.ProcessFrame(frame);

            Assert.Equal(VideoTypes.BGRA32, result.PixelFormat);
            Assert.Equal(16, result.Width);

            // 左上角 4x4 区域应变为红色（BGRA 顺序：0,0,255,255）
            var idx = 0;
            Assert.Equal(0, result.Data[idx]);
            Assert.Equal(0, result.Data[idx + 1]);
            Assert.Equal(255, result.Data[idx + 2]);

            // 区域外保持黑色
            var outside = (0 * 16 + 10) * 4;
            Assert.Equal(0, result.Data[outside]);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact(DisplayName = "图像水印支持缩放")]
    public void Constructor_WithScale_ResizesWatermark()
    {
        var watermark = NewLife.Imaging.ImageFrame.Create(10, 10, NewLife.Imaging.PixelFormat.Bgra32);
        var overlay = new ImageWatermarkOverlay(watermark, 0, 0, 1.0, 2.0);

        Assert.Equal(20, overlay.Watermark.Width);
        Assert.Equal(20, overlay.Watermark.Height);
    }

    [Fact(DisplayName = "图像水印透明度降低 Alpha 通道")]
    public void Constructor_WithOpacity_ReducesAlpha()
    {
        var watermark = NewLife.Imaging.ImageFrame.Create(2, 2, NewLife.Imaging.PixelFormat.Bgra32);
        for (var y = 0; y < watermark.Height; y++)
        {
            var row = watermark.GetRowSpan(y);
            for (var x = 3; x < row.Length; x += 4) row[x] = 255;
        }

        var overlay = new ImageWatermarkOverlay(watermark, 0, 0, 0.5);

        Assert.Equal(128, overlay.Watermark.GetRowSpan(0)[3]);

        // 原水印对象不被修改
        Assert.Equal(255, watermark.GetRowSpan(0)[3]);
    }

    [Fact(DisplayName = "图像水印透明度越界被钳位")]
    public void Constructor_OpacityClamped()
    {
        var watermark = NewLife.Imaging.ImageFrame.Create(2, 2, NewLife.Imaging.PixelFormat.Bgra32);

        Assert.Equal(1.0, new ImageWatermarkOverlay(watermark, 0, 0, 5.0).Opacity);
        Assert.Equal(0.0, new ImageWatermarkOverlay(watermark, 0, 0, -1.0).Opacity);
    }

    [Fact(DisplayName = "图像水印文件不存在抛 FileNotFoundException")]
    public void Constructor_MissingFile_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");

        Assert.Throws<FileNotFoundException>(() => new ImageWatermarkOverlay(path));
    }

    [Fact(DisplayName = "图像水印空路径抛 ArgumentNullException")]
    public void Constructor_Null_Path_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ImageWatermarkOverlay((String)null));
        Assert.Throws<ArgumentNullException>(() => new ImageWatermarkOverlay((NewLife.Imaging.ImageFrame)null));
    }

    [Fact(DisplayName = "图像水印处理空帧抛 ArgumentNullException")]
    public void ProcessFrame_Null_Throws()
    {
        var watermark = NewLife.Imaging.ImageFrame.Create(2, 2, NewLife.Imaging.PixelFormat.Bgra32);
        var overlay = new ImageWatermarkOverlay(watermark);

        Assert.Throws<ArgumentNullException>(() => overlay.ProcessFrame(null));
    }

    [Fact(DisplayName = "图像水印不支持的输入格式抛 NotSupportedException")]
    public void ProcessFrame_UnsupportedFormat_Throws()
    {
        var watermark = NewLife.Imaging.ImageFrame.Create(2, 2, NewLife.Imaging.PixelFormat.Bgra32);
        var overlay = new ImageWatermarkOverlay(watermark);
        var frame = VideoFrame.Create(8, 8, VideoTypes.YUV444P);

        Assert.Throws<NotSupportedException>(() => overlay.ProcessFrame(frame));
    }

    [Fact(DisplayName = "图像水印叠加 YUV420P 帧并保留时间戳")]
    public void ProcessFrame_Yuv420P_PreservesTimestamp()
    {
        var watermark = NewLife.Imaging.ImageFrame.Create(2, 2, NewLife.Imaging.PixelFormat.Bgra32);
        var overlay = new ImageWatermarkOverlay(watermark, 0, 0);
        var frame = VideoFrame.Create(8, 8, VideoTypes.YUV420P);
        frame.Timestamp = 1234;
        frame.FrameIndex = 7;

        var result = overlay.ProcessFrame(frame);

        Assert.Equal(1234, result.Timestamp);
        Assert.Equal(7, result.FrameIndex);
        Assert.Equal(VideoTypes.BGRA32, result.PixelFormat);
    }
}

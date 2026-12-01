using NewLife.Video;
using NewLife.Video.Processing;
using Xunit;

namespace XUnitTest.Processing;

public class FrameSequenceEncoderTests
{
    [Fact(DisplayName = "FrameSequenceEncoder 构造默认参数")]
    public void Constructor_DefaultParameters()
    {
        var encoder = new FrameSequenceEncoder(640, 480);
        Assert.NotNull(encoder);
    }

    [Fact(DisplayName = "FrameSequenceEncoder 构造指定编码类型")]
    public void Constructor_WithCodecType()
    {
        var encoder = new FrameSequenceEncoder(1920, 1080, 30.0, VideoTypes.H265);
        Assert.NotNull(encoder);
    }

    [Fact(DisplayName = "FrameSequenceEncoder Encode 空帧序列返回空包")]
    public void Encode_EmptyFrames_ReturnsEmptyPacket()
    {
        var encoder = new FrameSequenceEncoder(640, 480, 25.0, VideoTypes.MJPEG);

        var result = encoder.Encode([]);

        Assert.NotNull(result);
    }

    [Fact(DisplayName = "FrameSequenceEncoder Encode null 帧序列抛 ArgumentNullException")]
    public void Encode_NullFrames_ThrowsArgumentNull()
    {
        var encoder = new FrameSequenceEncoder(640, 480);

        Assert.Throws<ArgumentNullException>(() => encoder.Encode(null));
    }

    [Fact(DisplayName = "FrameSequenceEncoder Encode 不支持编码类型抛 NotSupportedException")]
    public void Encode_UnsupportedCodec_ThrowsNotSupported()
    {
        var encoder = new FrameSequenceEncoder(640, 480, 25.0, VideoTypes.VP8);
        var frame = VideoFrame.Create(640, 480, VideoTypes.YUV420P);

        Assert.Throws<NotSupportedException>(() => encoder.Encode([frame]));
    }

    [Fact(DisplayName = "FrameSequenceEncoder Encode MJPEG 编码单帧")]
    public void Encode_MJPEG_SingleFrame()
    {
        var encoder = new FrameSequenceEncoder(64, 48, 10.0, VideoTypes.MJPEG);
        var frame = VideoFrame.Create(64, 48, VideoTypes.YUV420P);

        var result = encoder.Encode([frame]);

        Assert.NotNull(result);
        Assert.Equal(VideoTypes.MJPEG, result.CodecType);
    }

    [Fact(DisplayName = "FrameSequenceEncoder EncodeFromFiles 空路径返回空包")]
    public void EncodeFromFiles_EmptyPaths_ReturnsEmptyPacket()
    {
        var encoder = new FrameSequenceEncoder(64, 48, 10.0, VideoTypes.MJPEG);

        var result = encoder.EncodeFromFiles([]);

        Assert.NotNull(result);
    }

    [Fact(DisplayName = "FrameSequenceEncoder EncodeFromFiles 不存在的文件跳过")]
    public void EncodeFromFiles_NonExistent_Skipped()
    {
        var encoder = new FrameSequenceEncoder(64, 48, 10.0, VideoTypes.MJPEG);

        var result = encoder.EncodeFromFiles(["Z:\\nonexistent.jpg"]);

        Assert.NotNull(result);
    }

    [Fact(DisplayName = "FrameSequenceEncoder EncodeFromFiles 解码 PNG 图像序列并编码")]
    public void EncodeFromFiles_PngFiles_EncodesVideo()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nlvideo-imgseq-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var paths = new List<String>();
            for (var i = 0; i < 2; i++)
            {
                var image = NewLife.Imaging.ImageFrame.Create(32, 24, NewLife.Imaging.PixelFormat.Rgb24);
                var row = image.GetRowSpan(0);
                for (var x = 0; x < row.Length; x += 3)
                {
                    row[x] = (Byte)(i == 0 ? 0 : 250);   // B
                    row[x + 1] = 0;                       // G
                    row[x + 2] = (Byte)(i == 0 ? 250 : 0); // R
                }
                for (var y = 1; y < image.Height; y++)
                    image.GetRowSpan(y).CopyTo(image.GetRowSpan(0));

                var path = Path.Combine(dir, $"frame{i}.png");
                NewLife.Imaging.ImageFile.Save(image, path);
                paths.Add(path);
            }

            var encoder = new FrameSequenceEncoder(32, 24, 10.0, VideoTypes.MJPEG);
            var packet = encoder.EncodeFromFiles(paths);

            Assert.NotNull(packet);
            Assert.True(packet.Data != null && packet.Data.Length > 0, "图像序列应编码出有效码流");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact(DisplayName = "FrameSequenceEncoder EncodeFromFiles 非图像文件抛 InvalidOperationException")]
    public void EncodeFromFiles_NotAnImage_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), "nlvideo-notimage-" + Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllText(path, "this is not an image");
        try
        {
            var encoder = new FrameSequenceEncoder(32, 24, 10.0, VideoTypes.MJPEG);

            Assert.Throws<InvalidOperationException>(() => encoder.EncodeFromFiles([path]));
        }
        finally
        {
            File.Delete(path);
        }
    }
}

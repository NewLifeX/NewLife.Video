using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Containers;
using NewLife.Video.FMp4;
using Xunit;

namespace XUnitTest.Containers;

public class Fmp4SegmentReaderTests
{
    [Fact(DisplayName = "fMP4 分片写入后可读回全部样本")]
    public void Fmp4_RoundTrip()
    {
        var path = TestFile.GetTempPath(".mp4");
        try
        {
            using (var w = new Fmp4SegmentWriter(path, 2))
            {
                w.WriteMetadata(320, 240, VideoTypes.H264, 25);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeKey()), CodecType = VideoTypes.H264, IsKeyFrame = true });
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeDelta()), CodecType = VideoTypes.H264 });
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeDelta()), CodecType = VideoTypes.H264 });
            }

            using var r = new Fmp4SegmentReader(path);
            Assert.Equal(VideoTypes.H264, r.VideoCodecType);
            Assert.Equal(320, r.VideoWidth);
            Assert.Equal(240, r.VideoHeight);
            Assert.Equal(3, r.TotalFrames);

            var f0 = r.ReadFrame();
            Assert.NotNull(f0);
            Assert.True(f0.IsKeyFrame);
            Assert.Equal(0, f0.PTS);
            // Annex-B 转换后首字节为起始码
            Assert.Equal(0, f0.Data[0]);
            Assert.Equal(1, f0.Data[3]);

            var f1 = r.ReadFrame();
            Assert.NotNull(f1);
            Assert.False(f1.IsKeyFrame);
            Assert.True(f1.PTS > 0);

            var f2 = r.ReadFrame();
            Assert.NotNull(f2);
            Assert.Null(r.ReadFrame());
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "fMP4 读取器支持 SeekFrame 定位")]
    public void Fmp4_Seek_Works()
    {
        var path = TestFile.GetTempPath(".mp4");
        try
        {
            using (var w = new Fmp4SegmentWriter(path, 10))
            {
                w.WriteMetadata(320, 240, VideoTypes.H264, 25);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeKey()), CodecType = VideoTypes.H264, IsKeyFrame = true });
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeDelta()), CodecType = VideoTypes.H264 });
            }

            using var r = new Fmp4SegmentReader(path);

            Assert.True(r.SeekFrame(1));
            var frame = r.ReadFrame();
            Assert.NotNull(frame);
            Assert.False(frame.IsKeyFrame);

            Assert.False(r.SeekFrame(99));
            Assert.False(r.SeekFrame(-1));
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "fMP4 读取器文件不存在抛异常")]
    public void Fmp4_MissingFile_Throws()
    {
        var path = TestFile.GetTempPath(".mp4");
        Assert.Throws<FileNotFoundException>(() => new Fmp4SegmentReader(path));
        Assert.Throws<ArgumentNullException>(() => new Fmp4SegmentReader((String)null));
    }

    private static Byte[] MakeKey()
    {
        var sps = new Byte[] { 0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80 };
        var pps = new Byte[] { 0x68, 0xCE, 0x3C, 0x80 };
        var idr = new Byte[] { 0x65, 0x88, 0x80 };
        return Build([sps, pps, idr]);
    }

    private static Byte[] MakeDelta() => Build([[0x41, 0x9A, 0x80]]);

    private static Byte[] Build(Byte[][] nals)
    {
        var list = new List<Byte>();
        foreach (var nal in nals)
        {
            list.AddRange([0, 0, 0, 1]);
            list.AddRange(nal);
        }
        return [.. list];
    }
}

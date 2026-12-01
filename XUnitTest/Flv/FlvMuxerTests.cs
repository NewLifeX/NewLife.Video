using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Flv;
using Xunit;

namespace XUnitTest.Flv;

public class FlvMuxerTests
{
    private static Byte[] AnnexB(params Byte[][] nals)
    {
        using var ms = new MemoryStream();
        foreach (var nal in nals)
        {
            ms.Write([0x00, 0x00, 0x00, 0x01], 0, 4);
            ms.Write(nal, 0, nal.Length);
        }
        return ms.ToArray();
    }

    private static (Byte[] Sps, Byte[] Pps, Byte[] Idr) H264Nals() => (
        [0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80],
        [0x68, 0xCE, 0x3C, 0x80],
        [0x65, 0x88, 0x84, 0x00]);

    [Fact(DisplayName = "FlvMuxer 输出可被 FlvReader 读取")]
    public void WriteVideo_ProducesValidFlv()
    {
        var (sps, pps, idr) = H264Nals();
        var key = AnnexB(sps, pps, idr);
        var p = AnnexB([0x41, 0x9A, 0x00]);

        var path = Path.GetTempFileName();
        try
        {
            using (var muxer = new FlvMuxer(File.Create(path)))
            {
                muxer.WriteHeader(640, 480, VideoTypes.H264, 25);
                muxer.WriteVideo(new VPacket(new ArrayPacket(key), VideoTypes.H264) { PTS = 0, IsKeyFrame = true });
                muxer.WriteVideo(new VPacket(new ArrayPacket(p), VideoTypes.H264) { PTS = 40 });
            }

            using var reader = new FlvReader(path);
            Assert.Equal(VideoTypes.H264, reader.VideoCodecType);
            Assert.True(reader.VideoWidth > 0);
            Assert.True(reader.VideoHeight > 0);
            Assert.True(reader.TotalFrames >= 2);

            using var frame = reader.ReadFrame();
            Assert.NotNull(frame);
            Assert.True(frame.IsKeyFrame);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact(DisplayName = "FlvMuxer 视频载荷使用 AVCC 长度前缀")]
    public void WriteVideo_UsesAvccLengthPrefix()
    {
        var (sps, pps, idr) = H264Nals();
        var key = AnnexB(sps, pps, idr);

        using var ms = new MemoryStream();
        using (var muxer = new FlvMuxer(ms, leaveOpen: true))
        {
            muxer.WriteHeader(640, 480, VideoTypes.H264, 25);
            muxer.WriteVideo(new VPacket(new ArrayPacket(key), VideoTypes.H264) { PTS = 0, IsKeyFrame = true });
            muxer.Flush();
        }

        var tags = ParseTags(ms.ToArray());
        var naluTag = tags.First(t => t.Type == 9 && t.Data.Length > 5 && (t.Data[0] & 0x0F) == 7 && t.Data[1] == 1);
        var payload = naluTag.Data.AsSpan(5).ToArray();

        var firstLength = (payload[0] << 24) | (payload[1] << 16) | (payload[2] << 8) | payload[3];
        Assert.Equal(sps.Length, firstLength);
        Assert.Equal(4 + sps.Length + 4 + pps.Length + 4 + idr.Length, payload.Length);
    }

    [Fact(DisplayName = "FlvMuxer H.265 写入增强 FLV 序列头")]
    public void WriteVideo_H265_SequenceHeader()
    {
        var vps = new Byte[] { 0x40, 0x01, 0x0C, 0x01, 0xFF, 0xFF, 0x01, 0x60 };
        var sps = new Byte[] { 0x42, 0x01, 0x01, 0x01, 0x60, 0x00, 0x00, 0x03, 0x00, 0xB0 };
        var pps = new Byte[] { 0x44, 0x01, 0xC0, 0x72, 0xB0, 0x46, 0x40 };
        var idr = new Byte[] { 0x26, 0x01, 0xAF };
        var key = AnnexB(vps, sps, pps, idr);

        using var ms = new MemoryStream();
        using (var muxer = new FlvMuxer(ms, leaveOpen: true))
        {
            muxer.WriteHeader(1920, 1080, VideoTypes.H265, 30);
            muxer.WriteVideo(new VPacket(new ArrayPacket(key), VideoTypes.H265) { PTS = 0, IsKeyFrame = true });
            muxer.Flush();
        }

        var tags = ParseTags(ms.ToArray());
        var seq = tags.First(t => t.Type == 9 && t.Data.Length > 5 && (t.Data[0] & 0x0F) == 12 && t.Data[1] == 0);
        Assert.NotEmpty(seq.Data);
    }

    [Fact(DisplayName = "FlvMuxer 写入 AAC 音频序列头与帧")]
    public void WriteAudio_Aac()
    {
        using var ms = new MemoryStream();
        using (var muxer = new FlvMuxer(ms, leaveOpen: true))
        {
            muxer.WriteHeader(640, 480, VideoTypes.H264, 25, hasAudio: true);
            muxer.WriteAudioMetadata(44100, 2, 16);
            muxer.WriteAudio([0x12, 0x10], 0, isSequenceHeader: true);
            muxer.WriteAudio([0x01, 0x02, 0x03], 10);
            muxer.Flush();
        }

        var tags = ParseTags(ms.ToArray());
        var audioTags = tags.Where(t => t.Type == 8).ToArray();
        Assert.Equal(2, audioTags.Length);
        Assert.Equal(10, (audioTags[0].Data[0] >> 4) & 0x0F);
        Assert.Equal(0, audioTags[0].Data[1]);
    }

    [Fact(DisplayName = "FlvMuxer 首帧自动写头与序列头")]
    public void WriteVideo_AutoHeader()
    {
        var (sps, pps, idr) = H264Nals();
        var key = AnnexB(sps, pps, idr);

        using var ms = new MemoryStream();
        using (var muxer = new FlvMuxer(ms, leaveOpen: true))
        {
            muxer.WriteHeader(640, 480, VideoTypes.H264, 25);
            muxer.WriteVideo(new VPacket(new ArrayPacket(key), VideoTypes.H264) { IsKeyFrame = true });
            muxer.Flush();
        }

        var bytes = ms.ToArray();
        Assert.Equal((Byte)'F', bytes[0]);
        Assert.Equal((Byte)'L', bytes[1]);
        Assert.Equal((Byte)'V', bytes[2]);
        Assert.Contains(ParseTags(bytes), t => t.Type == 9 && t.Data.Length > 5 && t.Data[1] == 0);
    }

    [Fact(DisplayName = "FlvMuxer 每个 Tag 的 PrevTagSize 与实际长度一致")]
    public void WriteVideo_PrevTagSize_Matches()
    {
        var (sps, pps, idr) = H264Nals();
        var key = AnnexB(sps, pps, idr);
        var pFrame = AnnexB([0x41, 0x9A, 0x00, 0x11], [0x41, 0x9A, 0x22]);

        using var ms = new MemoryStream();
        using (var muxer = new FlvMuxer(ms, leaveOpen: true))
        {
            muxer.WriteHeader(640, 480, VideoTypes.H264, 25);
            muxer.WriteVideo(new VPacket(new ArrayPacket(key), VideoTypes.H264) { PTS = 0, IsKeyFrame = true });
            muxer.WriteVideo(new VPacket(new ArrayPacket(pFrame), VideoTypes.H264) { PTS = 40 });
            muxer.Flush();
        }

        var flv = ms.ToArray();
        var pos = 13;
        var count = 0;
        while (pos + 11 <= flv.Length)
        {
            var size = (flv[pos + 1] << 16) | (flv[pos + 2] << 8) | flv[pos + 3];
            var prevSize = (flv[pos + 11 + size] << 24) | (flv[pos + 12 + size] << 16) | (flv[pos + 13 + size] << 8) | flv[pos + 14 + size];
            Assert.Equal(11 + size, prevSize);
            pos += 11 + size + 4;
            count++;
        }

        Assert.Equal(flv.Length, pos);
        Assert.True(count >= 2);
    }

    [Fact(DisplayName = "FlvMuxer 多 NAL 关键帧 AVCC 内容逐段一致")]
    public void WriteVideo_AvccContent_MatchesNals()
    {
        var (sps, pps, idr) = H264Nals();
        var key = AnnexB(sps, pps, idr);

        using var ms = new MemoryStream();
        using (var muxer = new FlvMuxer(ms, leaveOpen: true))
        {
            muxer.WriteHeader(640, 480, VideoTypes.H264, 25);
            muxer.WriteVideo(new VPacket(new ArrayPacket(key), VideoTypes.H264) { PTS = 0, IsKeyFrame = true });
            muxer.Flush();
        }

        var tags = ParseTags(ms.ToArray());
        var naluTag = tags.First(t => t.Type == 9 && t.Data.Length > 5 && t.Data[1] == 1);
        var payload = naluTag.Data.AsSpan(5);

        var offset = 0;
        foreach (var nal in new[] { sps, pps, idr })
        {
            var length = (payload[offset] << 24) | (payload[offset + 1] << 16) | (payload[offset + 2] << 8) | payload[offset + 3];
            Assert.Equal(nal.Length, length);
            Assert.Equal(nal, payload.Slice(offset + 4, length).ToArray());
            offset += 4 + length;
        }
        Assert.Equal(payload.Length, offset);
    }

    private static List<(Byte Type, Byte[] Data)> ParseTags(Byte[] flv)
    {
        var tags = new List<(Byte, Byte[])>();
        var pos = 13;
        while (pos + 11 <= flv.Length)
        {
            var type = flv[pos];
            var size = (flv[pos + 1] << 16) | (flv[pos + 2] << 8) | flv[pos + 3];
            if (pos + 11 + size > flv.Length) break;

            var data = new Byte[size];
            Array.Copy(flv, pos + 11, data, 0, size);
            tags.Add((type, data));
            pos += 11 + size + 4;
        }
        return tags;
    }
}

using NewLife.Data;
using NewLife.Video;
using NewLife.Video.MpegPs;
using Xunit;

namespace XUnitTest.MpegPs;

public class PsDemuxerTests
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

    private static VPacket Packet(Byte[] data, Int64 pts, Boolean keyFrame) =>
        new(new ArrayPacket(data), VideoTypes.H264) { PTS = pts, IsKeyFrame = keyFrame };

    [Fact(DisplayName = "PS 封装解封装还原 H.264 帧与 PTS")]
    public void Roundtrip_H264_FramesAndPts()
    {
        var sps = new Byte[] { 0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80 };
        var pps = new Byte[] { 0x68, 0xCE, 0x3C, 0x80 };
        var key = AnnexB(sps, pps, [0x65, 0x88, 0x84, 0x00]);
        var p = AnnexB([0x41, 0x9A, 0x00]);

        var muxer = new PsMuxer(VideoTypes.H264);
        var ps = new List<Byte>();
        ps.AddRange(muxer.WriteVideo(Packet(key, 0, true)));
        ps.AddRange(muxer.WriteVideo(Packet(p, 40, false)));

        var demuxer = new PsDemuxer();
        var frames = demuxer.Write(ps.ToArray());
        Assert.Single(frames);
        Assert.Equal(PsStreamKind.Video, frames[0].Kind);
        Assert.Equal(PsStreamType.H264, frames[0].StreamType);
        Assert.Equal(key, frames[0].Data);
        Assert.Equal(0, frames[0].Pts);
        Assert.True(frames[0].IsKeyFrame);

        var last = demuxer.Flush();
        Assert.NotNull(last);
        Assert.Equal(p, last.Data);
        Assert.Equal(40 * 90, last.Pts);
        Assert.False(last.IsKeyFrame);
    }

    [Fact(DisplayName = "超长帧分片 PES 合并还原")]
    public void Roundtrip_LargeFrame_Coalesced()
    {
        var key = new Byte[130_000];
        for (var i = 0; i < key.Length; i++) key[i] = (Byte)(i & 0xFF);
        key[0] = 0x00;
        key[1] = 0x00;
        key[2] = 0x00;
        key[3] = 0x01;
        key[4] = 0x65;

        var muxer = new PsMuxer(VideoTypes.H264);
        var ps = muxer.WriteVideo(Packet(key, 0, true));

        var demuxer = new PsDemuxer();
        var frames = demuxer.Write(ps);
        Assert.Empty(frames);

        var frame = demuxer.Flush();
        Assert.NotNull(frame);
        Assert.Equal(key.Length, frame.Data.Length);
        Assert.Equal(key, frame.Data);
    }

    [Fact(DisplayName = "分片输入可跨调用解析")]
    public void Write_TruncatedInput_Resumes()
    {
        var key = AnnexB([0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80], [0x68, 0xCE, 0x3C, 0x80], [0x65, 0x88]);
        var muxer = new PsMuxer(VideoTypes.H264);
        var ps = muxer.WriteVideo(Packet(key, 0, true));

        var demuxer = new PsDemuxer();
        var half = ps.Length / 2;
        Assert.Empty(demuxer.Write(ps.AsSpan(0, half)));

        Assert.Empty(demuxer.Write(ps.AsSpan(half)));
        var frame = demuxer.Flush();
        Assert.NotNull(frame);
        Assert.Equal(key, frame.Data);
    }

    [Fact(DisplayName = "PS 封装解封装还原 H.265 关键帧")]
    public void Roundtrip_H265_KeyFrame()
    {
        var vps = new Byte[] { 0x40, 0x01, 0x0C, 0x01 };
        var sps = new Byte[] { 0x42, 0x01, 0x01, 0x01, 0x60 };
        var pps = new Byte[] { 0x44, 0x01, 0xC0 };
        var idr = new Byte[] { 0x26, 0x01, 0xAF };
        var key = AnnexB(vps, sps, pps, idr);

        var muxer = new PsMuxer(VideoTypes.H265);
        var ps = muxer.WriteVideo(new VPacket(new ArrayPacket(key), VideoTypes.H265) { IsKeyFrame = true });

        var demuxer = new PsDemuxer();
        Assert.Empty(demuxer.Write(ps));
        var frame = demuxer.Flush();
        Assert.NotNull(frame);
        Assert.Equal(PsStreamType.H265, frame.StreamType);
        Assert.Equal(VideoTypes.H265, demuxer.VideoType);
        Assert.True(frame.IsKeyFrame);
    }

    [Fact(DisplayName = "PS 音频 PES 输出")]
    public void Roundtrip_AudioPes()
    {
        var muxer = new PsMuxer(VideoTypes.H264);
        var audio = new Byte[] { 0x01, 0x02, 0x03, 0x04 };
        var ps = muxer.WriteAudio(audio, PsStreamType.Aac, 9000);

        var demuxer = new PsDemuxer();
        var frames = demuxer.Write(ps);
        Assert.Single(frames);
        Assert.Equal(PsStreamKind.Audio, frames[0].Kind);
        Assert.Equal(PsStreamType.Aac, frames[0].StreamType);
        Assert.Equal(9000, frames[0].Pts);
        Assert.Equal(audio, frames[0].Data);
    }

    [Fact(DisplayName = "非法数据不抛异常")]
    public void Write_InvalidData_NoThrow()
    {
        var demuxer = new PsDemuxer();
        Assert.Empty(demuxer.Write([0xFF, 0xFF, 0xFF, 0xFF]));
        Assert.Empty(demuxer.Write([0x00, 0x00, 0x01, 0xBA]));
        Assert.Null(demuxer.Flush());
    }
}

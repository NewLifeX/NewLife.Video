using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Streaming;
using Xunit;

namespace XUnitTest.Streaming;

public class RtpFrameAssemblerTests
{
    [Fact(DisplayName = "单 NAL H.264 RTP 重组")]
    public void Push_SingleNal_H264()
    {
        var nal = new Byte[] { 0x65, 0x88, 0x84, 0x00 };
        var packets = new RtpH264Packetizer().Packetize([nal], 90000, 100);
        var assembler = new RtpFrameAssembler(VideoTypes.H264);

        VPacket frame = null;
        foreach (var packet in packets) frame = assembler.Push(packet);

        Assert.NotNull(frame);
        Assert.True(frame.IsKeyFrame);
        Assert.Equal(new Byte[] { 0, 0, 0, 1, 0x65, 0x88, 0x84, 0x00 }, frame.Data.ToArray());
        using (frame) { }
    }

    [Fact(DisplayName = "FU-A 分片 H.264 重组")]
    public void Push_FuA_H264()
    {
        var nal = new Byte[3000];
        nal[0] = 0x65;
        for (var i = 1; i < nal.Length; i++) nal[i] = (Byte)(i & 0xFF);

        var packets = new RtpH264Packetizer(800).Packetize([nal], 90000, 10);
        Assert.True(packets.Length > 1);

        var assembler = new RtpFrameAssembler(VideoTypes.H264);
        VPacket frame = null;
        foreach (var packet in packets) frame = assembler.Push(packet);

        Assert.NotNull(frame);
        var expected = new Byte[4 + nal.Length];
        expected[3] = 1;
        Array.Copy(nal, 0, expected, 4, nal.Length);
        Assert.Equal(expected, frame.Data.ToArray());
        using (frame) { }
    }

    [Fact(DisplayName = "STAP-A 聚合包 H.264 重组")]
    public void Push_StapA_H264()
    {
        var nal1 = new Byte[] { 0x67, 0x42, 0x00, 0x1E };
        var nal2 = new Byte[] { 0x65, 0xCE, 0x3C, 0x80 };
        var payload = new Byte[1 + 2 + nal1.Length + 2 + nal2.Length];
        var offset = 0;
        payload[offset++] = 0x78; // F=0, NRI=3, type=24
        payload[offset++] = 0;
        payload[offset++] = (Byte)nal1.Length;
        Array.Copy(nal1, 0, payload, offset, nal1.Length);
        offset += nal1.Length;
        payload[offset++] = 0;
        payload[offset++] = (Byte)nal2.Length;
        Array.Copy(nal2, 0, payload, offset, nal2.Length);

        var assembler = new RtpFrameAssembler(VideoTypes.H264);
        var frame = assembler.Push(new RtpPacket
        {
            Data = payload,
            Marker = true,
            SequenceNumber = 1,
            Timestamp = 90000,
        });

        Assert.NotNull(frame);
        Assert.Equal(new Byte[] { 0, 0, 0, 1, 0x67, 0x42, 0x00, 0x1E, 0, 0, 0, 1, 0x65, 0xCE, 0x3C, 0x80 }, frame.Data.ToArray());
        using (frame) { }
    }

    [Fact(DisplayName = "FU 分片 H.265 重组")]
    public void Push_Fu_H265()
    {
        var nal = new Byte[3000];
        nal[0] = 0x26; // IDR_W_RADL
        nal[1] = 0x01;
        for (var i = 2; i < nal.Length; i++) nal[i] = (Byte)(i & 0xFF);

        var packets = new RtpH265Packetizer(800).Packetize([nal], 90000, 20);
        Assert.True(packets.Length > 1);

        var assembler = new RtpFrameAssembler(VideoTypes.H265);
        VPacket frame = null;
        foreach (var packet in packets) frame = assembler.Push(packet);

        Assert.NotNull(frame);
        var expected = new Byte[4 + nal.Length];
        expected[3] = 1;
        Array.Copy(nal, 0, expected, 4, nal.Length);
        Assert.Equal(expected, frame.Data.ToArray());
        Assert.True(frame.IsKeyFrame);
        using (frame) { }
    }

    [Fact(DisplayName = "RTP 数据报头解析与时间戳换算")]
    public void Push_Datagram_ConvertsTimestamp()
    {
        var nal = new Byte[] { 0x65, 0x88, 0x84, 0x00 };
        var datagram = BuildDatagram(nal, 90000, 1, marker: true);

        var assembler = new RtpFrameAssembler(VideoTypes.H264);
        var frame = assembler.Push(datagram);

        Assert.NotNull(frame);
        Assert.Equal(0, frame.PTS);
        using (frame) { }
    }

    [Fact(DisplayName = "丢包后等待关键帧")]
    public void Push_SequenceGap_WaitsKeyFrame()
    {
        var assembler = new RtpFrameAssembler(VideoTypes.H264);
        var p1 = new RtpPacket { Data = new Byte[] { 0x41, 0x01 }, Marker = true, SequenceNumber = 1, Timestamp = 90000 };
        Assert.Null(assembler.Push(p1)); // 非关键帧被丢弃

        assembler.Push(new RtpPacket { Data = new Byte[] { 0x41, 0x02 }, Marker = true, SequenceNumber = 3, Timestamp = 93000 });
        Assert.True(assembler.IsWaitingKeyFrame);

        var key = new RtpPacket { Data = new Byte[] { 0x65, 0x01 }, Marker = true, SequenceNumber = 4, Timestamp = 96000 };
        var frame = assembler.Push(key);
        Assert.NotNull(frame);
        Assert.True(frame.IsKeyFrame);
        Assert.False(assembler.IsWaitingKeyFrame);
        using (frame) { }
    }

    [Fact(DisplayName = "非法 RTP 版本抛异常")]
    public void Push_InvalidVersion_Throws()
    {
        var datagram = new Byte[12];
        datagram[0] = 0x40; // version 1

        var assembler = new RtpFrameAssembler(VideoTypes.H264);
        Assert.Throws<ArgumentException>(() => assembler.Push(datagram));
    }

    private static Byte[] BuildDatagram(Byte[] payload, UInt32 timestamp, UInt16 sequence, Boolean marker)
    {
        var datagram = new Byte[12 + payload.Length];
        datagram[0] = 0x80;
        datagram[1] = (Byte)((marker ? 0x80 : 0) | 96);
        datagram[2] = (Byte)(sequence >> 8);
        datagram[3] = (Byte)sequence;
        datagram[4] = (Byte)(timestamp >> 24);
        datagram[5] = (Byte)(timestamp >> 16);
        datagram[6] = (Byte)(timestamp >> 8);
        datagram[7] = (Byte)timestamp;
        Array.Copy(payload, 0, datagram, 12, payload.Length);
        return datagram;
    }
}

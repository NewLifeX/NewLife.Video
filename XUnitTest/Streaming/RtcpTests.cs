using NewLife.Video.Streaming;
using Xunit;

namespace XUnitTest.Streaming;

public class RtcpTests
{
    [Fact(DisplayName = "构建并解析 RTCP 发送者报告")]
    public void SenderReport_RoundTrip()
    {
        var time = new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Utc);
        var ntp = RtcpClock.DateTimeToNtp(time);
        var packet = RtcpPacket.BuildSenderReport(0x12345678, ntp, 90000, 100, 20000);

        var list = RtcpPacket.ParseAll(packet);

        Assert.Single(list);
        var sr = list[0];
        Assert.Equal(2, sr.Version);
        Assert.Equal(RtcpPacketType.SenderReport, sr.PacketType);
        Assert.Equal(0x12345678u, sr.Ssrc);
        Assert.Equal(90000u, sr.RtpTimestamp);
        Assert.Equal(100u, sr.SenderPacketCount);
        Assert.Equal(20000u, sr.SenderOctetCount);
        Assert.Equal(0, Math.Abs((sr.GetNtpTime() - time).TotalSeconds), 3);
    }

    [Fact(DisplayName = "解析复合 RTCP 包中的多个报文")]
    public void ParseAll_Compound()
    {
        var sr = RtcpPacket.BuildSenderReport(1, RtcpClock.DateTimeToNtp(DateTime.UtcNow), 1000);
        var bye = new Byte[8];
        bye[0] = 0x81; // V=2, RC=1
        bye[1] = 203;
        bye[2] = 0x00;
        bye[3] = 0x01;
        bye[4] = 0;
        bye[5] = 0;
        bye[6] = 0;
        bye[7] = 9;

        var compound = new Byte[sr.Length + bye.Length];
        sr.CopyTo(compound, 0);
        bye.CopyTo(compound, sr.Length);

        var list = RtcpPacket.ParseAll(compound);

        Assert.Equal(2, list.Count);
        Assert.Equal(RtcpPacketType.SenderReport, list[0].PacketType);
        Assert.Equal(RtcpPacketType.Bye, list[1].PacketType);
        Assert.Equal(9u, list[1].Ssrc);
    }

    [Fact(DisplayName = "RTCP 时钟完成 RTP→时间映射")]
    public void RtcpClock_RtpToTime()
    {
        var anchorTime = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var clock = new RtcpClock(90000);
        var srBytes = RtcpPacket.BuildSenderReport(7, RtcpClock.DateTimeToNtp(anchorTime), 900000);

        clock.Update(RtcpPacket.ParseAll(srBytes)[0]);

        Assert.True(clock.IsSynchronized);
        Assert.Equal(7u, clock.Ssrc);

        // 90000 ticks = 1 秒
        var t = clock.RtpToTime(990000);
        Assert.Equal(1, Math.Abs((t - anchorTime).TotalSeconds), 2);

        var back = clock.TimeToRtp(anchorTime.AddSeconds(1));
        Assert.Equal(990000u, back);
    }

    [Fact(DisplayName = "未同步的 RTCP 时钟返回默认值")]
    public void RtcpClock_NotSynchronized()
    {
        var clock = new RtcpClock(8000);

        Assert.False(clock.IsSynchronized);
        Assert.Equal(DateTime.MinValue, clock.RtpToTime(1234));
        Assert.Equal(0u, clock.TimeToRtp(DateTime.UtcNow));
    }

    [Fact(DisplayName = "NTP 时间戳与 UTC 时间互转")]
    public void NtpConversion_RoundTrip()
    {
        var time = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var ntp = RtcpClock.DateTimeToNtp(time);

        // 2000-01-01 距 1900 年 100 年（含 24 个闰日）
        Assert.Equal(3155673600UL, ntp >> 32);

        var back = RtcpClock.NtpToDateTime(ntp);
        Assert.Equal(time, back);
    }

    [Fact(DisplayName = "非发送者报告不能更新时钟")]
    public void RtcpClock_RejectsNonSenderReport()
    {
        var clock = new RtcpClock();
        var rr = new RtcpPacket { PacketType = RtcpPacketType.ReceiverReport };

        Assert.Throws<ArgumentException>(() => clock.Update(rr));
        Assert.Throws<ArgumentNullException>(() => clock.Update(null));
    }
}

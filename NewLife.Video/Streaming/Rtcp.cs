using NewLife;

namespace NewLife.Video.Streaming;

/// <summary>RTCP 包类型</summary>
public enum RtcpPacketType : Byte
{
    /// <summary>发送者报告</summary>
    SenderReport = 200,

    /// <summary>接收者报告</summary>
    ReceiverReport = 201,

    /// <summary>源描述</summary>
    SourceDescription = 202,

    /// <summary>成员离开</summary>
    Bye = 203,

    /// <summary>应用自定义</summary>
    Application = 204,
}

/// <summary>RTCP 包。解析复合 RTCP 包中的单个报文（RFC 3550）</summary>
public class RtcpPacket
{
    /// <summary>版本号</summary>
    public Int32 Version { get; set; }

    /// <summary>填充标志</summary>
    public Boolean Padding { get; set; }

    /// <summary>包类型</summary>
    public RtcpPacketType PacketType { get; set; }

    /// <summary>报告块数量（或源数量）</summary>
    public Int32 ReportCount { get; set; }

    /// <summary>同步源标识</summary>
    public UInt32 Ssrc { get; set; }

    /// <summary>NTP 时间戳（64 位定点数：32 位秒 + 32 位小数）</summary>
    public UInt64 NtpTimestamp { get; set; }

    /// <summary>RTP 时间戳（与 NTP 时间对应的同一时刻）</summary>
    public UInt32 RtpTimestamp { get; set; }

    /// <summary>发送者包计数</summary>
    public UInt32 SenderPacketCount { get; set; }

    /// <summary>发送者字节计数</summary>
    public UInt32 SenderOctetCount { get; set; }

    /// <summary>NTP 时间戳对应的 UTC 时间</summary>
    /// <returns>UTC 时间</returns>
    public DateTime GetNtpTime() => RtcpClock.NtpToDateTime(NtpTimestamp);

    /// <summary>解析复合 RTCP 包</summary>
    /// <param name="data">RTCP 数据（可包含多个报文）</param>
    /// <returns>报文列表</returns>
    /// <exception cref="ArgumentNullException">数据为空</exception>
    public static List<RtcpPacket> ParseAll(ReadOnlySpan<Byte> data)
    {
        var list = new List<RtcpPacket>();
        var pos = 0;

        while (pos + 4 <= data.Length)
        {
            var b0 = data[pos];
            var version = (b0 >> 6) & 0x03;
            var padding = ((b0 >> 5) & 0x01) != 0;
            var count = b0 & 0x1F;
            var type = (RtcpPacketType)data[pos + 1];
            var length = (data[pos + 2] << 8) | data[pos + 3];
            var total = (length + 1) * 4;
            if (pos + total > data.Length) break;

            var packet = new RtcpPacket
            {
                Version = version,
                Padding = padding,
                PacketType = type,
                ReportCount = count,
            };

            switch (type)
            {
                case RtcpPacketType.SenderReport:
                    if (total >= 28)
                    {
                        packet.Ssrc = ReadU4(data, pos + 4);
                        packet.NtpTimestamp = ((UInt64)ReadU4(data, pos + 8) << 32) | ReadU4(data, pos + 12);
                        packet.RtpTimestamp = ReadU4(data, pos + 16);
                        packet.SenderPacketCount = ReadU4(data, pos + 20);
                        packet.SenderOctetCount = ReadU4(data, pos + 24);
                    }
                    break;
                case RtcpPacketType.ReceiverReport:
                case RtcpPacketType.SourceDescription:
                case RtcpPacketType.Bye:
                case RtcpPacketType.Application:
                    if (total >= 8) packet.Ssrc = ReadU4(data, pos + 4);
                    break;
            }

            list.Add(packet);
            pos += total;
        }

        return list;
    }

    /// <summary>构建发送者报告（SR）报文</summary>
    /// <param name="ssrc">同步源</param>
    /// <param name="ntpTimestamp">NTP 时间戳</param>
    /// <param name="rtpTimestamp">RTP 时间戳</param>
    /// <param name="packetCount">发送包计数</param>
    /// <param name="octetCount">发送字节计数</param>
    /// <returns>28 字节 SR 包</returns>
    public static Byte[] BuildSenderReport(UInt32 ssrc, UInt64 ntpTimestamp, UInt32 rtpTimestamp, UInt32 packetCount = 0, UInt32 octetCount = 0)
    {
        var data = new Byte[28];
        data[0] = 0x80; // V=2, P=0, RC=0
        data[1] = (Byte)RtcpPacketType.SenderReport;
        data[2] = 0x00;
        data[3] = 0x06; // length = 6 (28 bytes)
        WriteU4(data, 4, ssrc);
        WriteU4(data, 8, (UInt32)(ntpTimestamp >> 32));
        WriteU4(data, 12, (UInt32)(ntpTimestamp & 0xFFFFFFFF));
        WriteU4(data, 16, rtpTimestamp);
        WriteU4(data, 20, packetCount);
        WriteU4(data, 24, octetCount);
        return data;
    }

    private static UInt32 ReadU4(ReadOnlySpan<Byte> data, Int32 pos) =>
        (UInt32)((data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3]);

    private static void WriteU4(Byte[] data, Int32 pos, UInt32 value)
    {
        data[pos] = (Byte)(value >> 24);
        data[pos + 1] = (Byte)(value >> 16);
        data[pos + 2] = (Byte)(value >> 8);
        data[pos + 3] = (Byte)value;
    }
}

/// <summary>RTCP 时钟。完成 NTP ↔ RTP 时间戳映射与音视频同步校准</summary>
/// <remarks>
/// 以 RFC 3550 发送者报告中的 (NTP, RTP) 配对为锚点：RTP 时间戳按采样时钟线性推进，
/// 由此可把任意 RTP 时间戳换算为 UTC 时间，供抖动缓冲与音视频同步使用。
/// </remarks>
public class RtcpClock
{
    /// <summary>NTP 纪元（1900-01-01）与 Unix 纪元之间的秒数差</summary>
    public const Int64 NtpEpochOffsetSeconds = 2208988800;

    /// <summary>同步源</summary>
    public UInt32 Ssrc { get; private set; }

    /// <summary>锚点 NTP 时间戳</summary>
    public UInt64 AnchorNtp { get; private set; }

    /// <summary>锚点 RTP 时间戳</summary>
    public UInt32 AnchorRtp { get; private set; }

    /// <summary>RTP 时钟频率（如视频 90000、音频 8000）</summary>
    public Int32 ClockRate { get; set; } = 90000;

    /// <summary>是否已收到同步锚点</summary>
    public Boolean IsSynchronized { get; private set; }

    /// <summary>创建 RTCP 时钟</summary>
    /// <param name="clockRate">RTP 时钟频率，默认 90000</param>
    public RtcpClock(Int32 clockRate = 90000) => ClockRate = clockRate;

    /// <summary>用发送者报告更新锚点</summary>
    /// <param name="report">包含 NTP 与 RTP 时间戳的 SR 报文</param>
    /// <exception cref="ArgumentNullException">报文为空</exception>
    /// <exception cref="ArgumentException">报文不是发送者报告</exception>
    public void Update(RtcpPacket report)
    {
        if (report == null) throw new ArgumentNullException(nameof(report));
        if (report.PacketType != RtcpPacketType.SenderReport) throw new ArgumentException("Only sender reports carry NTP/RTP mapping.", nameof(report));

        Ssrc = report.Ssrc;
        AnchorNtp = report.NtpTimestamp;
        AnchorRtp = report.RtpTimestamp;
        IsSynchronized = true;
    }

    /// <summary>把 RTP 时间戳换算为 UTC 时间</summary>
    /// <param name="rtpTimestamp">RTP 时间戳</param>
    /// <returns>UTC 时间；未同步时返回 <see cref="DateTime.MinValue"/></returns>
    public DateTime RtpToTime(UInt32 rtpTimestamp)
    {
        if (!IsSynchronized) return DateTime.MinValue;

        var anchor = NtpToDateTime(AnchorNtp);
        var delta = (Int64)rtpTimestamp - AnchorRtp;
        return anchor.AddSeconds((Double)delta / (ClockRate > 0 ? ClockRate : 90000));
    }

    /// <summary>把 UTC 时间换算为 RTP 时间戳</summary>
    /// <param name="time">UTC 时间</param>
    /// <returns>RTP 时间戳；未同步时返回锚点</returns>
    public UInt32 TimeToRtp(DateTime time)
    {
        if (!IsSynchronized) return AnchorRtp;

        var anchor = NtpToDateTime(AnchorNtp);
        var seconds = (time - anchor).TotalSeconds;
        return unchecked((UInt32)(AnchorRtp + (Int64)Math.Round(seconds * (ClockRate > 0 ? ClockRate : 90000))));
    }

    /// <summary>NTP 64 位时间戳转 UTC 时间</summary>
    /// <param name="ntp">NTP 时间戳</param>
    /// <returns>UTC 时间</returns>
    public static DateTime NtpToDateTime(UInt64 ntp)
    {
        var seconds = (Int64)(ntp >> 32);
        var fraction = (UInt32)(ntp & 0xFFFFFFFF);
        var unixSeconds = seconds - NtpEpochOffsetSeconds;
        var epochTicks = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
        var ticks = epochTicks + unixSeconds * TimeSpan.TicksPerSecond + (Int64)(fraction * (Double)TimeSpan.TicksPerSecond / 4294967296.0);
        return new DateTime(ticks, DateTimeKind.Utc);
    }

    /// <summary>UTC 时间转 NTP 64 位时间戳</summary>
    /// <param name="time">UTC 时间</param>
    /// <returns>NTP 时间戳</returns>
    public static UInt64 DateTimeToNtp(DateTime time)
    {
        var utc = time.ToUniversalTime();
        var unixSeconds = (utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Ticks / TimeSpan.TicksPerSecond;
        var seconds = unixSeconds + NtpEpochOffsetSeconds;
        var fraction = (UInt64)((utc.Ticks % TimeSpan.TicksPerSecond) * 4294967296.0 / TimeSpan.TicksPerSecond);
        return ((UInt64)seconds << 32) | (fraction & 0xFFFFFFFF);
    }
}

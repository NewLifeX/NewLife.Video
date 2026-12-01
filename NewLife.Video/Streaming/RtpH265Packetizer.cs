using NewLife.Buffers;
using NewLife.Data;

namespace NewLife.Video.Streaming;

/// <summary>RTP H.265 封包/解包器</summary>
/// <remarks>
/// 支持 H.265 (RFC 7798) 的 RTP 载荷格式。
/// 包括：单 NAL 单元模式、FU-A 分片模式（与 H.264 不同，H.265 的 FU header 结构有差异）。
/// H.265 NAL header 为 2 字节（与 H.264 的 1 字节不同）。
/// </remarks>
public class RtpH265Packetizer
{
    private readonly Int32 _mtu;

    /// <summary>MTU 大小（默认 1400 字节）</summary>
    public Int32 Mtu => _mtu;

    /// <summary>创建 RTP H.265 封包器</summary>
    /// <param name="mtu">最大传输单元</param>
    public RtpH265Packetizer(Int32 mtu = 1400)
    {
        if (mtu < 200) throw new ArgumentOutOfRangeException(nameof(mtu), L.T("MTU cannot be less than 200."));
        _mtu = mtu;
    }

    /// <summary>将 NAL 单元数组封装为 RTP 包数组</summary>
    /// <param name="nalUnits">NAL 单元数组</param>
    /// <param name="timestamp">RTP 时间戳</param>
    /// <param name="sequenceNumber">起始序列号</param>
    /// <returns>RTP 包数组</returns>
    public RtpPacket[] Packetize(Byte[][] nalUnits, Int32 timestamp, Int32 sequenceNumber)
    {
        if (nalUnits == null || nalUnits.Length == 0) return [];

        var packets = new List<RtpPacket>();

        foreach (var nal in nalUnits)
        {
            if (nal.Length <= _mtu - 12)
            {
                // 单 NAL 单元模式
                packets.Add(new RtpPacket
                {
                    Data = nal,
                    Timestamp = (UInt32)timestamp,
                    SequenceNumber = (UInt16)(sequenceNumber++),
                    Marker = false,
                });
            }
            else
            {
                // FU-A 分片模式 (H.265 AP 类型 49)
                var fuPackets = FragmentFuA(nal, timestamp, ref sequenceNumber);
                packets.AddRange(fuPackets);
            }
        }

        if (packets.Count > 0)
            packets[^1].Marker = true;

        return packets.ToArray();
    }

    /// <summary>将单个 NAL 单元分片为 FU-A 包</summary>
    private RtpPacket[] FragmentFuA(Byte[] nal, Int32 timestamp, ref Int32 seqNum)
    {
        if (nal.Length < 2) return [];

        var packets = new List<RtpPacket>();
        var nalHeader = (UInt16)((nal[0] << 8) | nal[1]);
        var nalType = (nalHeader >> 9) & 0x3F; // H.265 NAL type 在 bit 1-6 (6 bits)

        // FU indicator: 保留原始 NAL header 的 F、LayerId、TID，设置 NAL type=49(FU)
        var fuIndicator = (UInt16)((nalHeader & 0x81FF) | (49 << 9));
        var fuHeaderBase = (UInt16)(nalType); // Start/End 位在封装时设置

        var payloadSize = _mtu - 12 - 4; // RTP头(12) + FU indicator(2) + FU header(2)
        var totalFragments = (nal.Length - 2 + payloadSize - 1) / payloadSize;

        for (var i = 0; i < totalFragments; i++)
        {
            var start = 2 + i * payloadSize;
            var length = Math.Min(payloadSize, nal.Length - start);

            var fuHeader = fuHeaderBase;
            if (i == 0)
                fuHeader |= 0x8000; // Start bit (bit 15)
            if (i == totalFragments - 1)
                fuHeader |= 0x4000; // End bit (bit 14)

            var fuData = new Byte[4 + length];
            var fw = new SpanWriter(fuData) { IsLittleEndian = false };
            fw.Write(fuIndicator);
            fw.Write(fuHeader);
            nal.AsSpan(start, length).CopyTo(fw.GetSpan(length));
            fw.Advance(length);

            packets.Add(new RtpPacket
            {
                Data = fuData,
                Timestamp = (UInt32)timestamp,
                SequenceNumber = (UInt16)(seqNum++),
                Marker = i == totalFragments - 1,
            });
        }

        return packets.ToArray();
    }

    /// <summary>将 RTP 包反封装为 NAL 单元数组</summary>
    /// <param name="packets">RTP 包序列</param>
    /// <returns>NAL 单元数组</returns>
    /// <remarks>FU-A 重组先扫描整组长度再一次分配，避免逐字节累加与多次扩容</remarks>
    public Byte[][] Depacketize(RtpPacket[] packets)
    {
        if (packets == null || packets.Length == 0) return [];

        var nals = new List<Byte[]>();

        for (var i = 0; i < packets.Length; i++)
        {
            var data = packets[i].Data;
            if (data == null || data.Length < 2) continue;

            var nalHeader = (UInt16)((data[0] << 8) | data[1]);
            var nalType = (nalHeader >> 9) & 0x3F;

            if (nalType < 48)
            {
                // 单 NAL 单元模式
                nals.Add(data);
            }
            else if (nalType == 48) // AP (聚合包)
            {
                var offset = 2;
                while (offset + 2 <= data.Length)
                {
                    var nalSize = (data[offset] << 8) | data[offset + 1];
                    offset += 2;
                    if (nalSize == 0 || offset + nalSize > data.Length) break;

                    nals.Add(data.AsSpan(offset, nalSize).ToArray());
                    offset += nalSize;
                }
            }
            else if (nalType == 49) // FU-A
            {
                if (data.Length < 4) continue;

                var fuHeader = (UInt16)((data[2] << 8) | data[3]);
                var start = (fuHeader & 0x8000) != 0;

                // 扫描本组分片：起始分片开始，遇到下一个起始分片或非分片包结束
                var payload = 0;
                var end = i;
                var lastHasEnd = false;
                for (var j = i; j < packets.Length; j++)
                {
                    var d = packets[j].Data;
                    if (d == null || d.Length < 4) break;

                    var fh = (UInt16)((d[2] << 8) | d[3]);
                    if ((fh & 0x8000) != 0 && j > i) break;

                    payload += d.Length - 4;
                    end = j;
                    lastHasEnd = (fh & 0x4000) != 0;

                    // 与原实现一致：遇到结束分片即产出该 NAL，后续分片另起一组
                    if (lastHasEnd) break;
                }

                // 缺少结束标记的残片按原实现丢弃
                if (!lastHasEnd)
                {
                    i = end;
                    continue;
                }

                var headerBytes = start ? 2 : 0;
                var nalData = new Byte[headerBytes + payload];
                if (start)
                {
                    // 重构 NAL header: 保留 FU indicator 中的 F、LayerId、TID，替换 NAL type
                    var originalNalHeader = (UInt16)((nalHeader & 0x81FF) | ((fuHeader & 0x3F) << 9));
                    nalData[0] = (Byte)(originalNalHeader >> 8);
                    nalData[1] = (Byte)(originalNalHeader & 0xFF);
                }

                var pos = headerBytes;
                for (var j = i; j <= end; j++)
                {
                    var d = packets[j].Data;
                    var len = d.Length - 4;
                    Array.Copy(d, 4, nalData, pos, len);
                    pos += len;
                }

                nals.Add(nalData);
                i = end;
            }
        }

        return nals.ToArray();
    }
}

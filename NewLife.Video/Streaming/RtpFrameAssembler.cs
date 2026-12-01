using NewLife.Data;
using System.Buffers.Binary;

namespace NewLife.Video.Streaming;

/// <summary>RTP 固定头解析结果</summary>
public readonly struct RtpHeader
{
    /// <summary>标记位（帧结束）</summary>
    public Boolean Marker { get; init; }

    /// <summary>载荷类型</summary>
    public Byte PayloadType { get; init; }

    /// <summary>序列号</summary>
    public UInt16 SequenceNumber { get; init; }

    /// <summary>时间戳（32 位）</summary>
    public UInt32 Timestamp { get; init; }

    /// <summary>同步源</summary>
    public UInt32 Ssrc { get; init; }

    /// <summary>载荷在数据报中的偏移</summary>
    public Int32 PayloadOffset { get; init; }

    /// <summary>载荷长度</summary>
    public Int32 PayloadLength { get; init; }

    /// <summary>解析 RTP 数据报</summary>
    /// <param name="data">完整 RTP 数据报</param>
    /// <returns>RTP 头</returns>
    public static RtpHeader Parse(ReadOnlySpan<Byte> data)
    {
        if (data.Length < 12) throw new ArgumentException(L.T("Invalid RTP packet: header is shorter than 12 bytes."));

        var b0 = data[0];
        var version = b0 >> 6;
        if (version != 2) throw new ArgumentException(L.T("Invalid RTP version."));

        var padding = (b0 & 0x20) != 0;
        var extension = (b0 & 0x10) != 0;
        var csrcCount = b0 & 0x0F;

        var b1 = data[1];
        var marker = (b1 & 0x80) != 0;
        var payloadType = (Byte)(b1 & 0x7F);
        var sequence = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(2, 2));
        var timestamp = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(4, 4));
        var ssrc = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(8, 4));

        var headerLength = 12 + csrcCount * 4;
        if (extension)
        {
            if (data.Length < headerLength + 4)
                throw new ArgumentException(L.T("Invalid RTP packet: extension header is truncated."));
            var extensionLength = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(headerLength + 2, 2));
            headerLength += 4 + extensionLength * 4;
        }

        if (headerLength > data.Length)
            throw new ArgumentException(L.T("Invalid RTP packet: header exceeds packet length."));

        var payloadEnd = data.Length;
        if (padding)
        {
            var paddingLength = data[^1];
            payloadEnd -= paddingLength;
            if (payloadEnd < headerLength)
                throw new ArgumentException(L.T("Invalid RTP packet: padding exceeds payload length."));
        }

        return new RtpHeader
        {
            Marker = marker,
            PayloadType = payloadType,
            SequenceNumber = sequence,
            Timestamp = timestamp,
            Ssrc = ssrc,
            PayloadOffset = headerLength,
            PayloadLength = payloadEnd - headerLength,
        };
    }
}

/// <summary>RTP 帧重组器。把 H.264/H.265 RTP 包重组为完整 Annex B 帧</summary>
/// <remarks>
/// 支持 H.264 单 NAL/FU-A/STAP-A、H.265 单 NAL/FU/AP。按序列号检测丢包，
/// 丢包或时间戳跳变时丢弃当前帧并等待下一个关键帧。RTP 90kHz 时间戳换算为毫秒。
/// </remarks>
public class RtpFrameAssembler
{
    private readonly VideoTypes _codecType;
    private readonly Int32 _clockRate;

    private readonly List<Byte> _pending = [];
    private UInt16 _lastSequence;
    private Boolean _hasLastSequence;
    private Boolean _waitingKeyFrame = true;
    private Boolean _fuStarted;
    private UInt32 _pendingTimestamp;
    private UInt32 _baseTimestamp;
    private Boolean _hasBaseTimestamp;
    private Int64 _frameIndex;

    /// <summary>视频编码类型</summary>
    public VideoTypes CodecType => _codecType;

    /// <summary>SDP 提供的 Annex B 参数集（SPS/PPS/VPS），用于关键帧前补齐</summary>
    public Byte[] ParameterSets { get; set; }

    /// <summary>已重组帧数</summary>
    public Int64 FramesAssembled { get; private set; }

    /// <summary>已丢弃帧数</summary>
    public Int64 FramesDropped { get; private set; }

    /// <summary>是否正在等待关键帧</summary>
    public Boolean IsWaitingKeyFrame => _waitingKeyFrame;

    /// <summary>创建 RTP 帧重组器</summary>
    /// <param name="codecType">视频编码类型（H.264/H.265）</param>
    /// <param name="clockRate">时钟频率，视频默认 90000</param>
    public RtpFrameAssembler(VideoTypes codecType, Int32 clockRate = 90000)
    {
        if (codecType != VideoTypes.H264 && codecType != VideoTypes.H265)
            throw new ArgumentException(L.T("Unsupported codec type: {0}.", codecType), nameof(codecType));

        _codecType = codecType;
        _clockRate = clockRate > 0 ? clockRate : 90000;
    }

    /// <summary>输入一个 RTP 数据报</summary>
    /// <param name="datagram">完整 RTP 数据报</param>
    /// <returns>重组完成的视频帧；尚未完成时返回 null</returns>
    public VPacket Push(ReadOnlySpan<Byte> datagram)
    {
        var header = RtpHeader.Parse(datagram);
        return PushCore(datagram.Slice(header.PayloadOffset, header.PayloadLength), header.Marker, header.SequenceNumber, header.Timestamp);
    }

    /// <summary>输入一个已解析的 RTP 包</summary>
    /// <param name="packet">RTP 包（Data 为载荷）</param>
    /// <returns>重组完成的视频帧；尚未完成时返回 null</returns>
    public VPacket Push(RtpPacket packet)
    {
        if (packet?.Data == null) return null;
        return PushCore(packet.Data, packet.Marker, packet.SequenceNumber, packet.Timestamp);
    }

    /// <summary>清空未完成的帧</summary>
    public void Reset()
    {
        _pending.Clear();
        _hasLastSequence = false;
        _waitingKeyFrame = true;
        _hasBaseTimestamp = false;
        _frameIndex = 0;
    }

    private VPacket PushCore(ReadOnlySpan<Byte> payload, Boolean marker, UInt16 sequence, UInt32 timestamp)
    {
        if (payload.Length == 0) return null;

        if (_hasLastSequence && (UInt16)(sequence - _lastSequence) != 1)
        {
            DropPending();
            _waitingKeyFrame = true;
        }
        _lastSequence = sequence;
        _hasLastSequence = true;

        if (_pending.Count > 0 && timestamp != _pendingTimestamp)
        {
            // Marker 丢失或时间戳跳变，丢弃不完整帧
            DropPending();
            _waitingKeyFrame = true;
        }
        if (_pending.Count == 0) _pendingTimestamp = timestamp;

        if (!AppendPayload(payload)) return null;

        if (!marker) return null;
        return CompleteFrame(timestamp);
    }

    private Boolean AppendPayload(ReadOnlySpan<Byte> payload)
    {
        if (_codecType == VideoTypes.H265) return AppendH265(payload);

        var nalType = payload[0] & 0x1F;
        switch (nalType)
        {
            case >= 1 and <= 23:
                AppendStartCode();
                Append(payload);
                return true;

            case 24: // STAP-A
            {
                var offset = 1;
                var appended = false;
                while (offset + 2 <= payload.Length)
                {
                    var length = BinaryPrimitives.ReadUInt16BigEndian(payload.Slice(offset, 2));
                    offset += 2;
                    if (length == 0 || offset + length > payload.Length) break;

                    AppendStartCode();
                    Append(payload.Slice(offset, length));
                    offset += length;
                    appended = true;
                }
                return appended;
            }

            case 28: // FU-A
            {
                if (payload.Length < 3) return false;
                var fuHeader = payload[1];
                var start = (fuHeader & 0x80) != 0;
                var end = (fuHeader & 0x40) != 0;

                if (start)
                {
                    _fuStarted = true;
                    AppendStartCode();
                    AppendByte((Byte)((payload[0] & 0xE0) | (fuHeader & 0x1F)));
                    Append(payload[2..]);
                }
                else
                {
                    if (!_fuStarted) return false;
                    Append(payload[2..]);
                }
                if (end) _fuStarted = false;
                return end || _pending.Count > 0;
            }

            default:
                return false;
        }
    }

    private Boolean AppendH265(ReadOnlySpan<Byte> payload)
    {
        if (payload.Length < 2) return false;

        var nalType = (payload[0] >> 1) & 0x3F;
        if (nalType <= 47)
        {
            AppendStartCode();
            Append(payload);
            return true;
        }

        if (nalType == 48) // AP
        {
            var offset = 2;
            var appended = false;
            while (offset + 2 <= payload.Length)
            {
                var length = BinaryPrimitives.ReadUInt16BigEndian(payload.Slice(offset, 2));
                offset += 2;
                if (length == 0 || offset + length > payload.Length) break;

                AppendStartCode();
                Append(payload.Slice(offset, length));
                offset += length;
                appended = true;
            }
            return appended;
        }

        if (nalType == 49) // FU
        {
            if (payload.Length < 4) return false;

            // 兼容两种 FU 头格式：
            // RFC 7798：2 字节 PayloadHdr + 1 字节 FU header + 数据
            // 本库 RtpH265Packetizer：2 字节 PayloadHdr + 2 字节 FU header + 数据
            var packetizerFormat = payload.Length >= 5 && (payload[2] & 0x3F) == 0 && payload[3] <= 47;
            Boolean start;
            Boolean end;
            Byte fuType;
            Int32 payloadOffset;
            if (packetizerFormat)
            {
                var fuHeader = (UInt16)((payload[2] << 8) | payload[3]);
                start = (fuHeader & 0x8000) != 0;
                end = (fuHeader & 0x4000) != 0;
                fuType = (Byte)(fuHeader & 0x3F);
                payloadOffset = 4;
            }
            else
            {
                var fuHeader = payload[2];
                start = (fuHeader & 0x80) != 0;
                end = (fuHeader & 0x40) != 0;
                fuType = (Byte)(fuHeader & 0x3F);
                payloadOffset = 3;
            }

            if (start)
            {
                _fuStarted = true;
                AppendStartCode();
                AppendByte((Byte)((payload[0] & 0x81) | ((fuType & 0x3F) << 1)));
                AppendByte(payload[1]);
                Append(payload[payloadOffset..]);
            }
            else
            {
                if (!_fuStarted) return false;
                Append(payload[payloadOffset..]);
            }
            if (end) _fuStarted = false;
            return end || _pending.Count > 0;
        }

        return false;
    }

    private VPacket CompleteFrame(UInt32 timestamp)
    {
        if (_pending.Count == 0) return null;

        var data = _pending.ToArray();
        _pending.Clear();
        _fuStarted = false;

        var isKeyFrame = VideoCodecConfig.ContainsKeyFrame(data, _codecType);
        if (_waitingKeyFrame && !isKeyFrame)
        {
            FramesDropped++;
            return null;
        }

        if (isKeyFrame && ParameterSets != null && ParameterSets.Length > 0)
        {
            var combined = new Byte[ParameterSets.Length + data.Length];
            Buffer.BlockCopy(ParameterSets, 0, combined, 0, ParameterSets.Length);
            Buffer.BlockCopy(data, 0, combined, ParameterSets.Length, data.Length);
            data = combined;
        }

        var pts = ConvertTimestamp(timestamp);
        _waitingKeyFrame = false;
        FramesAssembled++;

        return new VPacket(new ArrayPacket(data), _codecType)
        {
            PTS = pts,
            DTS = pts,
            IsKeyFrame = isKeyFrame,
            FrameIndex = _frameIndex++,
        };
    }

    private Int64 ConvertTimestamp(UInt32 timestamp)
    {
        if (!_hasBaseTimestamp)
        {
            _baseTimestamp = timestamp;
            _hasBaseTimestamp = true;
        }

        var delta = unchecked(timestamp - _baseTimestamp);
        return (Int64)delta * 1000 / _clockRate;
    }

    private void DropPending()
    {
        if (_pending.Count > 0)
        {
            _pending.Clear();
            _fuStarted = false;
            FramesDropped++;
        }
    }

    private void AppendStartCode()
    {
        _pending.Add(0);
        _pending.Add(0);
        _pending.Add(0);
        _pending.Add(1);
    }

    private void AppendByte(Byte value) => _pending.Add(value);

    private void Append(ReadOnlySpan<Byte> data)
    {
        foreach (var item in data) _pending.Add(item);
    }
}

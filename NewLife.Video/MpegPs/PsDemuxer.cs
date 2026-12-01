using NewLife.Video;
using System.Buffers.Binary;

namespace NewLife.Video.MpegPs;

/// <summary>MPEG-PS（Program Stream）解封装器。增量解析 PS 包并输出视频/音频 PES 帧</summary>
/// <remarks>
/// 适用于 GB/T 28181、JT/T 1078 等 PS over RTP 场景。视频 PES 以“带 PTS 的新 PES”为帧边界，
/// 无 PTS 的后续 PES 合并到当前帧；输出视频数据为 Annex B 码流。
/// 解析器对未知起始码、截断输入和重复 PSM 容错，不抛异常。
/// </remarks>
public class PsDemuxer
{
    private readonly Dictionary<Byte, PsStreamType> _streamTypes = [];

    private Byte[] _buffer = new Byte[64 * 1024];
    private Int32 _start;
    private Int32 _end;

    private Byte[] _pendingVideo;
    private Int64 _pendingPts;
    private Int64 _pendingDts;
    private PsStreamType _videoType = PsStreamType.Unknown;

    /// <summary>视频编码类型。尚未识别时返回 <see cref="VideoTypes.Unknown"/></summary>
    public VideoTypes VideoType => _videoType switch
    {
        PsStreamType.H264 => VideoTypes.H264,
        PsStreamType.H265 => VideoTypes.H265,
        _ => VideoTypes.Unknown,
    };

    /// <summary>是否还有待输出的视频帧</summary>
    public Boolean HasPendingFrame => _pendingVideo != null;

    /// <summary>写入 PS 数据并解析出已完成帧</summary>
    /// <param name="data">PS 数据（可跨多个调用）</param>
    /// <returns>已完成的 PES 帧列表</returns>
    public IList<PsPesFrame> Write(ReadOnlySpan<Byte> data)
    {
        Append(data);
        return Parse();
    }

    /// <summary>输出当前待完成的视频帧。流结束时调用</summary>
    /// <returns>视频帧；没有待输出帧时返回 null</returns>
    public PsPesFrame Flush()
    {
        if (_pendingVideo == null) return null;

        var frame = CreateVideoFrame();
        _pendingVideo = null;
        return frame;
    }

    /// <summary>重置解析状态</summary>
    public void Reset()
    {
        _streamTypes.Clear();
        _start = 0;
        _end = 0;
        _pendingVideo = null;
        _pendingPts = 0;
        _pendingDts = 0;
        _videoType = PsStreamType.Unknown;
    }

    #region 解析

    private List<PsPesFrame> Parse()
    {
        var frames = new List<PsPesFrame>();
        var span = _buffer.AsSpan(_start, _end - _start);
        var pos = 0;

        while (pos + 4 <= span.Length)
        {
            var start = FindStartCode(span, pos);
            if (start < 0)
            {
                // 保留末尾 3 字节，等待跨包起始码
                pos = Math.Max(pos, span.Length - 3);
                break;
            }
            pos = start;

            if (pos + 4 > span.Length) break;
            var code = span[pos + 3];

            if (code == 0xBA)
            {
                var packLength = IsMpeg2PackHeader(span, pos) ? 14 : 12;
                if (pos + packLength > span.Length) break;
                pos += packLength;
                continue;
            }

            if (code == 0xBB)
            {
                if (pos + 6 > span.Length) break;
                var total = 6 + ReadBE16(span, pos + 4);
                if (pos + total > span.Length) break;
                pos += total;
                continue;
            }

            if (code == 0xBC)
            {
                if (pos + 6 > span.Length) break;
                var total = 6 + ReadBE16(span, pos + 4);
                if (pos + total > span.Length) break;
                ParseProgramStreamMap(span.Slice(pos, total));
                pos += total;
                continue;
            }

            if (code is 0xBE or 0xFF)
            {
                if (pos + 6 > span.Length) break;
                var total = 6 + ReadBE16(span, pos + 4);
                if (pos + total > span.Length) break;
                pos += total;
                continue;
            }

            if (code is >= 0xC0 and <= 0xEF || code == 0xBD)
            {
                if (pos + 6 > span.Length) break;

                var packetLength = ReadBE16(span, pos + 4);
                var total = 0;
                if (packetLength > 0)
                {
                    total = 6 + packetLength;
                    if (pos + total > span.Length) break;
                }
                else
                {
                    var next = FindStartCode(span, pos + 6);
                    if (next < 0) break;
                    total = next - pos;
                }

                ParsePes(span.Slice(pos, total), code, frames);
                pos += total;
                continue;
            }

            // 未知起始码，前进一字节重新同步
            pos += 4;
        }

        Consume(pos);
        return frames;
    }

    private void ParseProgramStreamMap(ReadOnlySpan<Byte> data)
    {
        if (data.Length < 12) return;

        var psmLength = ReadBE16(data, 4);
        var end = Math.Min(data.Length, 6 + psmLength);
        var p = 6;
        if (p + 4 > end) return;

        p += 2; // current_next_indicator/reserved/version + reserved/marker
        var infoLength = ReadBE16(data, p);
        p += 2 + infoLength;
        if (p + 2 > end) return;

        var esLength = ReadBE16(data, p);
        p += 2;
        var esEnd = Math.Min(end, p + esLength);

        while (p + 4 <= esEnd)
        {
            var streamType = (PsStreamType)data[p];
            var streamId = data[p + 1];
            var esInfoLength = ReadBE16(data, p + 2);
            p += 4 + esInfoLength;

            if (streamType != PsStreamType.Unknown)
                _streamTypes[streamId] = streamType;
        }
    }

    private void ParsePes(ReadOnlySpan<Byte> data, Byte streamId, List<PsPesFrame> frames)
    {
        if (data.Length < 9) return;

        var p = 6;
        var payloadStart = p;
        var pts = -1L;
        var dts = -1L;

        var first = data[p];
        if ((first & 0xC0) == 0x80)
        {
            // MPEG-2 PES
            var flags = data[p + 1];
            var headerLength = data[p + 2];
            payloadStart = p + 3 + headerLength;

            var ptsDtsFlags = (flags >> 6) & 0x03;
            if (ptsDtsFlags is 2 or 3 && p + 8 <= data.Length) pts = ReadPts(data, p + 3);
            if (ptsDtsFlags == 3 && p + 13 <= data.Length) dts = ReadPts(data, p + 8);
        }
        else if ((first & 0xF0) == 0x20 && p + 5 <= data.Length)
        {
            // MPEG-1 PES，仅 PTS
            pts = ReadPts(data, p);
            payloadStart = p + 5;
        }
        else if ((first & 0xF0) == 0x30 && p + 10 <= data.Length)
        {
            // MPEG-1 PES，PTS + DTS
            pts = ReadPts(data, p);
            dts = ReadPts(data, p + 5);
            payloadStart = p + 10;
        }

        if (payloadStart >= data.Length) return;
        var payload = data.Slice(payloadStart);
        if (payload.Length == 0) return;

        if (streamId is >= 0xE0 and <= 0xEF)
        {
            var streamType = _streamTypes.TryGetValue(streamId, out var type) ? type : DetectVideoType(payload);
            if (streamType == PsStreamType.Unknown) streamType = PsStreamType.H264;
            _videoType = streamType;

            if (pts >= 0)
            {
                if (_pendingVideo != null)
                    frames.Add(CreateVideoFrame());

                _pendingVideo = payload.ToArray();
                _pendingPts = pts;
                _pendingDts = dts >= 0 ? dts : pts;
            }
            else if (_pendingVideo != null)
            {
                var combined = new Byte[_pendingVideo.Length + payload.Length];
                Buffer.BlockCopy(_pendingVideo, 0, combined, 0, _pendingVideo.Length);
                payload.CopyTo(combined.AsSpan(_pendingVideo.Length));
                _pendingVideo = combined;
            }
            else
            {
                _pendingVideo = payload.ToArray();
                _pendingPts = 0;
                _pendingDts = 0;
            }
        }
        else if (streamId is >= 0xC0 and <= 0xDF || streamId == 0xBD)
        {
            var streamType = _streamTypes.TryGetValue(streamId, out var type) ? type : PsStreamType.Unknown;
            frames.Add(new PsPesFrame
            {
                Kind = PsStreamKind.Audio,
                StreamType = streamType,
                Data = payload.ToArray(),
                Pts = pts >= 0 ? pts : 0,
                Dts = dts >= 0 ? dts : pts >= 0 ? pts : 0,
                IsKeyFrame = true,
            });
        }
    }

    private PsPesFrame CreateVideoFrame()
    {
        var data = _pendingVideo;
        return new PsPesFrame
        {
            Kind = PsStreamKind.Video,
            StreamType = _videoType,
            Data = data,
            Pts = _pendingPts,
            Dts = _pendingDts,
            IsKeyFrame = _videoType == PsStreamType.H264 && VideoCodecConfig.ContainsKeyFrame(data, VideoTypes.H264) ||
                         _videoType == PsStreamType.H265 && VideoCodecConfig.ContainsKeyFrame(data, VideoTypes.H265),
        };
    }

    private static PsStreamType DetectVideoType(ReadOnlySpan<Byte> payload)
    {
        foreach (var nal in VideoCodecConfig.SplitNalUnits(payload))
        {
            if (nal.Length < 1) continue;

            var h264Type = nal[0] & 0x1F;
            if (h264Type is 5 or 7 or 8) return PsStreamType.H264;

            if (nal.Length >= 2)
            {
                var h265Type = (nal[0] >> 1) & 0x3F;
                if (h265Type is 32 or 33 or 34 || h265Type is >= 16 and <= 21) return PsStreamType.H265;
            }
        }

        return PsStreamType.H264;
    }

    private static Int64 ReadPts(ReadOnlySpan<Byte> data, Int32 offset)
    {
        if (offset + 5 > data.Length) return 0;
        return ((Int64)(data[offset] & 0x0E) << 29) |
               ((Int64)data[offset + 1] << 22) |
               ((Int64)(data[offset + 2] & 0xFE) << 14) |
               ((Int64)data[offset + 3] << 7) |
               ((Int64)(data[offset + 4] & 0xFE) >> 1);
    }

    private static Int32 FindStartCode(ReadOnlySpan<Byte> data, Int32 offset)
    {
        for (var i = offset; i + 3 <= data.Length; i++)
        {
            if (data[i] == 0 && data[i + 1] == 0 && data[i + 2] == 1) return i;
        }
        return -1;
    }

    private static Boolean IsMpeg2PackHeader(ReadOnlySpan<Byte> data, Int32 offset) =>
        offset + 4 < data.Length && (data[offset + 4] & 0xC0) == 0x40;

    private static Int32 ReadBE16(ReadOnlySpan<Byte> data, Int32 offset) =>
        offset + 2 <= data.Length ? BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset, 2)) : 0;

    #endregion

    #region 缓冲

    private void Append(ReadOnlySpan<Byte> data)
    {
        if (data.Length == 0) return;

        var count = _end - _start;
        if (_end + data.Length > _buffer.Length)
        {
            if (count + data.Length > _buffer.Length)
            {
                var size = Math.Max(count + data.Length, _buffer.Length * 2);
                var buffer = new Byte[size];
                Buffer.BlockCopy(_buffer, _start, buffer, 0, count);
                _buffer = buffer;
            }
            else
            {
                Buffer.BlockCopy(_buffer, _start, _buffer, 0, count);
            }
            _start = 0;
            _end = count;
        }

        data.CopyTo(_buffer.AsSpan(_end));
        _end += data.Length;
    }

    private void Consume(Int32 count)
    {
        if (count <= 0) return;

        _start += count;
        if (_start >= _end)
        {
            _start = 0;
            _end = 0;
        }
        else if (_start > _buffer.Length / 2)
        {
            var size = _end - _start;
            Buffer.BlockCopy(_buffer, _start, _buffer, 0, size);
            _start = 0;
            _end = size;
        }
    }

    #endregion
}

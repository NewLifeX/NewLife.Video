namespace NewLife.Video.MpegPs;

using NewLife.Data;

/// <summary>MPEG-PS（Program Stream）封装器。把 Annex B 视频帧封装为 PS 包</summary>
/// <remarks>
/// 生成 Pack Header + System Header + PSM + PES。首包与周期性关键帧写入 PSM，
/// 超长帧拆分为多个 PES，仅首个 PES 携带 PTS/DTS。适用于 GB/T 28181、JT/T 1078 转发与录制。
/// </remarks>
public class PsMuxer
{
    private readonly PsStreamType _videoType;
    private readonly Byte _videoStreamId;
    private readonly Dictionary<Byte, PsStreamType> _audioStreams = [];
    private Boolean _needHeaders = true;
    private Int64 _lastPsmPts;

    /// <summary>创建 PS 封装器</summary>
    /// <param name="codecType">视频编码类型（H.264/H.265）</param>
    /// <param name="videoStreamId">视频 PES 流标识，默认 0xE0</param>
    public PsMuxer(VideoTypes codecType, Byte videoStreamId = 0xE0)
    {
        _videoType = codecType switch
        {
            VideoTypes.H264 => PsStreamType.H264,
            VideoTypes.H265 => PsStreamType.H265,
            _ => throw new ArgumentException(L.T("Unsupported codec type: {0}.", codecType), nameof(codecType)),
        };
        _videoStreamId = videoStreamId;
    }

    /// <summary>封装一帧视频数据</summary>
    /// <param name="packet">视频数据包（Annex B）</param>
    /// <returns>PS 字节流</returns>
    public Byte[] WriteVideo(VPacket packet)
    {
        if (packet?.Data == null) return [];

        var data = packet.Data.GetSpan();
        if (data.Length == 0) return [];

        var pts = packet.PTS > 0 ? packet.PTS * 90 : 0;
        var dts = packet.DTS > 0 ? packet.DTS * 90 : pts;

        // 预留整帧容量：除最终结果数组外不再复制载荷，PS 头约百字节量级
        using var ms = new MemoryStream(data.Length + 512);
        WriteHeadersIfNeeded(ms, pts, packet.IsKeyFrame);

        const Int32 maxPayload = 65000;
        var offset = 0;
        var first = true;
        while (offset < data.Length)
        {
            var count = Math.Min(maxPayload, data.Length - offset);
            var chunk = data.Slice(offset, count);
            WritePes(ms, _videoStreamId, chunk, first ? pts : -1, first && dts != pts ? dts : -1);
            offset += count;
            first = false;
        }

        return ms.ToArray();
    }

    /// <summary>封装一帧音频数据</summary>
    /// <param name="data">音频裸帧</param>
    /// <param name="streamType">音频流类型</param>
    /// <param name="pts">显示时间戳（90kHz）</param>
    /// <param name="streamId">音频 PES 流标识，默认 0xC0</param>
    /// <returns>PS 字节流</returns>
    public Byte[] WriteAudio(Byte[] data, PsStreamType streamType, Int64 pts, Byte streamId = 0xC0)
    {
        if (data == null || data.Length == 0) return [];

        if (!_audioStreams.ContainsKey(streamId))
        {
            _audioStreams[streamId] = streamType;
            _needHeaders = true;
        }
        else
        {
            _audioStreams[streamId] = streamType;
        }

        using var ms = new MemoryStream(data.Length + 512);
        WriteHeadersIfNeeded(ms, pts, false);
        WritePes(ms, streamId, data, pts, -1);
        return ms.ToArray();
    }

    /// <summary>写入程序结束码</summary>
    /// <returns>PS 结束码</returns>
    public Byte[] WriteProgramEnd() => [0x00, 0x00, 0x01, 0xB9];

    #region 辅助

    private void WriteHeadersIfNeeded(Stream stream, Int64 pts, Boolean isKeyFrame)
    {
        if (!_needHeaders && (!isKeyFrame || pts - _lastPsmPts < 90000)) return;

        WritePackHeader(stream);
        WriteSystemHeader(stream);
        WriteProgramStreamMap(stream);

        _needHeaders = false;
        if (isKeyFrame) _lastPsmPts = pts;
    }

    private static void WritePackHeader(Stream stream)
    {
        // MPEG-2 Pack Header，SCR=0，program_mux_rate 使用常见值
        stream.Write([0x00, 0x00, 0x01, 0xBA, 0x44, 0x00, 0x04, 0x00, 0x04, 0x01, 0x01, 0x89, 0xC3, 0xF8], 0, 14);
    }

    private static void WriteSystemHeader(Stream stream)
    {
        // 最小 System Header：rate_bound/audio_bound/video_bound 等字段置零
        stream.Write([0x00, 0x00, 0x01, 0xBB, 0x00, 0x06, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00], 0, 12);
    }

    private void WriteProgramStreamMap(Stream stream)
    {
        var entries = 1 + _audioStreams.Count;
        var psmLength = 10 + entries * 4;

        var buffer = new Byte[6 + psmLength];
        buffer[0] = 0x00;
        buffer[1] = 0x00;
        buffer[2] = 0x01;
        buffer[3] = 0xBC;
        buffer[4] = (Byte)(psmLength >> 8);
        buffer[5] = (Byte)(psmLength & 0xFF);
        buffer[6] = 0xE0; // current_next_indicator=1, version=0
        buffer[7] = 0xFF; // reserved + marker
        buffer[8] = 0x00; // program_stream_info_length
        buffer[9] = 0x00;

        var p = 10;
        var esLength = entries * 4;
        buffer[p++] = (Byte)(esLength >> 8);
        buffer[p++] = (Byte)(esLength & 0xFF);

        WriteElementaryStream(buffer, ref p, (Byte)_videoType, _videoStreamId);
        foreach (var item in _audioStreams)
            WriteElementaryStream(buffer, ref p, (Byte)item.Value, item.Key);

        var crc = Crc32Mpeg2(buffer.AsSpan(6, p - 6));
        buffer[p++] = (Byte)(crc >> 24);
        buffer[p++] = (Byte)(crc >> 16);
        buffer[p++] = (Byte)(crc >> 8);
        buffer[p++] = (Byte)crc;

        stream.Write(buffer, 0, buffer.Length);
    }

    private static UInt32 Crc32Mpeg2(ReadOnlySpan<Byte> data)
    {
        var crc = 0xFFFFFFFFU;
        foreach (var item in data)
        {
            crc ^= (UInt32)item << 24;
            for (var i = 0; i < 8; i++)
            {
                if ((crc & 0x80000000) != 0)
                    crc = (crc << 1) ^ 0x04C11DB7;
                else
                    crc <<= 1;
            }
        }
        return crc;
    }

    private static void WriteElementaryStream(Byte[] buffer, ref Int32 offset, Byte streamType, Byte streamId)
    {
        buffer[offset++] = streamType;
        buffer[offset++] = streamId;
        buffer[offset++] = 0x00;
        buffer[offset++] = 0x00;
    }

    private static void WritePes(Stream stream, Byte streamId, ReadOnlySpan<Byte> payload, Int64 pts, Int64 dts)
    {
        var hasPts = pts >= 0;
        var hasDts = dts >= 0 && dts != pts;
        var headerLength = hasDts ? 10 : hasPts ? 5 : 0;
        var packetLength = 3 + headerLength + payload.Length;

        Span<Byte> header = stackalloc Byte[9];
        header[0] = 0x00;
        header[1] = 0x00;
        header[2] = 0x01;
        header[3] = streamId;
        header[4] = (Byte)(packetLength >> 8);
        header[5] = (Byte)(packetLength & 0xFF);
        header[6] = 0x80; // marker '10'
        header[7] = (Byte)((hasDts ? 0xC0 : hasPts ? 0x80 : 0x00));
        header[8] = (Byte)headerLength;
        Write(stream, header[..9]);

        if (hasPts)
        {
            Span<Byte> ptsBuffer = stackalloc Byte[5];
            WriteTimestamp(ptsBuffer, hasDts ? 3 : 2, pts);
            Write(stream, ptsBuffer);
        }
        if (hasDts)
        {
            Span<Byte> dtsBuffer = stackalloc Byte[5];
            WriteTimestamp(dtsBuffer, 1, dts);
            Write(stream, dtsBuffer);
        }

        Write(stream, payload);
    }

    private static void Write(Stream stream, ReadOnlySpan<Byte> data)
    {
#if NETSTANDARD2_0 || NETFRAMEWORK
        var buffer = data.ToArray();
        stream.Write(buffer, 0, buffer.Length);
#else
        stream.Write(data);
#endif
    }

    private static void WriteTimestamp(Span<Byte> buffer, Int32 prefix, Int64 timestamp)
    {
        var value = timestamp & 0x1FFFFFFFF;
        buffer[0] = (Byte)((prefix << 4) | (Int32)((value >> 29) & 0x0E) | 0x01);
        buffer[1] = (Byte)((value >> 22) & 0xFF);
        buffer[2] = (Byte)(((value >> 14) & 0xFE) | 0x01);
        buffer[3] = (Byte)((value >> 7) & 0xFF);
        buffer[4] = (Byte)(((value << 1) & 0xFE) | 0x01);
    }

    #endregion
}

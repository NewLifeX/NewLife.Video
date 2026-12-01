using NewLife;
using NewLife.Data;
using NewLife.Video.Containers;
using System.Buffers;

namespace NewLife.Video.Ts;

/// <summary>MPEG-TS 容器写入器。将 H.264/H.265 视频与 AAC 音频封装为标准 TS 流</summary>
/// <remarks>
/// 生成标准 188 字节 TS 包，包含 PAT/PMT 节目表、PES 打包、PCR 时钟与自适应域填充。
/// 视频 stream_type：H.264=0x1B、H.265=0x24；音频 stream_type：ADTS AAC=0x0F。
/// 音频帧在写入前自动添加 7 字节 ADTS 头。PMT 在音频轨新增后会以新版本号重发。
/// </remarks>
public class TsWriter : IVideoContainerWriter
{
    private readonly FileStream _stream;
    private Int32 _videoContinuity;
    private Int32 _audioContinuity;
    private readonly Int32 _videoPid = 0x100;
    private readonly Int32 _audioPid = 0x101;
    private Int32 _width;
    private Int32 _height;
    private VideoTypes _codecType;
    private Double _frameRate;
    private Int32 _frameCount;
    private Boolean _headerWritten;
    private Int64 _lastPcrPts;
    private Int32 _pmtVersion;

    private Boolean _hasAudio;
    private Int32 _sampleRate;
    private Int32 _channels;
    private Int32 _audioFrameCount;

    /// <summary>PCR 发送间隔（TS 时钟 90kHz 单位，约 100ms）</summary>
    private const Int64 PcrInterval = 9000; // 90kHz * 0.1s

    /// <summary>创建 TS 写入器</summary>
    /// <param name="filePath">输出文件路径</param>
    public TsWriter(String filePath)
    {
        _stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
    }

    /// <summary>是否已包含音频轨</summary>
    public Boolean HasAudio => _hasAudio;

    /// <summary>写入视频元数据</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <param name="codecType">视频编码类型</param>
    /// <param name="frameRate">帧率</param>
    public void WriteMetadata(Int32 width, Int32 height, VideoTypes codecType, Double frameRate)
    {
        _width = width;
        _height = height;
        _codecType = codecType;
        _frameRate = frameRate > 0 ? frameRate : 25.0;
        if (!_headerWritten) WritePatPmt();
    }

    /// <summary>写入音频轨元数据（AAC/ADTS）。建议在写入首帧之前调用</summary>
    /// <param name="sampleRate">采样率</param>
    /// <param name="channels">声道数</param>
    public void WriteAudioMetadata(Int32 sampleRate, Int32 channels)
    {
        _sampleRate = sampleRate;
        _channels = channels;
        _hasAudio = true;

        // 音频轨晚于首帧到达时，PMT 需以新版本重发
        if (_headerWritten)
        {
            _pmtVersion = (_pmtVersion + 1) & 0x1F;
            WritePmt();
        }
    }

    /// <summary>写入视频帧</summary>
    /// <param name="packet">编码数据包（Annex-B 裸流）</param>
    public void WriteFrame(VPacket packet)
    {
        if (packet?.Data == null) return;
        if (!_headerWritten) WritePatPmt();

        // TryGetArray 零拷贝：底层 ArrayPacket 且 offset=0 时直接复用
        if (!packet.Data.TryGetArray(out var seg) || seg.Offset != 0 || seg.Count != seg.Array.Length)
            seg = new ArraySegment<Byte>(packet.Data.ToArray());

        var pts = (Int64)(_frameCount * 90000.0 / _frameRate);
        var body = new Byte[seg.Count];
        Array.Copy(seg.Array!, seg.Offset, body, 0, seg.Count);

        WritePes(_videoPid, 0xE0, body, pts, true);

        _frameCount++;
    }

    /// <summary>写入 AAC 音频帧（裸帧会自动添加 ADTS 头）</summary>
    /// <param name="packet">音频数据包；PTS 单位为毫秒</param>
    public void WriteAudioFrame(VPacket packet)
    {
        if (packet?.Data == null) return;
        if (!_hasAudio) throw new InvalidOperationException(L.T("Audio metadata must be written before audio frames."));
        if (!_headerWritten) WritePatPmt();

        var data = packet.Data.ToArray();
        if (data.Length == 0) return;

        // 已是 ADTS 帧则直接使用，否则补 ADTS 头
        var payload = IsAdts(data) ? data : AddAdtsHeader(data);
        var pts = (Int64)(packet.PTS > 0 ? packet.PTS * 90 : _audioFrameCount * 1024 * 90000L / Math.Max(1, _sampleRate));

        WritePes(_audioPid, 0xC0, payload, pts, false);

        _audioFrameCount++;
    }

    /// <summary>刷新缓冲区</summary>
    public void Flush() => _stream.Flush();

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Flush();
        _stream?.Dispose();
    }

    private Boolean _disposed;

    #region PES 与 TS 包

    /// <summary>把 PES 数据切分为 188 字节 TS 包写入流</summary>
    /// <param name="pid">PID</param>
    /// <param name="streamId">PES stream_id</param>
    /// <param name="payload">PES 负载</param>
    /// <param name="pts">90kHz 时间戳</param>
    /// <param name="withPcr">是否携带 PCR（仅视频轨）</param>
    private void WritePes(Int32 pid, Byte streamId, Byte[] payload, Int64 pts, Boolean withPcr)
    {
        var pesHeader = BuildPesHeader(streamId, payload.Length, pts);
        var fullData = new Byte[pesHeader.Length + payload.Length];
        Array.Copy(pesHeader, 0, fullData, 0, pesHeader.Length);
        Array.Copy(payload, 0, fullData, pesHeader.Length, payload.Length);

        var offset = 0;
        var payloadStart = true;

        while (offset < fullData.Length)
        {
            var tsPacket = ArrayPool<Byte>.Shared.Rent(188);
            try
            {
                Array.Clear(tsPacket, 0, 188);
                tsPacket[0] = 0x47; // sync byte

                tsPacket[1] = (Byte)(payloadStart ? 0x40 : 0x00); // PUSI
                tsPacket[1] |= (Byte)((pid >> 8) & 0x1F);
                tsPacket[2] = (Byte)(pid & 0xFF);

                var needPcr = withPcr && pts - _lastPcrPts >= PcrInterval;
                var remainingSpace = 184; // TS 包有效载荷区
                var hasAdaptation = false;

                if (needPcr)
                {
                    hasAdaptation = true;
                    remainingSpace -= 8; // PCR 占 8 字节（含自适应域长度和标志）
                    _lastPcrPts = pts;
                }

                var payloadLen = Math.Min(remainingSpace, fullData.Length - offset);
                if (payloadLen < remainingSpace)
                    hasAdaptation = true;

                var cc = pid == _audioPid ? _audioContinuity : _videoContinuity;
                tsPacket[3] = (Byte)((cc & 0x0F) | (hasAdaptation ? 0x30 : 0x10));
                cc = (cc + 1) & 0x0F;
                if (pid == _audioPid) _audioContinuity = cc; else _videoContinuity = cc;

                var tsOffset = 4;
                var adaptationLenPos = tsOffset;

                if (hasAdaptation)
                {
                    var adaptationLen = 0;

                    if (needPcr)
                    {
                        adaptationLen = 7; // 1(flags) + 6(PCR)
                        tsPacket[tsOffset++] = (Byte)adaptationLen;
                        tsPacket[tsOffset++] = 0x10; // PCR_flag
                        var pcrBase = pts;
                        const UInt32 pcrExt = 0;
                        tsPacket[tsOffset++] = (Byte)(pcrBase >> 25);
                        tsPacket[tsOffset++] = (Byte)(pcrBase >> 17);
                        tsPacket[tsOffset++] = (Byte)(pcrBase >> 9);
                        tsPacket[tsOffset++] = (Byte)(pcrBase >> 1);
                        tsPacket[tsOffset++] = (Byte)(((pcrBase & 1) << 7) | 0x7E | (Byte)(pcrExt >> 8));
                        tsPacket[tsOffset++] = (Byte)(pcrExt & 0xFF);
                    }

                    if (payloadLen < remainingSpace)
                    {
                        if (needPcr)
                        {
                            var stuffLen = remainingSpace - payloadLen;
                            if (stuffLen > 0)
                            {
                                tsPacket[adaptationLenPos] = (Byte)(adaptationLen + stuffLen);
                                for (var i = 0; i < stuffLen && tsOffset < 188; i++)
                                    tsPacket[tsOffset++] = 0xFF;
                            }
                        }
                        else
                        {
                            var stuffLen = remainingSpace - payloadLen - 1;
                            if (stuffLen > 0)
                            {
                                tsPacket[tsOffset++] = (Byte)stuffLen;
                                for (var i = 0; i < stuffLen && tsOffset < 188; i++)
                                    tsPacket[tsOffset++] = 0xFF;
                            }
                        }
                    }
                    else if (!needPcr)
                    {
                        tsPacket[adaptationLenPos] = 0;
                        tsOffset = adaptationLenPos + 1;
                    }
                }

                Array.Copy(fullData, offset, tsPacket, tsOffset, payloadLen);
                _stream.Write(tsPacket, 0, 188);

                offset += payloadLen;
                payloadStart = false;
            }
            finally
            {
                ArrayPool<Byte>.Shared.Return(tsPacket);
            }
        }
    }

    private void WritePatPmt()
    {
        var pat = BuildTsPacket(0, 0, BuildPatSection());
        _stream.Write(pat, 0, 188);

        WritePmt();
        _headerWritten = true;
    }

    private void WritePmt()
    {
        var streamType = _codecType == VideoTypes.H265 ? (Byte)0x24 : (Byte)0x1B;
        var pmt = BuildTsPacket(_videoPid, 0, BuildPmtSection(streamType, (Byte)(_videoPid >> 8), (Byte)(_videoPid & 0xFF)));
        _stream.Write(pmt, 0, 188);
    }

    private static Byte[] BuildTsPacket(Int32 pid, Int32 continuityCounter, Byte[] section)
    {
        var packet = new Byte[188];
        packet[0] = 0x47;
        packet[1] = (Byte)(0x40 | ((pid >> 8) & 0x1F));
        packet[2] = (Byte)(pid & 0xFF);
        packet[3] = (Byte)(0x10 | (continuityCounter & 0x0F));
        packet[4] = 0x00; // pointer_field

        var copyLen = Math.Min(section.Length, 183);
        Array.Copy(section, 0, packet, 5, copyLen);

        for (var i = 5 + copyLen; i < 188; i++)
            packet[i] = 0xFF;

        return packet;
    }

    private static Byte[] BuildPatSection()
    {
        var section = new Byte[20];
        section[0] = 0x00; // table_id = PAT
        section[1] = 0xB0; // section_syntax_indicator + reserved
        section[2] = 13;   // section_length hi
        section[3] = 0x00; // transport_stream_id hi
        section[4] = 0x01; // transport_stream_id lo
        section[5] = 0xC1; // version + current_next_indicator
        section[6] = 0x00; // section_number
        section[7] = 0x00; // last_section_number
        section[8] = 0x00; // program_number hi
        section[9] = 0x01; // program_number lo
        section[10] = 0xE1; // program_map_PID hi
        section[11] = 0x00; // program_map_PID lo
        section[12] = 0; section[13] = 0; section[14] = 0; section[15] = 0; // CRC 占位
        return section;
    }

    /// <summary>构建 PMT 段，按需包含音频 ES 项</summary>
    private Byte[] BuildPmtSection(Byte streamType, Byte videoPidHi, Byte videoPidLo)
    {
        var esCount = _hasAudio ? 2 : 1;
        var sectionLength = 9 + esCount * 5 + 4; // 头(9) + ES 项 + CRC(4)
        var section = new Byte[3 + sectionLength];

        section[0] = 0x02; // table_id = PMT
        section[1] = 0xB0;
        section[2] = (Byte)(sectionLength & 0xFF);
        section[3] = 0x00; // program_number hi
        section[4] = 0x01; // program_number lo
        section[5] = (Byte)(0xC1 | ((_pmtVersion & 0x1F) << 1)); // version + current_next
        section[6] = 0x00; // section_number
        section[7] = 0x00; // last_section_number
        section[8] = (Byte)(0xE0 | videoPidHi); // PCR_PID
        section[9] = videoPidLo;
        section[10] = 0xF0; // program_info_length hi
        section[11] = 0x00; // program_info_length lo

        var idx = 12;
        section[idx++] = streamType;                // 视频 stream_type
        section[idx++] = (Byte)(0xE0 | videoPidHi); // elementary_PID
        section[idx++] = videoPidLo;
        section[idx++] = 0xF0;                      // ES_info_length
        section[idx++] = 0x00;

        if (_hasAudio)
        {
            section[idx++] = 0x0F;                    // ADTS AAC
            section[idx++] = (Byte)(0xE0 | (_audioPid >> 8));
            section[idx++] = (Byte)(_audioPid & 0xFF);
            section[idx++] = 0xF0;
            section[idx++] = 0x00;
        }

        // CRC 占位（idx 处起 4 字节）
        return section;
    }

    /// <summary>构建 PES 包头（含 PTS）</summary>
    private static Byte[] BuildPesHeader(Byte streamId, Int32 dataLen, Int64 pts)
    {
        // PES start_code(3) + stream_id(1) + PES_packet_length(2) + flags(3) + PTS(5) = 14
        var header = new Byte[14];
        header[0] = 0x00;
        header[1] = 0x00;
        header[2] = 0x01;
        header[3] = streamId;

        // 音频 PES 长度可确定（14 + 负载），视频用 0 表示未指定
        if (streamId == 0xC0 && dataLen + 8 <= 0xFFFF)
        {
            header[4] = (Byte)(((dataLen + 8) >> 8) & 0xFF);
            header[5] = (Byte)((dataLen + 8) & 0xFF);
        }

        header[6] = 0x80; // '10' + PTS only
        header[7] = 0x80;
        header[8] = 0x05; // PES_header_data_length = 5

        header[9] = (Byte)(0x21 | ((pts >> 29) & 0x0E) | ((pts >> 28) & 0x01));
        header[10] = (Byte)((pts >> 20) & 0xFF);
        header[11] = (Byte)(0x01 | ((pts >> 13) & 0xFE));
        header[12] = (Byte)((pts >> 5) & 0xFF);
        header[13] = (Byte)(0x01 | ((pts << 1) & 0xFE));

        return header;
    }

    #endregion

    #region ADTS

    /// <summary>判断数据是否已带 ADTS 头</summary>
    private static Boolean IsAdts(Byte[] data) => data.Length >= 2 && data[0] == 0xFF && (data[1] & 0xF0) == 0xF0;

    /// <summary>为裸 AAC 帧添加 7 字节 ADTS 头（无 CRC）</summary>
    private Byte[] AddAdtsHeader(Byte[] frame)
    {
        var header = new Byte[7];
        var profile = 1; // AAC-LC (profile - 1)
        var freqIndex = FMp4.Mp4Writer.GetSampleRateIndex(_sampleRate);
        var channels = _channels is > 0 and <= 7 ? _channels : 2;
        var frameLength = frame.Length + 7;

        header[0] = 0xFF;
        header[1] = 0xF1; // MPEG-4, layer 0, no CRC
        header[2] = (Byte)((profile << 6) | (freqIndex << 2) | ((channels >> 2) & 0x01));
        header[3] = (Byte)(((channels & 0x03) << 6) | ((frameLength >> 11) & 0x03));
        header[4] = (Byte)((frameLength >> 3) & 0xFF);
        header[5] = (Byte)(((frameLength & 0x07) << 5) | 0x1F);
        header[6] = 0xFC; // buffer fullness = 0x7FF

        var result = new Byte[frameLength];
        Array.Copy(header, 0, result, 0, 7);
        Array.Copy(frame, 0, result, 7, frame.Length);
        return result;
    }

    #endregion
}

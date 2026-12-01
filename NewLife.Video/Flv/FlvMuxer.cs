using NewLife.Buffers;
using NewLife.Video.Flv;
using NewLife.Video.Flv.Enums;
using NewLife.Video.Flv.MessagePack;
using NewLife.Video.Flv.Metadata;

namespace NewLife.Video.Flv;

/// <summary>FLV 流式封装器。把 Annex B 视频帧和音频帧写入任意输出流</summary>
/// <remarks>
/// 视频载荷按 FLV/AVC 规范转换为 4 字节长度前缀的 AVCC 格式，并自动写入
/// AVC/HEVC 序列头与 onMetaData。适用于文件录制、HTTP-FLV 与 WebSocket-FLV。
/// </remarks>
public class FlvMuxer : IDisposable
{
    private readonly Stream _stream;
    private readonly Boolean _leaveOpen;

    private Boolean _headerWritten;
    private Boolean _metadataWritten;
    private Boolean _sequenceHeaderWritten;
    private Boolean _disposed;

    private Int32 _width;
    private Int32 _height;
    private VideoTypes _codecType;
    private Double _frameRate = 25;
    private Boolean _hasAudio;

    private Int32 _sampleRate = 44100;
    private Int32 _channels = 2;
    private Int32 _sampleBits = 16;

    // 复用缓冲：Tag 头（11 字节 FLV 头 + 最多 5 字节扩展头）与 AVCC 负载，避免每帧分配
    private readonly Byte[] _tagBuffer = new Byte[16];
    private Byte[] _avccBuffer = [];

    /// <summary>创建 FLV 流式封装器</summary>
    /// <param name="stream">输出流</param>
    /// <param name="leaveOpen">释放时是否保留输出流</param>
    public FlvMuxer(Stream stream, Boolean leaveOpen = false)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _leaveOpen = leaveOpen;
    }

    /// <summary>编码类型</summary>
    public VideoTypes CodecType => _codecType;

    /// <summary>是否已写入 FLV 头</summary>
    public Boolean HeaderWritten => _headerWritten;

    /// <summary>是否已写入视频序列头</summary>
    public Boolean SequenceHeaderWritten => _sequenceHeaderWritten;

    /// <summary>写入 FLV 头与 onMetaData</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <param name="codecType">视频编码类型</param>
    /// <param name="frameRate">帧率</param>
    /// <param name="hasAudio">是否包含音频</param>
    public void WriteHeader(Int32 width, Int32 height, VideoTypes codecType, Double frameRate, Boolean hasAudio = false)
    {
        if (_headerWritten) return;

        _width = width;
        _height = height;
        _codecType = codecType;
        _frameRate = frameRate > 0 ? frameRate : 25;
        _hasAudio = hasAudio;

        WriteFlvHeader();
        WriteScriptTag();
        _headerWritten = true;
    }

    /// <summary>写入视频解码器配置（序列头）</summary>
    /// <param name="config">解码器配置</param>
    public void WriteVideoConfig(VideoCodecConfig config)
    {
        if (config == null || !config.IsValid || _sequenceHeaderWritten) return;

        if (!_headerWritten)
            WriteHeader(config.Width, config.Height, config.CodecType, _frameRate, _hasAudio);

        _codecType = config.CodecType;
        Span<Byte> prefix = stackalloc Byte[4];
        prefix[0] = 0; // AVCPacketType / HEVCPacketType = sequence header
        WriteVideoTag(prefix, config.DecoderConfiguration, config.DecoderConfiguration.Length, 0, true);
        _sequenceHeaderWritten = true;
    }

    /// <summary>写入一帧 Annex B 视频数据</summary>
    /// <param name="packet">视频数据包</param>
    /// <param name="config">解码器配置；为 null 时从关键帧自动解析</param>
    public void WriteVideo(VPacket packet, VideoCodecConfig config = null)
    {
        if (packet?.Data == null) return;

        var data = packet.Data.GetSpan();
        if (data.Length == 0) return;

        if (!_headerWritten)
        {
            var width = config?.Width ?? 0;
            var height = config?.Height ?? 0;
            WriteHeader(width, height, packet.CodecType, _frameRate, _hasAudio);
        }

        if (!_sequenceHeaderWritten)
        {
            config ??= VideoCodecConfig.Parse(data, packet.CodecType);
            if (config != null) WriteVideoConfig(config);
        }

        var length = FillAvcc(data);
        var isKeyFrame = packet.IsKeyFrame || (_codecType == VideoTypes.H264 || _codecType == VideoTypes.H265
            ? VideoCodecConfig.ContainsKeyFrame(data, _codecType)
            : false);

        var compositionTime = (Int32)Math.Max(0, Math.Min(0xFFFFFF, packet.PTS - packet.DTS));
        Span<Byte> prefix = stackalloc Byte[4];
        prefix[0] = 1; // AVCPacketType / HEVCPacketType = NALU
        prefix[1] = (Byte)((compositionTime >> 16) & 0xFF);
        prefix[2] = (Byte)((compositionTime >> 8) & 0xFF);
        prefix[3] = (Byte)(compositionTime & 0xFF);

        WriteVideoTag(prefix, _avccBuffer, length, packet.PTS, isKeyFrame);
    }

    /// <summary>写入音频元数据</summary>
    /// <param name="sampleRate">采样率</param>
    /// <param name="channels">声道数</param>
    /// <param name="sampleBits">采样位深</param>
    public void WriteAudioMetadata(Int32 sampleRate = 44100, Int32 channels = 2, Int32 sampleBits = 16)
    {
        _sampleRate = sampleRate;
        _channels = channels;
        _sampleBits = sampleBits;
        _hasAudio = true;
    }

    /// <summary>写入一帧音频数据</summary>
    /// <param name="data">音频裸帧（AAC 裸帧或 G.711 数据）</param>
    /// <param name="pts">显示时间戳（毫秒）</param>
    /// <param name="isSequenceHeader">是否为 AAC AudioSpecificConfig</param>
    /// <param name="format">音频格式</param>
    public void WriteAudio(Byte[] data, Int64 pts, Boolean isSequenceHeader = false, FlvAudioFormat format = FlvAudioFormat.Aac)
    {
        if (data == null || data.Length == 0) return;

        if (!_headerWritten) WriteHeader(_width, _height, _codecType, _frameRate, hasAudio: true);

        var rateIndex = _sampleRate switch
        {
            5500 => 0,
            11025 => 1,
            22050 => 2,
            _ => 3,
        };
        var soundFormat = format switch
        {
            FlvAudioFormat.G711A => 7,
            FlvAudioFormat.G711U => 8,
            _ => 10,
        };
        var sampleBit = _sampleBits >= 16 ? 1 : 0;
        var channel = _channels >= 2 ? 1 : 0;
        var audioHeader = (Byte)((soundFormat << 4) | (rateIndex << 2) | (sampleBit << 1) | channel);

        // AAC 需要在音频头后追加 AACPacketType，直接写而不额外拼一帧缓冲
        Span<Byte> prefix = stackalloc Byte[2];
        prefix[0] = audioHeader;
        var prefixLength = 1;
        if (format == FlvAudioFormat.Aac)
        {
            prefix[1] = (Byte)(isSequenceHeader ? 0 : 1);
            prefixLength = 2;
        }

        WriteTag(8, prefix[..prefixLength], data, data.Length, pts);
    }

    /// <summary>刷新输出流</summary>
    public void Flush() => _stream.Flush();

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try { _stream.Flush(); } catch { }
        if (!_leaveOpen) _stream.Dispose();
    }

    #region 辅助

    private void WriteFlvHeader()
    {
        var flags = (Byte)(0x01 | (_hasAudio ? 0x04 : 0));
        var buffer = new Byte[13];
        SpanWriter writer = new(buffer) { IsLittleEndian = false };
        writer.WriteByte((Byte)'F');
        writer.WriteByte((Byte)'L');
        writer.WriteByte((Byte)'V');
        writer.WriteByte(1);
        writer.WriteByte(flags);
        writer.Write(9);
        writer.Write(0);
        _stream.Write(buffer, 0, buffer.Length);
    }

    private void WriteScriptTag()
    {
        if (_metadataWritten) return;

        var bufferSize = Math.Max(1024, _width * _height / 100);
        var buffer = FlvArrayPool.Rent(bufferSize);
        try
        {
            var msgWriter = new FlvMessagePackWriter(buffer);
            var metadata = new List<IAmf3Metadata>
            {
                new Amf3Metadata_Duration { Value = 0.0 },
                new Amf3Metadata_Width { Value = (Double)_width },
                new Amf3Metadata_Height { Value = (Double)_height },
                new Amf3Metadata_VideoCodecId { Value = (Double)GetVideoCodecId(_codecType) },
                new Amf3Metadata_VideoDataRate { Value = 0.0 },
                new Amf3Metadata_FrameRate { Value = _frameRate },
            };
            if (_hasAudio)
            {
                metadata.Add(new Amf3Metadata_AudioCodecId { Value = 10 });
                metadata.Add(new Amf3Metadata_AudioSampleRate { Value = (Double)_sampleRate });
                metadata.Add(new Amf3Metadata_AudioSampleSize { Value = (Double)_sampleBits });
                metadata.Add(new Amf3Metadata_AudioStereo { Value = _channels >= 2 ? 1.0 : 0.0 });
            }

            var flvTags = new FlvTags
            {
                Type = TagType.ScriptData,
                DataTagsData = new Amf3
                {
                    DataType = 0x08,
                    Amf3Metadatas = metadata,
                },
            };
            msgWriter.WriteFlvTag(flvTags);
            var tagData = msgWriter.FlushAndGetArray();

            _stream.Write(tagData, 0, tagData.Length);

            var prevTagSize = new Byte[4];
            SpanWriter writer = new(prevTagSize) { IsLittleEndian = false };
            writer.Write((UInt32)tagData.Length);
            _stream.Write(prevTagSize, 0, 4);

            _metadataWritten = true;
        }
        finally
        {
            FlvArrayPool.Return(buffer);
        }
    }

    private void WriteVideoTag(ReadOnlySpan<Byte> prefix, Byte[] payload, Int32 payloadLength, Int64 pts, Boolean isKeyFrame)
    {
        Span<Byte> videoHeader = stackalloc Byte[1 + prefix.Length];
        videoHeader[0] = (Byte)(((isKeyFrame ? 1 : 2) << 4) | GetVideoCodecId(_codecType));
        prefix.CopyTo(videoHeader[1..]);

        WriteTag(9, videoHeader, payload, payloadLength, pts);
    }

    /// <summary>写 FLV Tag。头部与扩展头复用实例缓冲，负载直接从源数组写出</summary>
    /// <param name="tagType">Tag 类型（8 音频 / 9 视频）</param>
    /// <param name="header">Tag 体前缀（扩展头）</param>
    /// <param name="payload">负载数组</param>
    /// <param name="payloadLength">负载有效长度</param>
    /// <param name="pts">时间戳（毫秒）</param>
    private void WriteTag(Byte tagType, ReadOnlySpan<Byte> header, Byte[] payload, Int32 payloadLength, Int64 pts)
    {
        var timestamp = (UInt32)Math.Max(0, pts);
        var size = header.Length + payloadLength;

        var buffer = _tagBuffer;
        buffer[0] = tagType;
        buffer[1] = (Byte)((size >> 16) & 0xFF);
        buffer[2] = (Byte)((size >> 8) & 0xFF);
        buffer[3] = (Byte)(size & 0xFF);
        buffer[4] = (Byte)((timestamp >> 16) & 0xFF);
        buffer[5] = (Byte)((timestamp >> 8) & 0xFF);
        buffer[6] = (Byte)(timestamp & 0xFF);
        buffer[7] = (Byte)((timestamp >> 24) & 0xFF);
        buffer[8] = 0;
        buffer[9] = 0;
        buffer[10] = 0;
        header.CopyTo(buffer.AsSpan(11));

        _stream.Write(buffer, 0, 11 + header.Length);
        if (payloadLength > 0) _stream.Write(payload, 0, payloadLength);

        var total = (UInt32)(11 + size);
        buffer[0] = (Byte)(total >> 24);
        buffer[1] = (Byte)(total >> 16);
        buffer[2] = (Byte)(total >> 8);
        buffer[3] = (Byte)total;
        _stream.Write(buffer, 0, 4);
    }

    private static Byte GetVideoCodecId(VideoTypes codecType) => codecType == VideoTypes.H265 ? (Byte)12 : (Byte)7;

    /// <summary>把 Annex B 填入复用的 AVCC 缓冲，返回有效长度；已经是 AVCC 时直接拷贝</summary>
    /// <param name="data">Annex B 或 AVCC 数据</param>
    /// <returns>AVCC 有效长度</returns>
    private Int32 FillAvcc(ReadOnlySpan<Byte> data)
    {
        if (!HasStartCode(data))
        {
            EnsureAvccCapacity(data.Length);
            data.CopyTo(_avccBuffer);
            return data.Length;
        }

        // 两遍扫描：Annex B 的起始码与 AVCC 的长度前缀同为 4 字节，总长可先算出后一次分配
        var total = 0;
        var count = 0;
        var offset = 0;
        while (VideoCodecConfig.TryReadNalUnit(data, ref offset, out var nal))
        {
            if (nal.Length == 0) continue;

            total += 4 + nal.Length;
            count++;
        }
        if (count == 0) return 0;

        EnsureAvccCapacity(total);

        var buffer = _avccBuffer;
        var pos = 0;
        offset = 0;
        while (VideoCodecConfig.TryReadNalUnit(data, ref offset, out var nal))
        {
            if (nal.Length == 0) continue;

            buffer[pos] = (Byte)(nal.Length >> 24);
            buffer[pos + 1] = (Byte)(nal.Length >> 16);
            buffer[pos + 2] = (Byte)(nal.Length >> 8);
            buffer[pos + 3] = (Byte)nal.Length;
            nal.CopyTo(buffer.AsSpan(pos + 4));
            pos += 4 + nal.Length;
        }
        return pos;
    }

    private void EnsureAvccCapacity(Int32 length)
    {
        if (_avccBuffer.Length >= length) return;

        var size = Math.Max(length, _avccBuffer.Length * 2);
        if (size < 1024) size = 1024;
        _avccBuffer = new Byte[size];
    }

    private static Boolean HasStartCode(ReadOnlySpan<Byte> data)
    {
        for (var i = 0; i + 3 < data.Length; i++)
        {
            if (data[i] == 0 && data[i + 1] == 0 &&
                (data[i + 2] == 1 || (data[i + 2] == 0 && data[i + 3] == 1)))
                return true;
        }
        return false;
    }

    #endregion
}

/// <summary>FLV 音频格式</summary>
public enum FlvAudioFormat
{
    /// <summary>AAC</summary>
    Aac,

    /// <summary>G.711 A-law</summary>
    G711A,

    /// <summary>G.711 μ-law</summary>
    G711U,
}

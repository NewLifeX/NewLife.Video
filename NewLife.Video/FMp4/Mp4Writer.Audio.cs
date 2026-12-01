using NewLife;
using NewLife.Data;

namespace NewLife.Video.FMp4;

/// <summary>MP4 写入器音频轨与流式写入扩展</summary>
/// <remarks>
/// 音频轨采用 mp4a + esds（AAC-LC），样本为裸 AAC 帧（不含 ADTS 头），每帧固定 1024 采样。
/// 流式模式先生成 ftyp + mdat 边写边落盘，Dispose 时在文件尾部补写 moov；
/// 样本偏移在写入时即确定，因此 stco 直接写入绝对偏移。
/// </remarks>
public partial class Mp4Writer
{
    #region 音频轨

    private readonly List<Byte[]> _audioFrames = [];
    private readonly List<UInt32> _audioSizes = [];
    private readonly List<Int64> _audioSampleOffsets = [];
    private readonly List<Int64> _audioStcoPositions = [];
    private Int32 _audioSampleRate;
    private Int32 _audioChannels;
    private Byte[] _audioSpecificConfig;

    /// <summary>是否包含音频轨</summary>
    public Boolean HasAudioTrack => _audioSpecificConfig != null;

    /// <summary>音频采样率</summary>
    public Int32 AudioSampleRate => _audioSampleRate;

    /// <summary>音频声道数</summary>
    public Int32 AudioChannels => _audioChannels;

    /// <summary>音频帧数量</summary>
    public Int32 AudioFrameCount => _audioSizes.Count;

    /// <summary>写入音频轨元数据（AAC）。需在写入音频帧之前调用</summary>
    /// <param name="sampleRate">采样率（如 8000/16000/44100/48000）</param>
    /// <param name="channels">声道数（1=单声道，2=立体声）</param>
    /// <param name="audioSpecificConfig">AudioSpecificConfig；为空时按 AAC-LC 自动生成</param>
    /// <exception cref="ArgumentOutOfRangeException">采样率或声道数非法</exception>
    public void WriteAudioMetadata(Int32 sampleRate, Int32 channels, Byte[] audioSpecificConfig = null)
    {
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        if (channels <= 0) throw new ArgumentOutOfRangeException(nameof(channels));

        _audioSampleRate = sampleRate;
        _audioChannels = channels;
        _audioSpecificConfig = audioSpecificConfig is { Length: > 0 }
            ? audioSpecificConfig
            : BuildAacSpecificConfig(sampleRate, channels);
    }

    /// <summary>写入一个 AAC 音频帧（裸帧，不含 ADTS 头）</summary>
    /// <param name="packet">音频数据包；PTS 单位为毫秒</param>
    /// <exception cref="InvalidOperationException">未先调用 <see cref="WriteAudioMetadata"/></exception>
    public void WriteAudioFrame(VPacket packet)
    {
        if (packet?.Data == null) return;
        if (_audioSpecificConfig == null) throw new InvalidOperationException(L.T("Audio metadata must be written before audio frames."));

        var data = packet.Data.ToArray();
        if (data.Length == 0) return;

        _audioFrames.Add(data);
        _audioSizes.Add((UInt32)data.Length);

        if (_streaming) AppendStreamingSample(data, true);
    }

    private void WriteAudioTrak(FileStream fs)
    {
        B(fs, "trak");
        WriteAudioTkhd(fs);
        WriteAudioMdia(fs);
        E(fs);
    }

    private void WriteAudioTkhd(FileStream fs)
    {
        B(fs, "tkhd");
        U4(fs, 0x00000007); U4(fs, 0); U4(fs, 0);   // creation/modification/duration
        U4(fs, 2); U4(fs, 0);                        // track_id = 2
        U4(fs, AudioDurationMs());
        Z(fs, 8); U2(fs, 0); U2(fs, 0); U2(fs, 0); U2(fs, 0);
        Matrix(fs);
        U4(fs, 0); U4(fs, 0);                        // 音频轨宽高为 0
        E(fs);
    }

    private void WriteAudioMdia(FileStream fs)
    {
        B(fs, "mdia");

        // mdhd：时间刻度取采样率
        B(fs, "mdhd");
        U4(fs, 0); U4(fs, 0); U4(fs, 0);
        U4(fs, (UInt32)_audioSampleRate);
        U4(fs, AudioDurationTs());
        U2(fs, 0x55C4); U2(fs, 0);
        E(fs);

        // hdlr：sound（version/flags + pre_defined + handler_type + reserved + name）
        B(fs, "hdlr");
        U4(fs, 0); U4(fs, 0); A(fs, "soun"); Z(fs, 12);
        A(fs, "SoundHandler"); fs.WriteByte(0);
        E(fs);

        // minf
        B(fs, "minf");
        B(fs, "smhd"); U4(fs, 0); U2(fs, 0); U2(fs, 0); E(fs);
        B(fs, "dinf");
        B(fs, "dref"); U4(fs, 0); U4(fs, 1);
        U4(fs, 12); A(fs, "url "); U4(fs, 1);
        E(fs); E(fs);

        WriteAudioStbl(fs);
        E(fs); // minf
        E(fs); // mdia
    }

    private void WriteAudioStbl(FileStream fs)
    {
        B(fs, "stbl");

        // stsd：mp4a + esds
        var esds = BuildEsds();
        var entrySize = 36 + 8 + esds.Length; // AudioSampleEntry(36) + esds header(8) + esds payload
        B(fs, "stsd"); U4(fs, 0); U4(fs, 1);
        U4(fs, (UInt32)entrySize);
        A(fs, "mp4a");
        Z(fs, 6); U2(fs, 1);                 // reserved + data_reference_index
        Z(fs, 8);                            // version/revision/vendor
        U2(fs, (UInt16)_audioChannels);
        U2(fs, 16);                          // samplesize
        U2(fs, 0); U2(fs, 0);                // pre_defined + reserved
        U4(fs, (UInt32)_audioSampleRate << 16);
        U4(fs, (UInt32)(8 + esds.Length));
        A(fs, "esds");
        fs.Write(esds, 0, esds.Length);
        E(fs); // stsd

        // stts：每帧 1024 采样
        B(fs, "stts"); U4(fs, 0); U4(fs, 1);
        U4(fs, (UInt32)_audioSizes.Count); U4(fs, 1024);
        E(fs);

        // stsz
        B(fs, "stsz"); U4(fs, 0); U4(fs, 0); U4(fs, (UInt32)_audioSizes.Count);
        foreach (var s in _audioSizes) U4(fs, s);
        E(fs);

        // stco
        _audioStcoPositions.Clear();
        B(fs, "stco"); U4(fs, 0); U4(fs, (UInt32)_audioSizes.Count);
        for (var i = 0; i < _audioSizes.Count; i++)
        {
            if (_streaming)
            {
                U4(fs, (UInt32)_audioSampleOffsets[i]);
            }
            else
            {
                _audioStcoPositions.Add(fs.Position);
                U4(fs, 0);
            }
        }
        E(fs);

        // stsc：单 chunk 顺序
        B(fs, "stsc"); U4(fs, 0); U4(fs, 1); U4(fs, 1); U4(fs, 1); U4(fs, 1);
        E(fs);

        E(fs); // stbl
    }

    private UInt32 AudioDurationMs() => _audioSampleRate <= 0 ? 0u : (UInt32)((Int64)_audioSizes.Count * 1024 * 1000 / _audioSampleRate);
    private UInt32 AudioDurationTs() => (UInt32)((Int64)_audioSizes.Count * 1024);

    /// <summary>构建 esds 盒负载（version/flags + ES_Descriptor）</summary>
    private Byte[] BuildEsds()
    {
        var asc = _audioSpecificConfig;

        // DecoderSpecificInfo (tag 0x05) + SLConfigDescriptor (tag 0x06)
        var dsiAndSl = new List<Byte> { 0x05, (Byte)asc.Length };
        dsiAndSl.AddRange(asc);
        dsiAndSl.AddRange([0x06, 0x01, 0x02]);

        // DecoderConfigDescriptor (tag 0x04)：13 字节固定头 + 子描述符
        var dcd = new List<Byte>
        {
            0x04, (Byte)(13 + dsiAndSl.Count),
            0x40,                   // objectTypeIndication = AAC
            0x15,                   // streamType=audio(5)<<2 | upStream=0 | reserved=1
            0x00, 0x00, 0x00,       // bufferSizeDB
            0x00, 0x02, 0x00, 0x00, // maxBitrate
            0x00, 0x02, 0x00, 0x00, // avgBitrate
        };
        dcd.AddRange(dsiAndSl);

        // ES_Descriptor (tag 0x03)：ES_ID(2) + flags(1) + 子描述符
        var es = new List<Byte>
        {
            0x03, (Byte)(3 + dcd.Count),
            0x00, 0x01, // ES_ID
            0x00,       // ES 标志位
        };
        es.AddRange(dcd);

        // esds 负载前置 4 字节 version + flags
        var result = new Byte[4 + es.Count];
        es.CopyTo(result, 4);
        return result;
    }

    /// <summary>按 AAC-LC 生成 AudioSpecificConfig（2 字节）</summary>
    /// <param name="sampleRate">采样率</param>
    /// <param name="channels">声道数</param>
    /// <returns>AudioSpecificConfig 字节</returns>
    public static Byte[] BuildAacSpecificConfig(Int32 sampleRate, Int32 channels)
    {
        var index = GetSampleRateIndex(sampleRate);
        const Int32 objectType = 2; // AAC-LC
        var channelConfig = channels is > 0 and <= 7 ? channels : 0;

        var b0 = (Byte)((objectType << 3) | ((index >> 1) & 0x07));
        var b1 = (Byte)(((index & 0x01) << 7) | ((channelConfig & 0x0F) << 3));
        return [b0, b1];
    }

    /// <summary>获取 AAC 采样率索引</summary>
    /// <param name="sampleRate">采样率</param>
    /// <returns>索引 0~12，未知采样率返回 15</returns>
    public static Int32 GetSampleRateIndex(Int32 sampleRate) => sampleRate switch
    {
        96000 => 0,
        88200 => 1,
        64000 => 2,
        48000 => 3,
        44100 => 4,
        32000 => 5,
        24000 => 6,
        22050 => 7,
        16000 => 8,
        12000 => 9,
        11025 => 10,
        8000 => 11,
        7350 => 12,
        _ => 15,
    };

    #endregion

    #region 流式写入

    private void StartStreaming()
    {
        _stream = new FileStream(_filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        WriteFtyp(_stream);

        // mdat 头：先占位大小，Dispose 时回填
        _mdatSizePos = _stream.Position;
        U4(_stream, 0);
        A(_stream, "mdat");
    }

    private void AppendStreamingSample(Byte[] sample, Boolean isAudio)
    {
        if (isAudio)
            _audioSampleOffsets.Add(_stream.Position);
        else
            _sampleOffsets.Add(_stream.Position);

        _stream.Write(sample, 0, sample.Length);
    }

    private void FinishStreaming()
    {
        if (_stream == null) return;

        // 回填 mdat 大小
        var end = _stream.Position;
        _stream.Seek(_mdatSizePos, SeekOrigin.Begin);
        U4(_stream, (UInt32)(end - _mdatSizePos));
        _stream.Seek(end, SeekOrigin.Begin);

        // 尾部补写 moov（样本偏移已确定）
        WriteMoov(_stream);
        _stream.Flush();
        _stream.Dispose();
        _stream = null;
    }

    #endregion
}

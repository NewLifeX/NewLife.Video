using NewLife.Video.Containers;
using System.Text;

namespace NewLife.Video.FMp4;

/// <summary>MP4 音频轨读取器。解析 moov→trak→stbl 下的 mp4a/esds 与样本表，输出裸 AAC 帧</summary>
/// <remarks>
/// 支持 <see cref="Mp4Writer"/> 生成的音轨（单 chunk 顺序样本），也兼容按 chunk 聚合的标准 MP4 音频轨。
/// 采样率与声道数来自 mp4a 样本描述，AudioSpecificConfig 来自 esds 的 DecoderSpecificInfo。
/// </remarks>
public class Mp4AudioReader : IAudioTrackReader
{
    private readonly FileStream _stream;
    private readonly AudioTrackInfo _info = new();
    private readonly List<Int64> _offsets = [];
    private readonly List<Int32> _sizes = [];
    private Int32 _timeScale;
    private Int32 _index;
    private Int64 _durationMs;
    private Boolean _disposed;

    /// <summary>音频轨信息</summary>
    public AudioTrackInfo AudioInfo => _info;

    /// <summary>音频帧总数；未找到音频轨时为 -1</summary>
    public Int64 TotalFrames => _offsets.Count > 0 ? _offsets.Count : (_sizes.Count > 0 ? _sizes.Count : -1);

    /// <summary>音频轨时长（毫秒）</summary>
    public Int64 Duration => _durationMs;

    /// <summary>打开 MP4 文件并解析音频轨</summary>
    /// <param name="filePath">MP4 文件路径</param>
    /// <exception cref="ArgumentNullException">路径为空</exception>
    /// <exception cref="FileNotFoundException">文件不存在</exception>
    public Mp4AudioReader(String filePath)
    {
        if (filePath == null) throw new ArgumentNullException(nameof(filePath));
        if (!File.Exists(filePath)) throw new FileNotFoundException(L.T("MP4 file not found: {0}.", filePath), filePath);

        _stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        ParseRoot();
    }

    /// <summary>读取下一个音频帧</summary>
    /// <returns>音频帧；无音频轨或到达末尾返回 null</returns>
    public AacFrame ReadAudioFrame()
    {
        if (_index >= _offsets.Count || _index >= _sizes.Count) return null;

        var offset = _offsets[_index];
        var size = _sizes[_index];
        if (size <= 0 || offset < 0 || offset + size > _stream.Length) { _index++; return null; }

        var data = new Byte[size];
        _stream.Seek(offset, SeekOrigin.Begin);
        _stream.ReadExactly(data, 0, size);

        var ts = _timeScale > 0 ? _index * 1024L * 1000 / _timeScale : _index * 1024L * 1000 / Math.Max(1, _info.SampleRate);
        _index++;

        return new AacFrame { Data = data, Timestamp = ts };
    }

    /// <summary>释放文件句柄</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stream?.Dispose();
    }

    #region 解析

    private void ParseRoot()
    {
        var end = _stream.Length;
        while (_stream.Position + 8 <= end)
        {
            var (size, type) = ReadBoxHeader();
            if (size < 8) break;

            var boxEnd = Math.Min(_stream.Position + size - 8, end);
            if (type == "moov") ParseMoov(boxEnd);

            _stream.Seek(boxEnd, SeekOrigin.Begin);
        }
    }

    private void ParseMoov(Int64 end)
    {
        while (_stream.Position + 8 <= end)
        {
            var (size, type) = ReadBoxHeader();
            if (size < 8) break;
            var boxEnd = Math.Min(_stream.Position + size - 8, end);

            if (type == "trak" && IsAudioTrak(boxEnd)) ParseAudioTrak(boxEnd);

            _stream.Seek(boxEnd, SeekOrigin.Begin);
        }
    }

    /// <summary>通过 hdlr 判定是否音频轨（soun）</summary>
    private Boolean IsAudioTrak(Int64 end)
    {
        var start = _stream.Position;
        try
        {
            while (_stream.Position + 8 <= end)
            {
                var (size, type) = ReadBoxHeader();
                if (size < 8) break;
                var boxEnd = Math.Min(_stream.Position + size - 8, end);

                if (type == "mdia")
                {
                    var mdiaStart = _stream.Position;
                    while (_stream.Position + 8 <= boxEnd)
                    {
                        var (msz, mtype) = ReadBoxHeader();
                        if (msz < 8) break;
                        var mEnd = Math.Min(_stream.Position + msz - 8, boxEnd);
                        if (mtype == "hdlr")
                        {
                            _stream.Seek(8, SeekOrigin.Current); // version/flags + pre_defined
                            var handler = ReadFourCc();
                            return handler == "soun";
                        }
                        _stream.Seek(mEnd, SeekOrigin.Begin);
                    }
                    _stream.Seek(mdiaStart, SeekOrigin.Begin);
                }

                _stream.Seek(boxEnd, SeekOrigin.Begin);
            }
        }
        finally
        {
            _stream.Seek(start, SeekOrigin.Begin);
        }
        return false;
    }

    private void ParseAudioTrak(Int64 end)
    {
        while (_stream.Position + 8 <= end)
        {
            var (size, type) = ReadBoxHeader();
            if (size < 8) break;
            var boxEnd = Math.Min(_stream.Position + size - 8, end);

            switch (type)
            {
                case "mdia": ParseAudioMdia(boxEnd); break;
                case "tkhd": ParseTkhd(boxEnd); break;
            }

            _stream.Seek(boxEnd, SeekOrigin.Begin);
        }

        BuildSampleOffsets();
    }

    private void ParseTkhd(Int64 end)
    {
        // 仅记录时长（version 0/1 的 duration 字段位置不同，这里跳过）
        _ = end;
    }

    private void ParseAudioMdia(Int64 end)
    {
        while (_stream.Position + 8 <= end)
        {
            var (size, type) = ReadBoxHeader();
            if (size < 8) break;
            var boxEnd = Math.Min(_stream.Position + size - 8, end);

            switch (type)
            {
                case "mdhd": ParseMdhd(); break;
                case "minf": ParseAudioMinf(boxEnd); break;
            }

            _stream.Seek(boxEnd, SeekOrigin.Begin);
        }
    }

    private void ParseMdhd()
    {
        var version = _stream.ReadByte();
        _stream.Seek(3, SeekOrigin.Current); // flags
        if (version == 1)
        {
            _stream.Seek(16, SeekOrigin.Current); // creation+modification
            _timeScale = (Int32)ReadU4();
            var durHigh = ReadU4();
            var durLow = ReadU4();
            var duration = ((Int64)durHigh << 32) | durLow;
            _durationMs = _timeScale > 0 ? duration * 1000 / _timeScale : 0;
        }
        else
        {
            _stream.Seek(8, SeekOrigin.Current);
            _timeScale = (Int32)ReadU4();
            var duration = (Int64)ReadU4();
            _durationMs = _timeScale > 0 ? duration * 1000 / _timeScale : 0;
        }
    }

    private void ParseAudioMinf(Int64 end)
    {
        while (_stream.Position + 8 <= end)
        {
            var (size, type) = ReadBoxHeader();
            if (size < 8) break;
            var boxEnd = Math.Min(_stream.Position + size - 8, end);

            if (type == "stbl") ParseAudioStbl(boxEnd);

            _stream.Seek(boxEnd, SeekOrigin.Begin);
        }
    }

    private void ParseAudioStbl(Int64 end)
    {
        while (_stream.Position + 8 <= end)
        {
            var (size, type) = ReadBoxHeader();
            if (size < 8) break;
            var boxEnd = Math.Min(_stream.Position + size - 8, end);

            switch (type)
            {
                case "stsd": ParseStsd(boxEnd); break;
                case "stsz": ParseStsz(); break;
                case "stco": ParseStco(); break;
                case "co64": ParseCo64(); break;
                case "stsc": ParseStsc(); break;
            }

            _stream.Seek(boxEnd, SeekOrigin.Begin);
        }
    }

    private void ParseStsd(Int64 end)
    {
        _stream.Seek(4, SeekOrigin.Current); // version/flags
        var count = ReadU4();
        if (count == 0) return;

        var entryStart = _stream.Position;
        var entrySize = ReadU4();
        var fourCc = ReadFourCc();
        if (fourCc != "mp4a") { _stream.Seek(end, SeekOrigin.Begin); return; }

        // AudioSampleEntry 基础 28 字节（含已读的 size+type 之外的 28 字节）
        _stream.Seek(6 + 2, SeekOrigin.Current);      // reserved(6) + data_ref_index(2)
        _stream.Seek(8, SeekOrigin.Current);          // version/revision/vendor
        _info.Channels = (Int32)ReadU2();
        _stream.Seek(2, SeekOrigin.Current);          // sampleSize
        _stream.Seek(4, SeekOrigin.Current);          // pre_defined + reserved
        var sampleRate = ReadU4() >> 16;
        _info.SampleRate = (Int32)sampleRate;
        _info.IsAac = true;

        // 子盒（esds），支持 version 1/2 的额外字段
        var entryEnd = Math.Min(entryStart + entrySize, end);
        while (_stream.Position + 8 <= entryEnd)
        {
            var (size, type) = ReadBoxHeader();
            if (size < 8) break;
            var boxEnd = Math.Min(_stream.Position + size - 8, entryEnd);
            if (type == "esds") ParseEsds(boxEnd);
            _stream.Seek(boxEnd, SeekOrigin.Begin);
        }
    }

    private void ParseEsds(Int64 end)
    {
        _stream.Seek(4, SeekOrigin.Current); // version/flags

        // ES_Descriptor
        if (!TryReadDescriptor(out var esTag, out var esLen, out var esEnd) || esTag != 0x03) return;
        _stream.Seek(2, SeekOrigin.Current); // ES_ID
        _stream.Seek(1, SeekOrigin.Current); // flags

        // DecoderConfigDescriptor
        if (!TryReadDescriptor(out var dcdTag, out var dcdLen, out var dcdEnd) || dcdTag != 0x04) return;
        _stream.Seek(13, SeekOrigin.Current); // objectType + streamType + bufferSize + bitrates

        // DecoderSpecificInfo
        if (!TryReadDescriptor(out var dsiTag, out var dsiLen, out _) || dsiTag != 0x05) return;
        var asc = new Byte[dsiLen];
        _stream.ReadExactly(asc, 0, dsiLen);
        _info.AudioSpecificConfig = asc;

        // 从 ASC 补齐采样率与声道（部分文件 mp4a 头字段为 0）
        if (_info.SampleRate == 0 && asc.Length >= 2)
        {
            var freqIndex = ((asc[0] & 0x07) << 1) | ((asc[1] >> 7) & 0x01);
            _info.SampleRate = SampleRateFromIndex(freqIndex);
        }
        if (_info.Channels == 0 && asc.Length >= 2)
            _info.Channels = (asc[1] >> 3) & 0x0F;

        _ = dcdLen;
        _ = dcdEnd;
        _ = esLen;
        _ = esEnd;
        _stream.Seek(end, SeekOrigin.Begin);
    }

    private Boolean TryReadDescriptor(out Byte tag, out Int32 length, out Int64 end)
    {
        tag = 0;
        length = 0;
        end = _stream.Position;

        var b = _stream.ReadByte();
        if (b < 0) return false;
        tag = (Byte)b;

        var value = 0;
        for (var i = 0; i < 4; i++)
        {
            var c = _stream.ReadByte();
            if (c < 0) return false;
            value = (value << 7) | (c & 0x7F);
            if ((c & 0x80) == 0) break;
        }
        length = value;
        end = _stream.Position + length;
        return true;
    }

    private void ParseStsz()
    {
        _stream.Seek(4, SeekOrigin.Current); // version/flags
        var sampleSize = (Int32)ReadU4();
        var count = (Int32)ReadU4();

        _sizes.Clear();
        if (sampleSize > 0)
        {
            for (var i = 0; i < count; i++) _sizes.Add(sampleSize);
        }
        else
        {
            for (var i = 0; i < count; i++) _sizes.Add((Int32)ReadU4());
        }
    }

    private void ParseStco()
    {
        _stream.Seek(4, SeekOrigin.Current);
        var count = (Int32)ReadU4();
        _chunkOffsets.Clear();
        for (var i = 0; i < count; i++) _chunkOffsets.Add((Int64)ReadU4());
    }

    private void ParseCo64()
    {
        _stream.Seek(4, SeekOrigin.Current);
        var count = (Int32)ReadU4();
        _chunkOffsets.Clear();
        for (var i = 0; i < count; i++)
        {
            var hi = ReadU4();
            var lo = ReadU4();
            _chunkOffsets.Add(((Int64)hi << 32) | lo);
        }
    }

    private void ParseStsc()
    {
        _stream.Seek(4, SeekOrigin.Current);
        var count = (Int32)ReadU4();
        _stscEntries.Clear();
        for (var i = 0; i < count; i++)
        {
            var firstChunk = (Int32)ReadU4();
            var samplesPerChunk = (Int32)ReadU4();
            _ = ReadU4(); // sample_description_index
            _stscEntries.Add((firstChunk, samplesPerChunk));
        }
    }

    private readonly List<Int64> _chunkOffsets = [];
    private readonly List<(Int32 FirstChunk, Int32 SamplesPerChunk)> _stscEntries = [];

    /// <summary>由 stsc + stco + stsz 展开每个样本的绝对偏移</summary>
    private void BuildSampleOffsets()
    {
        _offsets.Clear();
        if (_chunkOffsets.Count == 0 || _sizes.Count == 0) return;

        if (_stscEntries.Count == 0)
        {
            // 无 stsc 时按「每 chunk 一个样本」退化处理
            for (var i = 0; i < Math.Min(_chunkOffsets.Count, _sizes.Count); i++) _offsets.Add(_chunkOffsets[i]);
            return;
        }

        var sample = 0;
        for (var chunk = 1; chunk <= _chunkOffsets.Count && sample < _sizes.Count; chunk++)
        {
            var perChunk = SamplesPerChunk(chunk);
            var offset = _chunkOffsets[chunk - 1];
            for (var i = 0; i < perChunk && sample < _sizes.Count; i++)
            {
                _offsets.Add(offset);
                offset += _sizes[sample];
                sample++;
            }
        }
    }

    private Int32 SamplesPerChunk(Int32 chunk)
    {
        var result = _stscEntries[0].SamplesPerChunk;
        foreach (var (firstChunk, samplesPerChunk) in _stscEntries)
        {
            if (chunk >= firstChunk) result = samplesPerChunk;
            else break;
        }
        return result;
    }

    private static Int32 SampleRateFromIndex(Int32 index) => index switch
    {
        0 => 96000,
        1 => 88200,
        2 => 64000,
        3 => 48000,
        4 => 44100,
        5 => 32000,
        6 => 24000,
        7 => 22050,
        8 => 16000,
        9 => 12000,
        10 => 11025,
        11 => 8000,
        12 => 7350,
        _ => 0,
    };

    #endregion

    #region 读取工具

    private (Int64 Size, String Type) ReadBoxHeader()
    {
        var size = (Int64)ReadU4();
        var type = ReadFourCc();
        if (size == 1)
        {
            var hi = ReadU4();
            var lo = ReadU4();
            size = ((Int64)hi << 32) | lo;
        }
        return (size, type);
    }

    private String ReadFourCc()
    {
        var buf = new Byte[4];
        if (_stream.Read(buf, 0, 4) < 4) return String.Empty;
        return Encoding.ASCII.GetString(buf);
    }

    private UInt32 ReadU4()
    {
        var buf = new Byte[4];
        if (_stream.Read(buf, 0, 4) < 4) return 0;
        return (UInt32)((buf[0] << 24) | (buf[1] << 16) | (buf[2] << 8) | buf[3]);
    }

    private UInt16 ReadU2()
    {
        var buf = new Byte[2];
        if (_stream.Read(buf, 0, 2) < 2) return 0;
        return (UInt16)((buf[0] << 8) | buf[1]);
    }

    #endregion
}

using NewLife;
using NewLife.Data;
using NewLife.Video.Containers;
using System.Text;

namespace NewLife.Video.FMp4;

/// <summary>fMP4/CMAF 分片读取器。解析 moov 初始化段与 moof/traf/trun/tfdt 片段，按序输出样本</summary>
/// <remarks>
/// 适配 <see cref="Fmp4SegmentWriter"/> 生成的 ftyp+moov+(moof+mdat)* 结构与 DASH/CMAF 分片。
/// H.264/H.265 样本输出 Annex-B 形式（4 字节起始码），其余编码保持原始样本数据。
/// 文件整体读入内存建立样本索引，超大文件建议按分段单独读取。
/// </remarks>
public class Fmp4SegmentReader : IVideoContainerReader
{
    private readonly Byte[] _data;
    private readonly List<Sample> _samples = [];
    private VideoTypes _codecType = VideoTypes.Unknown;
    private Int32 _width;
    private Int32 _height;
    private Double _frameRate = 25.0;
    private Int64 _duration;
    private Int32 _index;

    /// <summary>视频编码类型</summary>
    public VideoTypes VideoCodecType => _codecType;

    /// <summary>视频宽度</summary>
    public Int32 VideoWidth => _width;

    /// <summary>视频高度</summary>
    public Int32 VideoHeight => _height;

    /// <summary>帧率</summary>
    public Double FrameRate => _frameRate;

    /// <summary>样本总数</summary>
    public Int64 TotalFrames => _samples.Count;

    /// <summary>时长（毫秒）</summary>
    public Int64 Duration => _duration;

    /// <summary>打开 fMP4/CMAF 文件并建立样本索引</summary>
    /// <param name="filePath">文件路径</param>
    /// <exception cref="ArgumentNullException">路径为空</exception>
    /// <exception cref="FileNotFoundException">文件不存在</exception>
    public Fmp4SegmentReader(String filePath)
    {
        if (filePath == null) throw new ArgumentNullException(nameof(filePath));
        if (!File.Exists(filePath)) throw new FileNotFoundException(L.T("fMP4 file not found: {0}.", filePath), filePath);

        _data = File.ReadAllBytes(filePath);
        Parse();
        if (_frameRate <= 0) _frameRate = 25.0;
    }

    /// <summary>读取下一个样本</summary>
    /// <returns>视频帧数据包（H.264/H.265 转 Annex-B）；到达末尾返回 null</returns>
    public VPacket ReadFrame()
    {
        if (_index >= _samples.Count) return null;

        var sample = _samples[_index++];
        var data = sample.Size > 0 ? _data.AsSpan(sample.Offset, sample.Size).ToArray() : [];

        if (_codecType is VideoTypes.H264 or VideoTypes.H265)
            data = LengthPrefixedToAnnexB(data);

        return new VPacket
        {
            Data = new ArrayPacket(data),
            CodecType = _codecType,
            PTS = sample.Timestamp,
            DTS = sample.DecodeTime,
            IsKeyFrame = sample.IsKeyFrame,
            FrameIndex = _index - 1,
        };
    }

    /// <summary>定位到指定帧序号（下一次 ReadFrame 从该帧开始）</summary>
    /// <param name="frameIndex">帧序号（从 0 开始）</param>
    /// <returns>位置有效返回 true</returns>
    public Boolean SeekFrame(Int64 frameIndex)
    {
        if (frameIndex < 0 || frameIndex >= _samples.Count) return false;
        _index = (Int32)frameIndex;
        return true;
    }

    /// <summary>释放资源</summary>
    public void Dispose() { }

    #region 解析

    private struct Sample
    {
        public Int32 Offset;
        public Int32 Size;
        public Int64 DecodeTime;
        public Int64 Timestamp;
        public Boolean IsKeyFrame;
    }

    private void Parse()
    {
        var pos = 0;
        while (pos + 8 <= _data.Length)
        {
            var size = (Int32)ReadU4(pos);
            var type = ReadFourCc(pos + 4);
            if (size < 8 || pos + size > _data.Length) break;

            var body = pos + 8;
            var end = pos + size;

            switch (type)
            {
                case "moov": ParseMoov(body, end); break;
                case "moof": ParseMoof(pos, body, end); break;
            }

            pos = end;
        }

        if (_samples.Count > 0)
        {
            var last = _samples[^1];
            _duration = last.Timestamp;
        }
    }

    private void ParseMoov(Int32 body, Int32 end)
    {
        var pos = body;
        while (pos + 8 <= end)
        {
            var size = (Int32)ReadU4(pos);
            var type = ReadFourCc(pos + 4);
            if (size < 8 || pos + size > end) break;

            if (type == "trak") ParseTrak(pos + 8, pos + size);

            pos += size;
        }
    }

    private void ParseTrak(Int32 body, Int32 end)
    {
        var pos = body;
        while (pos + 8 <= end)
        {
            var size = (Int32)ReadU4(pos);
            var type = ReadFourCc(pos + 4);
            if (size < 8 || pos + size > end) break;

            if (type == "mdia") ParseMdia(pos + 8, pos + size);

            pos += size;
        }
    }

    private void ParseMdia(Int32 body, Int32 end)
    {
        var pos = body;
        while (pos + 8 <= end)
        {
            var size = (Int32)ReadU4(pos);
            var type = ReadFourCc(pos + 4);
            if (size < 8 || pos + size > end) break;

            switch (type)
            {
                case "mdhd":
                    {
                        var version = _data[pos + 8];
                        var timescale = version == 1 ? (Int32)ReadU4(pos + 8 + 4 + 16) : (Int32)ReadU4(pos + 8 + 4 + 8);
                        if (timescale > 0) _timescale = timescale;
                    }
                    break;
                case "minf": ParseMinf(pos + 8, pos + size); break;
            }

            pos += size;
        }
    }

    private Int64 _timescale = 1000;

    private void ParseMinf(Int32 body, Int32 end)
    {
        var pos = body;
        while (pos + 8 <= end)
        {
            var size = (Int32)ReadU4(pos);
            var type = ReadFourCc(pos + 4);
            if (size < 8 || pos + size > end) break;

            if (type == "stbl") ParseStbl(pos + 8, pos + size);

            pos += size;
        }
    }

    private void ParseStbl(Int32 body, Int32 end)
    {
        var pos = body;
        while (pos + 8 <= end)
        {
            var size = (Int32)ReadU4(pos);
            var type = ReadFourCc(pos + 4);
            if (size < 8 || pos + size > end) break;

            if (type == "stsd") ParseStsd(pos + 8, pos + size);

            pos += size;
        }
    }

    private void ParseStsd(Int32 body, Int32 end)
    {
        // version/flags(4) + entry_count(4) + entry
        var entryStart = body + 8;
        if (entryStart + 8 > end) return;

        var fourCc = ReadFourCc(entryStart + 4);
        _codecType = fourCc switch
        {
            "avc1" or "avc3" => VideoTypes.H264,
            "hvc1" or "hev1" => VideoTypes.H265,
            "av01" => VideoTypes.AV1,
            "vp09" => VideoTypes.VP9,
            "vp08" => VideoTypes.VP8,
            _ => VideoTypes.Unknown,
        };

        // VisualSampleEntry：8 字节盒头 + 6 reserved + 2 data_ref + 16 + width(2) + height(2)
        var widthPos = entryStart + 8 + 6 + 2 + 16;
        if (widthPos + 4 <= end)
        {
            _width = ReadU2(widthPos);
            _height = ReadU2(widthPos + 2);
        }
    }

    private void ParseMoof(Int32 moofStart, Int32 body, Int32 end)
    {
        // 片段数据区：moof 之后的 mdat 负载
        var mdatData = end;
        if (end + 8 <= _data.Length)
        {
            var nextSize = (Int32)ReadU4(end);
            if (nextSize >= 8 && ReadFourCc(end + 4) == "mdat") mdatData = end + 8;
        }

        var pos = body;
        while (pos + 8 <= end)
        {
            var size = (Int32)ReadU4(pos);
            var type = ReadFourCc(pos + 4);
            if (size < 8 || pos + size > end) break;

            if (type == "traf") ParseTraf(moofStart, pos + 8, pos + size, mdatData);

            pos += size;
        }
    }

    private void ParseTraf(Int32 moofStart, Int32 body, Int32 end, Int32 mdatData)
    {
        var pos = body;
        var baseTime = 0L;
        var defaultDuration = 0;
        Int32 dataOffset = 0;
        UInt32 firstSampleFlags = 0;
        var hasFirstFlags = false;
        var hasDataOffset = false;
        var entries = new List<(Int32 Duration, Int32 Size, UInt32 Flags)>();

        while (pos + 8 <= end)
        {
            var size = (Int32)ReadU4(pos);
            var type = ReadFourCc(pos + 4);
            if (size < 8 || pos + size > end) break;

            var p = pos + 8;
            switch (type)
            {
                case "tfhd":
                    {
                        var flags = (UInt32)((ReadU4(p) & 0x00FFFFFF));
                        p += 4;
                        p += 4; // track_id
                        if ((flags & 0x000001) != 0) { p += 8; } // base_data_offset
                        if ((flags & 0x000002) != 0) p += 4;     // sample_description_index
                        if ((flags & 0x000008) != 0) { defaultDuration = (Int32)ReadU4(p); p += 4; }
                        if ((flags & 0x000010) != 0) p += 4;     // default_sample_size
                        if ((flags & 0x000020) != 0) p += 4;     // default_sample_flags
                    }
                    break;
                case "tfdt":
                    {
                        var version = _data[p];
                        baseTime = version == 1 ? (Int64)ReadU8(p + 4) : ReadU4(p + 4);
                    }
                    break;
                case "trun":
                    {
                        var flags = ReadU4(p) & 0x00FFFFFF;
                        p += 4;
                        var count = (Int32)ReadU4(p);
                        p += 4;
                        if ((flags & 0x000001) != 0) { dataOffset = (Int32)ReadU4(p); hasDataOffset = true; p += 4; }
                        if ((flags & 0x000004) != 0) { firstSampleFlags = ReadU4(p); hasFirstFlags = true; p += 4; }

                        for (var i = 0; i < count; i++)
                        {
                            var duration = (flags & 0x000100) != 0 ? (Int32)ReadU4(p) : defaultDuration;
                            if ((flags & 0x000100) != 0) p += 4;
                            var sampleSize = (flags & 0x000200) != 0 ? (Int32)ReadU4(p) : 0;
                            if ((flags & 0x000200) != 0) p += 4;
                            var sampleFlags = (flags & 0x000400) != 0 ? ReadU4(p) : (i == 0 && hasFirstFlags ? firstSampleFlags : 0u);
                            if ((flags & 0x000400) != 0) p += 4;
                            if ((flags & 0x000800) != 0) p += 4; // cto

                            entries.Add((duration, sampleSize, sampleFlags));
                        }
                    }
                    break;
            }

            pos += size;
        }

        // 优先使用紧随 moof 的 mdat 负载位置；否则回退到 trun 的 data_offset
        var offset = mdatData > end ? mdatData : (hasDataOffset ? moofStart + dataOffset : mdatData);
        var time = baseTime;
        for (var i = 0; i < entries.Count; i++)
        {
            var (duration, sampleSize, sampleFlags) = entries[i];
            if (sampleSize <= 0 || offset < 0 || offset + sampleSize > _data.Length) { offset += sampleSize; continue; }

            // sample_is_non_sync_sample = bit16；0 表示同步样本（关键帧）
            var isKey = ((sampleFlags >> 16) & 1) == 0;
            _samples.Add(new Sample
            {
                Offset = offset,
                Size = sampleSize,
                DecodeTime = _timescale > 0 ? time * 1000 / _timescale : time,
                Timestamp = _timescale > 0 ? time * 1000 / _timescale : time,
                IsKeyFrame = isKey,
            });

            offset += sampleSize;
            time += duration;
        }
    }

    /// <summary>长度前缀样本转 Annex-B（4 字节起始码）</summary>
    private static Byte[] LengthPrefixedToAnnexB(Byte[] data)
    {
        var result = new List<Byte>(data.Length + 16);
        var pos = 0;
        while (pos + 4 <= data.Length)
        {
            var len = (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
            pos += 4;
            if (len <= 0 || pos + len > data.Length) break;

            result.AddRange([0, 0, 0, 1]);
            for (var i = 0; i < len; i++) result.Add(data[pos + i]);
            pos += len;
        }

        return result.Count > 0 ? [.. result] : data;
    }

    private UInt32 ReadU4(Int32 pos) => (UInt32)((_data[pos] << 24) | (_data[pos + 1] << 16) | (_data[pos + 2] << 8) | _data[pos + 3]);

    private UInt16 ReadU2(Int32 pos) => (UInt16)((_data[pos] << 8) | _data[pos + 1]);

    private UInt64 ReadU8(Int32 pos) => ((UInt64)ReadU4(pos) << 32) | ReadU4(pos + 4);

    private String ReadFourCc(Int32 pos) => Encoding.ASCII.GetString(_data, pos, 4);

    #endregion
}

using NewLife;
using NewLife.Video.Containers;

namespace NewLife.Video.Ts;

/// <summary>MPEG-TS 音频轨读取器。从 PAT/PMT 定位音频 PID，重组 PES 并剥离 ADTS 头输出裸 AAC 帧</summary>
/// <remarks>
/// 支持 stream_type 0x0F（ADTS AAC）；一个 PES 可包含多个 ADTS 帧，内部按序排队返回。
/// 采样率与声道数从首个 ADTS 头解析。
/// </remarks>
public class TsAudioReader : IAudioTrackReader
{
    private readonly FileStream _stream;
    private readonly AudioTrackInfo _info = new();
    private readonly Queue<AacFrame> _queue = new();
    private Int32 _audioPid = -1;
    private Int32 _pmtPid = -1;
    private Int64 _firstPts = -1;
    private Boolean _eof;
    private Boolean _disposed;

    /// <summary>音频轨信息</summary>
    public AudioTrackInfo AudioInfo => _info;

    /// <summary>音频帧总数；TS 为流式结构，始终返回 -1</summary>
    public Int64 TotalFrames => -1;

    /// <summary>打开 TS 文件并解析 PMT 定位音频 PID</summary>
    /// <param name="filePath">TS 文件路径</param>
    /// <exception cref="ArgumentNullException">路径为空</exception>
    /// <exception cref="FileNotFoundException">文件不存在</exception>
    public TsAudioReader(String filePath)
    {
        if (filePath == null) throw new ArgumentNullException(nameof(filePath));
        if (!File.Exists(filePath)) throw new FileNotFoundException(L.T("TS file not found: {0}.", filePath), filePath);

        _stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        ParsePatPmt();
    }

    /// <summary>是否找到音频 PID</summary>
    public Boolean HasAudio => _audioPid >= 0;

    /// <summary>读取下一个音频帧</summary>
    /// <returns>音频帧；到达末尾或没有音频轨返回 null</returns>
    public AacFrame ReadAudioFrame()
    {
        if (_audioPid < 0) return null;

        while (_queue.Count == 0)
        {
            if (!ReadNextPes()) return null;
        }

        return _queue.Dequeue();
    }

    /// <summary>释放文件句柄</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stream?.Dispose();
    }

    #region 解析

    private void ParsePatPmt()
    {
        _stream.Seek(0, SeekOrigin.Begin);
        var packet = new Byte[188];

        // 第一遍：PAT
        while (_stream.ReadAtLeast(packet, 0, 188, 188, false) == 188)
        {
            if (packet[0] != 0x47) continue;
            var pid = ((packet[1] & 0x1F) << 8) | packet[2];
            var pusi = (packet[1] & 0x40) != 0;
            if (!pusi) continue;

            var offset = PayloadOffset(packet);
            if (offset < 0) continue;

            if (pid == 0)
            {
                // PAT：跳过 pointer_field 后为 section
                var sectionStart = offset + 1 + packet[offset];
                if (sectionStart + 8 > 188) continue;
                var programCount = (188 - sectionStart - 4 - 8) / 4;
                if (programCount <= 0) continue;
                _pmtPid = ((packet[sectionStart + 10] & 0x1F) << 8) | packet[sectionStart + 11];
                break;
            }
        }

        if (_pmtPid < 0) { _pmtPid = 0x100; return; }

        // 第二遍：PMT，寻找音频 ES；音频轨晚到时会出现多个 PMT 版本，取最后一个
        _stream.Seek(0, SeekOrigin.Begin);
        while (_stream.ReadAtLeast(packet, 0, 188, 188, false) == 188)
        {
            if (packet[0] != 0x47) continue;
            var pid = ((packet[1] & 0x1F) << 8) | packet[2];
            if (pid != 0 && pid != _pmtPid) break; // 已进入 PES 数据，PMT 扫描结束
            if (pid != _pmtPid || (packet[1] & 0x40) == 0) continue;

            var offset = PayloadOffset(packet);
            if (offset < 0) continue;

            var sectionStart = offset + 1 + packet[offset];
            if (sectionStart + 12 > 188) continue;

            var sectionLength = ((packet[sectionStart + 1] & 0x0F) << 8) | packet[sectionStart + 2];
            var end = sectionStart + 3 + sectionLength - 4; // 去掉 CRC
            var programInfoLength = ((packet[sectionStart + 10] & 0x0F) << 8) | packet[sectionStart + 11];
            var esPos = sectionStart + 12 + programInfoLength;

            while (esPos + 5 <= end && esPos + 5 <= 188)
            {
                var streamType = packet[esPos];
                var esPid = ((packet[esPos + 1] & 0x1F) << 8) | packet[esPos + 2];
                var esInfoLength = ((packet[esPos + 3] & 0x0F) << 8) | packet[esPos + 4];

                if (streamType is 0x0F or 0x11) _audioPid = esPid;

                esPos += 5 + esInfoLength;
            }
        }

        // 扫描过程会越过表区，回到文件头以便后续按 PID 顺序读取 PES
        _stream.Seek(0, SeekOrigin.Begin);
    }

    /// <summary>读取并重组一个音频 PES，剥离 ADTS 帧入队</summary>
    private Boolean ReadNextPes()
    {
        var packet = new Byte[188];

        while (!_eof)
        {
            if (_stream.ReadAtLeast(packet, 0, 188, 188, false) != 188) { _eof = true; return false; }
            if (packet[0] != 0x47) continue;

            var pid = ((packet[1] & 0x1F) << 8) | packet[2];
            if (pid != _audioPid) continue;

            var pusi = (packet[1] & 0x40) != 0;
            var offset = PayloadOffset(packet);
            if (offset < 0) continue;

            if (pusi)
            {
                var pes = ReadPesLength(packet, offset);
                if (pes.Length == 0) continue;
                var pts = ParsePesPts(packet, offset);
                ExtractAdtsFrames(pes, pts);
                if (_queue.Count > 0) return true;
            }
        }

        return false;
    }

    /// <summary>估算本包中 PES 负载长度（音频 PES 通常单包完成）</summary>
    private static Byte[] ReadPesLength(Byte[] packet, Int32 offset)
    {
        if (offset + 9 > 188) return [];

        // PES 头：start_code(3) + stream_id(1) + length(2) + flags(2) + hdr_len(1)
        if (packet[offset] != 0x00 || packet[offset + 1] != 0x00 || packet[offset + 2] != 0x01) return [];

        var pesLength = (packet[offset + 4] << 8) | packet[offset + 5];
        var headerLength = packet[offset + 8];
        var payloadStart = offset + 9 + headerLength;

        var available = pesLength > 0 ? Math.Min(pesLength - 3 - headerLength, 188 - payloadStart) : 188 - payloadStart;
        if (available <= 0) return [];

        var data = new Byte[available];
        Array.Copy(packet, payloadStart, data, 0, available);
        return data;
    }

    private static Int64 ParsePesPts(Byte[] packet, Int32 offset)
    {
        if (offset + 14 > 188) return 0;
        // PTS 标志在 flags 字节
        if ((packet[offset + 7] & 0x80) == 0) return 0;

        var b = offset + 9;
        var pts = ((Int64)(packet[b] & 0x0E) << 29)
                | ((Int64)packet[b + 1] << 22)
                | ((Int64)(packet[b + 2] & 0xFE) << 14)
                | ((Int64)packet[b + 3] << 7)
                | ((Int64)(packet[b + 4] & 0xFE) >> 1);
        return pts;
    }

    /// <summary>从 PES 负载中剥离 ADTS 头，按帧入队</summary>
    private void ExtractAdtsFrames(Byte[] pes, Int64 pts90k)
    {
        var pos = 0;
        while (pos + 7 <= pes.Length)
        {
            if (pes[pos] != 0xFF || (pes[pos + 1] & 0xF0) != 0xF0) break;

            var protectionAbsent = (pes[pos + 1] & 0x01) != 0;
            var profile = (pes[pos + 2] >> 6) & 0x03;
            var freqIndex = (pes[pos + 2] >> 2) & 0x0F;
            var channels = ((pes[pos + 2] & 0x01) << 2) | ((pes[pos + 3] >> 6) & 0x03);
            var frameLength = ((pes[pos + 3] & 0x03) << 11) | (pes[pos + 4] << 3) | ((pes[pos + 5] >> 5) & 0x07);
            var headerLength = protectionAbsent ? 7 : 9;
            if (frameLength <= headerLength || pos + frameLength > pes.Length) break;

            if (_info.SampleRate == 0)
            {
                _info.SampleRate = SampleRateFromIndex(freqIndex);
                _info.Channels = channels;
                _info.IsAac = true;
                _info.AudioSpecificConfig = BuildAsc(profile, freqIndex, channels);
            }

            if (_firstPts < 0) _firstPts = pts90k;

            var ts = pts90k > 0 && _firstPts >= 0 && _info.SampleRate > 0
                ? (pts90k - _firstPts) * 1000 / 90000
                : (Int64)_queue.Count * 1024 * 1000 / Math.Max(1, _info.SampleRate);

            var frame = new Byte[frameLength - headerLength];
            Array.Copy(pes, pos + headerLength, frame, 0, frame.Length);

            _queue.Enqueue(new AacFrame { Data = frame, Timestamp = ts });
            pos += frameLength;
        }
    }

    private static Byte[] BuildAsc(Int32 profile, Int32 freqIndex, Int32 channels)
    {
        var objectType = profile + 1;
        var b0 = (Byte)((objectType << 3) | ((freqIndex >> 1) & 0x07));
        var b1 = (Byte)(((freqIndex & 0x01) << 7) | ((channels & 0x0F) << 3));
        return [b0, b1];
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

    /// <summary>计算 TS 包负载起始位置；无负载返回 -1</summary>
    private static Int32 PayloadOffset(Byte[] packet)
    {
        var afc = (packet[3] >> 4) & 0x03;
        if (afc == 1) return 4;
        if (afc == 3)
        {
            var adaptationLength = packet[4];
            var start = 5 + adaptationLength;
            return start < 188 ? start : -1;
        }
        return -1;
    }

    #endregion
}

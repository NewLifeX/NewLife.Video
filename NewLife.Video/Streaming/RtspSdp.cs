namespace NewLife.Video.Streaming;

/// <summary>RTSP SDP 描述。解析媒体轨、编码、时钟、控制地址和参数集</summary>
public class RtspSdp
{
    /// <summary>媒体轨列表</summary>
    public List<RtspMediaTrack> Tracks { get; } = [];

    /// <summary>视频轨</summary>
    public RtspMediaTrack VideoTrack => Tracks.FirstOrDefault(t => t.IsVideo);

    /// <summary>音频轨</summary>
    public RtspMediaTrack AudioTrack => Tracks.FirstOrDefault(t => t.IsAudio);

    /// <summary>解析 SDP 文本</summary>
    /// <param name="sdp">SDP 文本</param>
    /// <returns>SDP 描述</returns>
    public static RtspSdp Parse(String sdp)
    {
        var result = new RtspSdp();
        if (String.IsNullOrEmpty(sdp)) return result;

        RtspMediaTrack current = null;
        foreach (var raw in sdp.Split('\n'))
        {
            var line = raw.TrimEnd('\r').Trim();
            if (line.Length == 0) continue;

            if (line.StartsWith("m="))
            {
                current = ParseMedia(line[2..]);
                if (current != null) result.Tracks.Add(current);
            }
            else if (current != null && line.StartsWith("a=rtpmap:"))
            {
                ParseRtpMap(line[9..], current);
            }
            else if (current != null && line.StartsWith("a=fmtp:"))
            {
                ParseFmtp(line[7..], current);
            }
            else if (current != null && line.StartsWith("a=control:"))
            {
                current.Control = line[10..].Trim();
            }
        }

        return result;
    }

    private static RtspMediaTrack ParseMedia(String value)
    {
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 4) return null;

        var media = parts[0].ToLowerInvariant();
        var payload = Int32.TryParse(parts[3], out var pt) ? pt : 0;
        return new RtspMediaTrack
        {
            MediaType = media,
            PayloadType = payload,
            ClockRate = media == "video" ? 90000 : 8000,
        };
    }

    private static void ParseRtpMap(String value, RtspMediaTrack track)
    {
        var space = value.IndexOf(' ');
        if (space <= 0) return;

        if (!Int32.TryParse(value[..space], out var payload) || payload != track.PayloadType) return;

        var encoding = value[(space + 1)..].Trim();
        var parts = encoding.Split('/');
        track.EncodingName = parts[0].Trim();

        if (parts.Length > 1 && Int32.TryParse(parts[1], out var clockRate)) track.ClockRate = clockRate;
        if (parts.Length > 2 && Int32.TryParse(parts[2], out var channels)) track.Channels = channels;
    }

    private static void ParseFmtp(String value, RtspMediaTrack track)
    {
        var space = value.IndexOf(' ');
        if (space <= 0) return;

        if (!Int32.TryParse(value[..space], out var payload) || payload != track.PayloadType) return;

        track.Fmtp = value[(space + 1)..].Trim();

        var parameters = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in track.Fmtp.Split(';'))
        {
            var eq = item.IndexOf('=');
            if (eq <= 0) continue;
            parameters[item[..eq].Trim()] = item[(eq + 1)..].Trim();
        }

        if (parameters.TryGetValue("sprop-parameter-sets", out var spsPps))
        {
            var parts = spsPps.Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0) track.Sps = TryBase64(parts[0]);
            if (parts.Length > 1) track.Pps = TryBase64(parts[1]);
        }

        if (parameters.TryGetValue("sprop-vps", out var vps)) track.Vps = TryBase64(vps);
        if (parameters.TryGetValue("sprop-sps", out var sps)) track.Sps = TryBase64(sps);
        if (parameters.TryGetValue("sprop-pps", out var pps)) track.Pps = TryBase64(pps);
    }

    private static Byte[] TryBase64(String value)
    {
        if (String.IsNullOrWhiteSpace(value)) return null;
        try
        {
            return Convert.FromBase64String(value.Trim());
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>RTSP 媒体轨</summary>
public class RtspMediaTrack
{
    /// <summary>媒体类型（video/audio）</summary>
    public String MediaType { get; set; }

    /// <summary>载荷类型</summary>
    public Int32 PayloadType { get; set; }

    /// <summary>编码名称（H264/H265/PS/PCMA/PCMU/MPEG4-GENERIC）</summary>
    public String EncodingName { get; set; }

    /// <summary>时钟频率</summary>
    public Int32 ClockRate { get; set; }

    /// <summary>声道数</summary>
    public Int32 Channels { get; set; }

    /// <summary>控制地址（相对或绝对 URL）</summary>
    public String Control { get; set; }

    /// <summary>fmtp 参数原文</summary>
    public String Fmtp { get; set; }

    /// <summary>SPS（H.264/H.265）</summary>
    public Byte[] Sps { get; set; }

    /// <summary>PPS（H.264/H.265）</summary>
    public Byte[] Pps { get; set; }

    /// <summary>VPS（H.265）</summary>
    public Byte[] Vps { get; set; }

    /// <summary>是否视频轨</summary>
    public Boolean IsVideo => String.Equals(MediaType, "video", StringComparison.OrdinalIgnoreCase);

    /// <summary>是否音频轨</summary>
    public Boolean IsAudio => String.Equals(MediaType, "audio", StringComparison.OrdinalIgnoreCase);

    /// <summary>视频编码类型</summary>
    public VideoTypes VideoType => EncodingName?.ToUpperInvariant() switch
    {
        "H264" => VideoTypes.H264,
        "H265" or "HEVC" => VideoTypes.H265,
        "PS" => VideoTypes.Unknown,
        _ => VideoTypes.Unknown,
    };

    /// <summary>是否 MPEG-PS 载荷</summary>
    public Boolean IsPs => String.Equals(EncodingName, "PS", StringComparison.OrdinalIgnoreCase);

    /// <summary>是否 AAC 音频</summary>
    public Boolean IsAac => String.Equals(EncodingName, "MPEG4-GENERIC", StringComparison.OrdinalIgnoreCase) ||
                            String.Equals(EncodingName, "AAC", StringComparison.OrdinalIgnoreCase);

    /// <summary>构建 Annex B 参数集前缀（H.264 SPS/PPS；H.265 VPS/SPS/PPS）</summary>
    /// <returns>Annex B 字节；没有参数集时返回空数组</returns>
    public Byte[] BuildAnnexBParameterSets()
    {
        if (Sps == null || Sps.Length == 0 || Pps == null || Pps.Length == 0) return [];

        using var ms = new MemoryStream();
        WriteNal(ms, Vps);
        WriteNal(ms, Sps);
        WriteNal(ms, Pps);
        return ms.ToArray();
    }

    private static void WriteNal(Stream stream, Byte[] nal)
    {
        if (nal == null || nal.Length == 0) return;
        stream.Write([0x00, 0x00, 0x00, 0x01], 0, 4);
        stream.Write(nal, 0, nal.Length);
    }
}

using NewLife;
using System.Net.Http;

namespace NewLife.Video.Streaming;

/// <summary>HLS 媒体分片</summary>
public class HlsMediaSegment
{
    /// <summary>分片序号（EXT-X-MEDIA-SEQUENCE + 位置）</summary>
    public Int64 Sequence { get; set; }

    /// <summary>分片地址</summary>
    public Uri Uri { get; set; }

    /// <summary>时长（秒）</summary>
    public Double Duration { get; set; }

    /// <summary>是否为不连续序列（EXT-X-DISCONTINUITY）</summary>
    public Boolean Discontinuity { get; set; }
}

/// <summary>HLS 播放列表（m3u8）</summary>
public class HlsPlaylist
{
    /// <summary>是否为多码率主列表</summary>
    public Boolean IsMaster { get; set; }

    /// <summary>目标分片时长（秒）</summary>
    public Double TargetDuration { get; set; }

    /// <summary>首个分片序号</summary>
    public Int64 MediaSequence { get; set; }

    /// <summary>是否为点播（出现 EXT-X-ENDLIST）</summary>
    public Boolean IsEndList { get; set; }

    /// <summary>初始化分片（EXT-X-MAP，fMP4 必需）</summary>
    public Uri MapUri { get; set; }

    /// <summary>变体列表（主列表）</summary>
    public List<HlsVariant> Variants { get; } = [];

    /// <summary>媒体分片列表</summary>
    public List<HlsMediaSegment> Segments { get; } = [];

    /// <summary>解析 m3u8 文本</summary>
    /// <param name="content">m3u8 内容</param>
    /// <param name="baseUri">相对地址的基准地址</param>
    /// <returns>播放列表</returns>
    /// <exception cref="ArgumentNullException">内容为空</exception>
    /// <exception cref="InvalidOperationException">不是有效的 m3u8</exception>
    public static HlsPlaylist Parse(String content, Uri baseUri)
    {
        if (content == null) throw new ArgumentNullException(nameof(content));
        if (!content.TrimStart().StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(L.T("Not a valid m3u8 playlist."));

        var playlist = new HlsPlaylist { MediaSequence = 0 };
        Double? pendingDuration = null;
        Boolean? pendingDiscontinuity = null;
        HlsVariant pendingVariant = null;
        var sequence = 0L;

        foreach (var raw in content.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;

            if (line.StartsWith("#EXT-X-STREAM-INF", StringComparison.OrdinalIgnoreCase))
            {
                playlist.IsMaster = true;
                pendingVariant = ParseVariant(line);
                continue;
            }
            if (line.StartsWith("#EXT-X-TARGETDURATION:", StringComparison.OrdinalIgnoreCase))
            {
                playlist.TargetDuration = line.Substring(line.IndexOf(':') + 1).ToDouble();
                continue;
            }
            if (line.StartsWith("#EXT-X-MEDIA-SEQUENCE:", StringComparison.OrdinalIgnoreCase))
            {
                playlist.MediaSequence = line.Substring(line.IndexOf(':') + 1).ToLong();
                sequence = playlist.MediaSequence;
                continue;
            }
            if (line.Equals("#EXT-X-ENDLIST", StringComparison.OrdinalIgnoreCase))
            {
                playlist.IsEndList = true;
                continue;
            }
            if (line.StartsWith("#EXT-X-DISCONTINUITY", StringComparison.OrdinalIgnoreCase))
            {
                pendingDiscontinuity = true;
                continue;
            }
            if (line.StartsWith("#EXT-X-MAP:", StringComparison.OrdinalIgnoreCase))
            {
                var attr = ParseAttributes(line.Substring(line.IndexOf(':') + 1));
                if (attr.TryGetValue("URI", out var mapUri)) playlist.MapUri = Resolve(baseUri, mapUri);
                continue;
            }
            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                var value = line.Substring(line.IndexOf(':') + 1);
                var comma = value.IndexOf(',');
                pendingDuration = (comma >= 0 ? value.Substring(0, comma) : value).ToDouble();
                continue;
            }
            if (line.StartsWith("#")) continue;

            var uri = Resolve(baseUri, line);
            if (pendingVariant != null)
            {
                pendingVariant.Uri = uri;
                playlist.Variants.Add(pendingVariant);
                pendingVariant = null;
                continue;
            }

            playlist.Segments.Add(new HlsMediaSegment
            {
                Sequence = sequence++,
                Uri = uri,
                Duration = pendingDuration ?? 0,
                Discontinuity = pendingDiscontinuity ?? false,
            });
            pendingDuration = null;
            pendingDiscontinuity = null;
        }

        return playlist;
    }

    private static HlsVariant ParseVariant(String line)
    {
        var variant = new HlsVariant();
        var attr = ParseAttributes(line.Substring(line.IndexOf(':') + 1));

        if (attr.TryGetValue("BANDWIDTH", out var bandwidth)) variant.Bandwidth = bandwidth.ToLong();
        if (attr.TryGetValue("RESOLUTION", out var resolution))
        {
            var parts = resolution.Split('x');
            if (parts.Length == 2)
            {
                variant.Width = parts[0].ToInt();
                variant.Height = parts[1].ToInt();
            }
        }
        if (attr.TryGetValue("CODECS", out var codecs)) variant.Codecs = codecs.Trim('"');

        return variant;
    }

    private static Dictionary<String, String> ParseAttributes(String text)
    {
        var dict = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        var inQuotes = false;
        var start = 0;

        for (var i = 0; i <= text.Length; i++)
        {
            var end = i == text.Length;
            if (!end && text[i] == '"') inQuotes = !inQuotes;
            if (end || (!inQuotes && text[i] == ','))
            {
                var pair = text.Substring(start, i - start).Trim();
                var idx = pair.IndexOf('=');
                if (idx > 0)
                {
                    var value = pair.Substring(idx + 1).Trim();
                    if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                        value = value.Substring(1, value.Length - 2);
                    dict[pair.Substring(0, idx)] = value;
                }
                start = i + 1;
            }
        }

        return dict;
    }

    private static Uri Resolve(Uri baseUri, String value)
    {
        var text = value.Trim();
        if (Uri.TryCreate(text, UriKind.Absolute, out var absolute)) return absolute;
        return baseUri != null ? new Uri(baseUri, text) : new Uri(text, UriKind.Relative);
    }
}

/// <summary>HLS 变体流（多码率主列表条目）</summary>
public class HlsVariant
{
    /// <summary>带宽（bps）</summary>
    public Int64 Bandwidth { get; set; }

    /// <summary>视频宽度</summary>
    public Int32 Width { get; set; }

    /// <summary>视频高度</summary>
    public Int32 Height { get; set; }

    /// <summary>编码串（如 avc1.64001f,mp4a.40.2）</summary>
    public String Codecs { get; set; }

    /// <summary>播放列表地址</summary>
    public Uri Uri { get; set; }
}

/// <summary>HLS 拉流客户端。解析 m3u8、下载 TS/fMP4 分片，支持点播与直播刷新</summary>
/// <remarks>
/// 仅负责协议层：播放列表解析、分片下载与直播序列推进；解码交给上层编解码器。
/// 网络请求通过可注入的 <see cref="HttpClient"/> 完成，便于测试与自定义代理/鉴权。
/// </remarks>
public class HlsClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly Boolean _ownsClient;
    private Int64 _lastSequence = -1;
    private Boolean _disposed;

    /// <summary>播放列表地址</summary>
    public Uri PlaylistUri { get; private set; }

    /// <summary>当前媒体播放列表</summary>
    public HlsPlaylist Playlist { get; private set; }

    /// <summary>创建 HLS 客户端</summary>
    /// <param name="playlistUri">m3u8 地址</param>
    /// <param name="httpClient">HTTP 客户端；为空时内部创建</param>
    /// <exception cref="ArgumentNullException">地址为空</exception>
    public HlsClient(Uri playlistUri, HttpClient httpClient = null)
    {
        PlaylistUri = playlistUri ?? throw new ArgumentNullException(nameof(playlistUri));

        if (httpClient != null)
        {
            _httpClient = httpClient;
        }
        else
        {
            _httpClient = new HttpClient();
            _ownsClient = true;
        }
    }

    /// <summary>创建 HLS 客户端</summary>
    /// <param name="playlistUri">m3u8 地址（绝对 URI）</param>
    /// <param name="httpClient">HTTP 客户端；为空时内部创建</param>
    public HlsClient(String playlistUri, HttpClient httpClient = null)
        : this(new Uri(playlistUri ?? throw new ArgumentNullException(nameof(playlistUri))), httpClient)
    {
    }

    /// <summary>加载播放列表。主列表会自动选择第一个变体</summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>媒体播放列表</returns>
    /// <exception cref="HttpRequestException">请求失败</exception>
    public async Task<HlsPlaylist> LoadPlaylistAsync(CancellationToken cancellationToken = default)
    {
        var text = await GetStringAsync(PlaylistUri, cancellationToken).ConfigureAwait(false);
        var playlist = HlsPlaylist.Parse(text, PlaylistUri);

        if (playlist.IsMaster && playlist.Variants.Count > 0)
        {
            PlaylistUri = playlist.Variants[0].Uri;
            text = await GetStringAsync(PlaylistUri, cancellationToken).ConfigureAwait(false);
            playlist = HlsPlaylist.Parse(text, PlaylistUri);
        }

        Playlist = playlist;
        return playlist;
    }

    /// <summary>下载分片内容</summary>
    /// <param name="segment">分片</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>分片字节（TS 或 fMP4 分片）</returns>
    public async Task<Byte[]> DownloadSegmentAsync(HlsMediaSegment segment, CancellationToken cancellationToken = default)
    {
        if (segment == null) throw new ArgumentNullException(nameof(segment));

        var data = await GetBytesAsync(segment.Uri, cancellationToken).ConfigureAwait(false);
        _lastSequence = segment.Sequence;
        return data;
    }

    /// <summary>下载初始化分片（EXT-X-MAP，fMP4 必需）</summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>初始化段字节；无 EXT-X-MAP 时返回空数组</returns>
    public async Task<Byte[]> DownloadInitSegmentAsync(CancellationToken cancellationToken = default)
    {
        var map = Playlist?.MapUri;
        if (map == null) return [];

        return await GetBytesAsync(map, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>获取尚未下载的分片（直播刷新后调用）</summary>
    /// <returns>新分片列表</returns>
    public IList<HlsMediaSegment> GetNewSegments()
    {
        var list = new List<HlsMediaSegment>();
        if (Playlist == null) return list;

        foreach (var segment in Playlist.Segments)
        {
            if (segment.Sequence > _lastSequence) list.Add(segment);
        }
        return list;
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_ownsClient) _httpClient.Dispose();
    }

    private async Task<String> GetStringAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

#if NET5_0_OR_GREATER
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
#else
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
#endif
    }

    private async Task<Byte[]> GetBytesAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

#if NET5_0_OR_GREATER
        return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
#else
        return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
#endif
    }
}

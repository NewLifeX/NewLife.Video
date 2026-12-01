using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Streaming;
using Xunit;

namespace XUnitTest.Streaming;

public class HlsClientTests
{
    [Fact(DisplayName = "解析 HLS 媒体播放列表")]
    public void Parse_MediaPlaylist()
    {
        const String m3u8 = """
            #EXTM3U
            #EXT-X-VERSION:3
            #EXT-X-TARGETDURATION:4
            #EXT-X-MEDIA-SEQUENCE:10
            #EXTINF:4.0,
            seg10.ts
            #EXTINF:4.0,
            seg11.ts
            #EXT-X-ENDLIST
            """;

        var playlist = HlsPlaylist.Parse(m3u8, new Uri("http://example.com/live/index.m3u8"));

        Assert.False(playlist.IsMaster);
        Assert.True(playlist.IsEndList);
        Assert.Equal(4, playlist.TargetDuration);
        Assert.Equal(10, playlist.MediaSequence);
        Assert.Equal(2, playlist.Segments.Count);
        Assert.Equal(10, playlist.Segments[0].Sequence);
        Assert.Equal(4.0, playlist.Segments[0].Duration);
        Assert.Equal("http://example.com/live/seg10.ts", playlist.Segments[0].Uri.ToString());
        Assert.Equal(11, playlist.Segments[1].Sequence);
    }

    [Fact(DisplayName = "解析 HLS 主播放列表与变体信息")]
    public void Parse_MasterPlaylist()
    {
        const String m3u8 = """
            #EXTM3U
            #EXT-X-STREAM-INF:BANDWIDTH=1280000,RESOLUTION=1280x720,CODECS="avc1.64001f,mp4a.40.2"
            high/index.m3u8
            #EXT-X-STREAM-INF:BANDWIDTH=256000,RESOLUTION=640x360
            low/index.m3u8
            """;

        var playlist = HlsPlaylist.Parse(m3u8, new Uri("http://example.com/master.m3u8"));

        Assert.True(playlist.IsMaster);
        Assert.Equal(2, playlist.Variants.Count);
        Assert.Equal(1280000, playlist.Variants[0].Bandwidth);
        Assert.Equal(1280, playlist.Variants[0].Width);
        Assert.Equal(720, playlist.Variants[0].Height);
        Assert.Equal("avc1.64001f,mp4a.40.2", playlist.Variants[0].Codecs);
        Assert.Equal("http://example.com/high/index.m3u8", playlist.Variants[0].Uri.ToString());
        Assert.Empty(playlist.Segments);
    }

    [Fact(DisplayName = "解析 fMP4 播放列表的 EXT-X-MAP 初始化段")]
    public void Parse_Fmp4WithMap()
    {
        const String m3u8 = """
            #EXTM3U
            #EXT-X-TARGETDURATION:2
            #EXT-X-MAP:URI="init.mp4"
            #EXTINF:2.0,
            seg1.m4s
            """;

        var playlist = HlsPlaylist.Parse(m3u8, new Uri("http://example.com/v/index.m3u8"));

        Assert.NotNull(playlist.MapUri);
        Assert.Equal("http://example.com/v/init.mp4", playlist.MapUri.ToString());
        Assert.Single(playlist.Segments);
        Assert.False(playlist.IsEndList);
    }

    [Fact(DisplayName = "解析非法 m3u8 抛异常")]
    public void Parse_Invalid_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => HlsPlaylist.Parse("not a playlist", new Uri("http://example.com/a.m3u8")));
        Assert.Throws<ArgumentNullException>(() => HlsPlaylist.Parse(null, new Uri("http://example.com/a.m3u8")));
    }

    [Fact(DisplayName = "HLS 客户端下载播放列表与分片")]
    public async Task HlsClient_Download_FromLocalServer()
    {
        const String media = "#EXTM3U\n#EXT-X-TARGETDURATION:2\n#EXTINF:2.0,\nseg0.ts\n#EXT-X-ENDLIST\n";
        var segmentData = Enumerable.Range(0, 64).Select(i => (Byte)i).ToArray();

        using var server = new TestHttpServer();
        server.Add("/index.m3u8", System.Text.Encoding.UTF8.GetBytes(media), "application/vnd.apple.mpegurl");
        server.Add("/seg0.ts", segmentData, "video/mp2t");
        server.Start();

        using var client = new HlsClient(new Uri(server.BaseUri, "index.m3u8"));
        var playlist = await client.LoadPlaylistAsync();

        Assert.Single(playlist.Segments);
        Assert.True(playlist.IsEndList);

        var data = await client.DownloadSegmentAsync(playlist.Segments[0]);
        Assert.Equal(segmentData, data);
        Assert.Empty(client.GetNewSegments());
    }

    [Fact(DisplayName = "HLS 客户端对主列表自动选择首个变体")]
    public async Task HlsClient_MasterPlaylist_SelectsFirstVariant()
    {
        const String master = "#EXTM3U\n#EXT-X-STREAM-INF:BANDWIDTH=1000\nv1/index.m3u8\n";
        const String media = "#EXTM3U\n#EXT-X-TARGETDURATION:2\n#EXTINF:2.0,\nseg0.ts\n#EXT-X-ENDLIST\n";

        using var server = new TestHttpServer();
        server.Add("/master.m3u8", System.Text.Encoding.UTF8.GetBytes(master));
        server.Add("/v1/index.m3u8", System.Text.Encoding.UTF8.GetBytes(media));
        server.Start();

        using var client = new HlsClient(new Uri(server.BaseUri, "master.m3u8"));
        var playlist = await client.LoadPlaylistAsync();

        Assert.False(playlist.IsMaster);
        Assert.Single(playlist.Segments);
        Assert.EndsWith("/v1/index.m3u8", client.PlaylistUri.ToString());
    }
}

/// <summary>最小化 HTTP 服务器，用于 HLS 测试（随机端口，避免依赖外部服务）</summary>
internal sealed class TestHttpServer : IDisposable
{
    private readonly System.Net.Sockets.TcpListener _listener;
    private readonly Dictionary<String, (Byte[] Body, String ContentType)> _routes = new();
    private readonly CancellationTokenSource _cts = new();
    private Task _loop;

    public TestHttpServer()
    {
        _listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        _listener.Start();
        var port = ((System.Net.IPEndPoint)_listener.LocalEndpoint).Port;
        BaseUri = new Uri($"http://127.0.0.1:{port}/");
    }

    public Uri BaseUri { get; }

    public void Add(String path, Byte[] body, String contentType = "application/octet-stream") => _routes[path] = (body, contentType);

    public void Start() => _loop = Task.Run(AcceptLoopAsync);

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            System.Net.Sockets.TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync();
            }
            catch
            {
                return;
            }

            _ = Task.Run(() => HandleAsync(client));
        }
    }

    private async Task HandleAsync(System.Net.Sockets.TcpClient client)
    {
        using var _ = client;
        using var stream = client.GetStream();

        var buffer = new Byte[2048];
        var read = await stream.ReadAsync(buffer, 0, buffer.Length);
        var request = System.Text.Encoding.ASCII.GetString(buffer, 0, read);
        var firstLine = request.Split('\r')[0].Split(' ');
        var path = firstLine.Length > 1 ? firstLine[1] : "/";

        if (_routes.TryGetValue(path, out var route))
        {
            var header = $"HTTP/1.1 200 OK\r\nContent-Type: {route.ContentType}\r\nContent-Length: {route.Body.Length}\r\nConnection: close\r\n\r\n";
            var headerBytes = System.Text.Encoding.ASCII.GetBytes(header);
            await stream.WriteAsync(headerBytes, 0, headerBytes.Length);
            await stream.WriteAsync(route.Body, 0, route.Body.Length);
        }
        else
        {
            var notFound = System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(notFound, 0, notFound.Length);
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _listener.Stop(); } catch { }
        try { _loop?.Wait(2000); } catch { }
        _cts.Dispose();
    }
}

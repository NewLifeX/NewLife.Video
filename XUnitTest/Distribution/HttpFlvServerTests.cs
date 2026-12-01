using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Distribution;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using Xunit;

namespace XUnitTest.Distribution;

public class HttpFlvServerTests
{
    private static Byte[] AnnexB(params Byte[][] nals)
    {
        using var ms = new MemoryStream();
        foreach (var nal in nals)
        {
            ms.Write([0x00, 0x00, 0x00, 0x01], 0, 4);
            ms.Write(nal, 0, nal.Length);
        }
        return ms.ToArray();
    }

    private static (Byte[] Key, Byte[] P) CreateFrames()
    {
        var sps = new Byte[] { 0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80 };
        var pps = new Byte[] { 0x68, 0xCE, 0x3C, 0x80 };
        var idr = new Byte[] { 0x65, 0x88, 0x84, 0x00 };
        return (AnnexB(sps, pps, idr), AnnexB([0x41, 0x9A, 0x00]));
    }

    private static async Task PublishLoopAsync(StreamHub hub, Byte[] key, Byte[] p, CancellationToken cancellationToken)
    {
        var pts = 0L;
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                hub.Publish("cam", new VPacket(new ArrayPacket(key), VideoTypes.H264) { PTS = pts, IsKeyFrame = true });
                pts += 40;
                hub.Publish("cam", new VPacket(new ArrayPacket(p), VideoTypes.H264) { PTS = pts });
                pts += 40;
                await Task.Delay(50, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
    }

    [Fact(DisplayName = "HTTP-FLV 返回 FLV 流")]
    public async Task Get_LiveFlv_ReturnsFlvStream()
    {
        var (key, p) = CreateFrames();
        using var hub = new StreamHub();
        hub.RegisterStream("cam");
        hub.Publish("cam", new VPacket(new ArrayPacket(key), VideoTypes.H264) { IsKeyFrame = true });

        using var server = new HttpFlvServer(hub, 0);
        server.Start();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var publisher = Task.Run(() => PublishLoopAsync(hub, key, p, cts.Token), cts.Token);

        using var client = new HttpClient();
        using var response = await client.GetAsync($"http://127.0.0.1:{server.Port}/live/cam.flv", HttpCompletionOption.ResponseHeadersRead, cts.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("video/x-flv", response.Content.Headers.ContentType?.MediaType);

        using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        var header = new Byte[3];
        await ReadAtLeastAsync(stream, header, cts.Token);

        Assert.Equal((Byte)'F', header[0]);
        Assert.Equal((Byte)'L', header[1]);
        Assert.Equal((Byte)'V', header[2]);
    }

    [Fact(DisplayName = "HTTP-FLV 未知流返回 404")]
    public async Task Get_UnknownStream_Returns404()
    {
        using var hub = new StreamHub();
        using var server = new HttpFlvServer(hub, 0);
        server.Start();

        using var client = new HttpClient();
        using var response = await client.GetAsync($"http://127.0.0.1:{server.Port}/live/missing.flv");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact(DisplayName = "HTTP-FLV OPTIONS 返回 CORS")]
    public async Task Options_ReturnsCors()
    {
        using var hub = new StreamHub();
        using var server = new HttpFlvServer(hub, 0);
        server.Start();

        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, $"http://127.0.0.1:{server.Port}/live/cam.flv");
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Contains("*", values);
    }

    [Fact(DisplayName = "WebSocket-FLV 返回 FLV 头")]
    public async Task WebSocket_ReturnsFlvHeader()
    {
        var (key, p) = CreateFrames();
        using var hub = new StreamHub();
        hub.RegisterStream("cam");
        hub.Publish("cam", new VPacket(new ArrayPacket(key), VideoTypes.H264) { IsKeyFrame = true });

        using var server = new WebSocketFlvServer(hub, 0);
        server.Start();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var publisher = Task.Run(() => PublishLoopAsync(hub, key, p, cts.Token), cts.Token);

        using var ws = new ClientWebSocket();
        await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{server.Port}/ws-live/cam"), cts.Token);

        var buffer = new Byte[8192];
        var result = await ws.ReceiveAsync(buffer, cts.Token);

        Assert.Equal(WebSocketMessageType.Binary, result.MessageType);
        Assert.True(result.Count >= 3);
        Assert.Equal((Byte)'F', buffer[0]);
        Assert.Equal((Byte)'L', buffer[1]);
        Assert.Equal((Byte)'V', buffer[2]);

        ws.Abort();
    }

    private static async Task ReadAtLeastAsync(Stream stream, Byte[] buffer, CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer, offset, buffer.Length - offset, cancellationToken);
            if (read <= 0) throw new EndOfStreamException();
            offset += read;
        }
    }
}

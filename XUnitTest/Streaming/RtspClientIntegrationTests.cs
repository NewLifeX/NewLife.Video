using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Streaming;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace XUnitTest.Streaming;

public class RtspClientIntegrationTests
{
    [Fact(DisplayName = "RTSP 客户端完成 Digest 鉴权并读取完整帧")]
    public async Task RtspClient_DigestAndInterleavedFrame()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(async () => await RunFakeServerAsync(listener));

        using var client = new RtspClient($"rtsp://127.0.0.1:{port}/stream", "user", "pass")
        {
            Transport = RtspTransport.TcpInterleaved,
        };

        Assert.True(await client.ConnectAsync());
        await client.OptionsAsync();
        await client.DescribeAsync();

        Assert.Equal(VideoTypes.H264, client.VideoCodec);
        Assert.NotNull(client.VideoTrack);
        Assert.Equal("H264", client.VideoTrack.EncodingName);

        await client.SetupAsync();
        await client.PlayAsync();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var frame = await client.ReadFrameAsync(cts.Token);

        Assert.NotNull(frame);
        Assert.True(frame.IsKeyFrame);
        Assert.Equal(new Byte[] { 0, 0, 0, 1, 0x65, 0x88, 0x84, 0x00 }, frame.Data.ToArray());

        client.Dispose();
        listener.Stop();
        await serverTask;
    }

    private static async Task RunFakeServerAsync(TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync();
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
        using var writer = new StreamWriter(stream, Encoding.ASCII, 1024, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };

        try
        {
            while (true)
            {
                var requestLine = await reader.ReadLineAsync();
                if (requestLine == null) break;

                var headers = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
                String line;
                while (!String.IsNullOrEmpty(line = await reader.ReadLineAsync()))
                {
                    var colon = line.IndexOf(':');
                    if (colon > 0) headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
                }

                var method = requestLine.Split(' ')[0];
                var cseq = headers.TryGetValue("CSeq", out var value) ? value : "1";

                switch (method)
                {
                    case "OPTIONS":
                        WriteResponse(writer, 200, cseq, null, null);
                        break;

                    case "DESCRIBE":
                        if (!headers.ContainsKey("Authorization"))
                            WriteResponse(writer, 401, cseq, "WWW-Authenticate: Digest realm=\"test\", nonce=\"abc123\", qop=\"auth\"", null);
                        else
                            WriteResponse(writer, 200, cseq, "Content-Type: application/sdp",
                                "v=0\r\nm=video 0 RTP/AVP 96\r\na=rtpmap:96 H264/90000\r\na=control:track1\r\n");
                        break;

                    case "SETUP":
                        WriteResponse(writer, 200, cseq, "Session: 12345678; timeout=60\r\nTransport: RTP/AVP/TCP;unicast;interleaved=0-1", null);
                        break;

                    case "PLAY":
                        WriteResponse(writer, 200, cseq, "Session: 12345678", null);
                        await SendInterleavedFrameAsync(stream);
                        break;

                    case "TEARDOWN":
                        return;
                }
            }
        }
        catch
        {
            // 测试结束或连接关闭
        }
    }

    private static void WriteResponse(StreamWriter writer, Int32 status, String cseq, String extraHeaders, String body)
    {
        var content = body ?? "";
        writer.WriteLine($"RTSP/1.0 {status} {(status == 200 ? "OK" : "Unauthorized")}");
        writer.WriteLine($"CSeq: {cseq}");
        if (!String.IsNullOrEmpty(extraHeaders)) writer.WriteLine(extraHeaders);
        writer.WriteLine($"Content-Length: {Encoding.ASCII.GetByteCount(content)}");
        writer.WriteLine();
        if (content.Length > 0) writer.Write(content);
        writer.Flush();
    }

    private static async Task SendInterleavedFrameAsync(NetworkStream stream)
    {
        var nal = new Byte[] { 0x65, 0x88, 0x84, 0x00 };
        var datagram = new Byte[12 + nal.Length];
        datagram[0] = 0x80;
        datagram[1] = 0x80 | 96; // marker + payload type
        datagram[2] = 0;
        datagram[3] = 1; // sequence
        datagram[4] = 0;
        datagram[5] = 0;
        datagram[6] = 0x5D;
        datagram[7] = 0xC0; // timestamp 24000
        Array.Copy(nal, 0, datagram, 12, nal.Length);

        var frame = new Byte[4 + datagram.Length];
        frame[0] = (Byte)'$';
        frame[1] = 0;
        frame[2] = (Byte)(datagram.Length >> 8);
        frame[3] = (Byte)datagram.Length;
        Array.Copy(datagram, 0, frame, 4, datagram.Length);

        await stream.WriteAsync(frame, 0, frame.Length);
        await stream.FlushAsync();
    }
}

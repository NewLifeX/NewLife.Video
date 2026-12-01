using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Distribution;
using NewLife.Video.Streaming;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace XUnitTest.Distribution;

public class EndToEndTests
{
    [Fact(DisplayName = "RTSP→StreamHub→HTTP-FLV 端到端")]
    public async Task RtspToHttpFlv_EndToEnd()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var rtspPort = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var serverTask = Task.Run(() => RunRtspServerAsync(listener, cts.Token), cts.Token);

        using var client = new RtspClient($"rtsp://127.0.0.1:{rtspPort}/stream")
        {
            Transport = RtspTransport.TcpInterleaved,
        };
        Assert.True(await client.ConnectAsync());
        await client.OptionsAsync();
        await client.DescribeAsync();
        await client.SetupAsync();
        await client.PlayAsync();

        using var hub = new StreamHub();
        hub.RegisterStream("cam");
        using var flvServer = new HttpFlvServer(hub, 0);
        flvServer.Start();

        var pump = Task.Run(async () =>
        {
            try
            {
                while (!cts.IsCancellationRequested)
                {
                    using var frame = await client.ReadFrameAsync(cts.Token);
                    if (frame == null) break;
                    hub.Publish("cam", frame);
                }
            }
            catch (OperationCanceledException) { }
        }, cts.Token);

        using var http = new HttpClient();
        using var response = await http.GetAsync($"http://127.0.0.1:{flvServer.Port}/live/cam.flv", HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        var header = new Byte[3];
        var offset = 0;
        while (offset < header.Length)
        {
            var read = await stream.ReadAsync(header, offset, header.Length - offset, cts.Token);
            if (read <= 0) throw new EndOfStreamException();
            offset += read;
        }

        Assert.Equal("FLV", Encoding.ASCII.GetString(header));

        cts.Cancel();
        client.Dispose();
        listener.Stop();
        try { await Task.WhenAll(pump, serverTask); } catch { }
    }

    private static async Task RunRtspServerAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync();
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
        using var writer = new StreamWriter(stream, Encoding.ASCII, 1024, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };

        try
        {
            while (!cancellationToken.IsCancellationRequested)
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
                        WriteResponse(writer, 200, cseq, "Content-Type: application/sdp",
                            "v=0\r\nm=video 0 RTP/AVP 96\r\na=rtpmap:96 H264/90000\r\na=control:track1\r\n");
                        break;
                    case "SETUP":
                        WriteResponse(writer, 200, cseq, "Session: 12345678\r\nTransport: RTP/AVP/TCP;unicast;interleaved=0-1", null);
                        break;
                    case "PLAY":
                        WriteResponse(writer, 200, cseq, "Session: 12345678", null);
                        _ = Task.Run(() => SendFramesAsync(stream, cancellationToken), cancellationToken);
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

    private static async Task SendFramesAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var sps = new Byte[] { 0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80 };
        var pps = new Byte[] { 0x68, 0xCE, 0x3C, 0x80 };
        var idr = new Byte[] { 0x65, 0x88, 0x84, 0x00 };
        var p = new Byte[] { 0x41, 0x9A, 0x00 };

        var sequence = 1;
        var timestamp = 90000U;
        var first = true;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (first)
                {
                    await SendRtpAsync(stream, sps, false, (UInt16)sequence++, timestamp, cancellationToken);
                    await SendRtpAsync(stream, pps, false, (UInt16)sequence++, timestamp, cancellationToken);
                    await SendRtpAsync(stream, idr, true, (UInt16)sequence++, timestamp, cancellationToken);
                    first = false;
                }
                else
                {
                    await SendRtpAsync(stream, p, true, (UInt16)sequence++, timestamp, cancellationToken);
                }

                timestamp += 3600;
                await Task.Delay(40, cancellationToken);
            }
            catch
            {
                break;
            }
        }
    }

    private static async Task SendRtpAsync(NetworkStream stream, Byte[] nal, Boolean marker, UInt16 sequence, UInt32 timestamp, CancellationToken cancellationToken)
    {
        var datagram = new Byte[12 + nal.Length];
        datagram[0] = 0x80;
        datagram[1] = (Byte)((marker ? 0x80 : 0) | 96);
        datagram[2] = (Byte)(sequence >> 8);
        datagram[3] = (Byte)sequence;
        datagram[4] = (Byte)(timestamp >> 24);
        datagram[5] = (Byte)(timestamp >> 16);
        datagram[6] = (Byte)(timestamp >> 8);
        datagram[7] = (Byte)timestamp;
        Array.Copy(nal, 0, datagram, 12, nal.Length);

        var frame = new Byte[4 + datagram.Length];
        frame[0] = (Byte)'$';
        frame[1] = 0;
        frame[2] = (Byte)(datagram.Length >> 8);
        frame[3] = (Byte)datagram.Length;
        Array.Copy(datagram, 0, frame, 4, datagram.Length);

        await stream.WriteAsync(frame, 0, frame.Length, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static void WriteResponse(StreamWriter writer, Int32 status, String cseq, String extraHeaders, String body)
    {
        var content = body ?? "";
        writer.WriteLine($"RTSP/1.0 {status} {(status == 200 ? "OK" : "Error")}");
        writer.WriteLine($"CSeq: {cseq}");
        if (!String.IsNullOrEmpty(extraHeaders)) writer.WriteLine(extraHeaders);
        writer.WriteLine($"Content-Length: {Encoding.ASCII.GetByteCount(content)}");
        writer.WriteLine();
        if (content.Length > 0) writer.Write(content);
        writer.Flush();
    }
}

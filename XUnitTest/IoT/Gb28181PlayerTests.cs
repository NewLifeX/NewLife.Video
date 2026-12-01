using NewLife.Data;
using NewLife.Video;
using NewLife.Video.IoT;
using NewLife.Video.MpegPs;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace XUnitTest.IoT;

public class Gb28181PlayerTests
{
    [Fact(DisplayName = "Gb28181Player 构造正确")]
    public void Constructor_Correct()
    {
        var player = new Gb28181Player("192.168.1.1", 5060, "34020000001110000001", "3402000000");
        Assert.Equal("34020000001110000001", player.DeviceId);
        Assert.False(player.IsPlaying);
    }

    [Fact(DisplayName = "Gb28181Player 接收 PS/RTP 并输出完整帧")]
    public async Task Play_ReceivesPsRtpFrame()
    {
        var sip = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var sipPort = ((IPEndPoint)sip.Client.LocalEndPoint).Port;
        var rtpPort = GetFreeUdpPort();

        var key = AnnexB(
            [0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80],
            [0x68, 0xCE, 0x3C, 0x80],
            [0x65, 0x88, 0x84, 0x00]);

        var serverTask = Task.Run(() => RunSipUasAsync(sip, rtpPort, key));

        using var player = new Gb28181Player("127.0.0.1", sipPort, "34020000001110000001", "3402000000");
        Assert.True(await player.PlayAsync(rtpPort));

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var frame = await player.ReadFrameAsync(cts.Token);

        Assert.NotNull(frame);
        Assert.True(frame.IsKeyFrame);
        Assert.Equal(VideoTypes.H264, frame.CodecType);
        Assert.Equal(key, frame.Data.ToArray());

        await player.StopAsync();
        sip.Dispose();
        await serverTask;
    }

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

    private static Int32 GetFreeUdpPort()
    {
        using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)client.Client.LocalEndPoint).Port;
    }

    private static async Task RunSipUasAsync(UdpClient sip, Int32 rtpPort, Byte[] keyFrame)
    {
        var remote = new IPEndPoint(IPAddress.Any, 0);
        var request = await sip.ReceiveAsync();
        remote = request.RemoteEndPoint;
        var text = Encoding.UTF8.GetString(request.Buffer);

        var via = GetSipHeader(text, "Via");
        var from = GetSipHeader(text, "From");
        var to = GetSipHeader(text, "To");
        var callId = GetSipHeader(text, "Call-ID");
        var cseq = GetSipHeader(text, "CSeq");

        var response = "SIP/2.0 200 OK\r\n" +
            $"Via: {via}\r\n" +
            $"From: {from}\r\n" +
            $"To: {to};tag=test\r\n" +
            $"Call-ID: {callId}\r\n" +
            $"CSeq: {cseq}\r\n" +
            "Content-Length: 0\r\n\r\n";
        var responseData = Encoding.UTF8.GetBytes(response);
        await sip.SendAsync(responseData, responseData.Length, remote);

        await sip.ReceiveAsync(); // ACK
        await Task.Delay(200);

        var muxer = new PsMuxer(VideoTypes.H264);
        var ps = muxer.WriteVideo(new VPacket(new ArrayPacket(keyFrame), VideoTypes.H264) { IsKeyFrame = true });

        var datagram = new Byte[12 + ps.Length];
        datagram[0] = 0x80;
        datagram[1] = 0x80 | 96;
        datagram[2] = 0;
        datagram[3] = 1;
        datagram[4] = 0;
        datagram[5] = 0x01;
        datagram[6] = 0x5D;
        datagram[7] = 0xC0;
        Array.Copy(ps, 0, datagram, 12, ps.Length);

        using var sender = new UdpClient();
        await sender.SendAsync(datagram, datagram.Length, new IPEndPoint(IPAddress.Loopback, rtpPort));
    }

    private static String GetSipHeader(String text, String name)
    {
        foreach (var line in text.Split('\n'))
        {
            var value = line.TrimEnd('\r');
            if (value.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase))
                return value[(name.Length + 1)..].Trim();
        }
        return "";
    }
}

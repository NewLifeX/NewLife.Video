using NewLife.Data;
using NewLife.Video.MpegPs;
using NewLife.Video.Streaming;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NewLife.Video.IoT;

/// <summary>GB/T 28181 实时点播客户端。通过 SIP INVITE 拉取视频流</summary>
/// <remarks>
/// 流程：SIP INVITE (携带 SDP) → 200 OK (设备 SDP) → ACK → RTP 视频流 → BYE。
/// 默认按国标常用 PS/90000 载荷解析；设备使用 H.264/90000 时可将 <see cref="UsePs"/> 设为 false。
/// <see cref="ReadFrameAsync"/> 返回完整 Annex B 视频帧。
/// </remarks>
public class Gb28181Player : IDisposable
{
    private readonly String _serverIp;
    private readonly Int32 _serverPort;
    private readonly String _deviceId;
    private readonly String _domain;
    private readonly Queue<VPacket> _frames = new();

    private UdpClient _rtpClient;
    private PsDemuxer _demuxer;
    private RtpFrameAssembler _assembler;
    private Int32 _cSeq;
    private String _callId;
    private String _fromTag;
    private String _toTag;
    private Boolean _playing;
    private Boolean _disposed;

    /// <summary>设备 ID</summary>
    public String DeviceId => _deviceId;

    /// <summary>是否正在播放</summary>
    public Boolean IsPlaying => _playing;

    /// <summary>是否使用 PS/90000 载荷。默认 true</summary>
    public Boolean UsePs { get; set; } = true;

    /// <summary>视频编码类型。尚未识别时返回 <see cref="VideoTypes.Unknown"/></summary>
    public VideoTypes VideoType => _demuxer?.VideoType ?? _assembler?.CodecType ?? VideoTypes.Unknown;

    /// <summary>创建国标点播客户端</summary>
    /// <param name="serverIp">SIP 服务器 IP</param>
    /// <param name="serverPort">SIP 服务器端口</param>
    /// <param name="deviceId">设备 ID</param>
    /// <param name="domain">SIP 域</param>
    public Gb28181Player(String serverIp, Int32 serverPort, String deviceId, String domain)
    {
        _serverIp = serverIp;
        _serverPort = serverPort;
        _deviceId = deviceId;
        _domain = domain;
    }

    /// <summary>开始拉流</summary>
    /// <param name="rtpPort">本地 RTP 接收端口</param>
    /// <returns>是否成功</returns>
    public async Task<Boolean> PlayAsync(Int32 rtpPort = 6000)
    {
        if (_playing) return true;

        while (_frames.Count > 0) _frames.Dequeue().Dispose();
        _demuxer = null;
        _assembler = null;

        _callId = $"{Guid.NewGuid():N}@{_domain}";
        _fromTag = Guid.NewGuid().ToString("N");
        _toTag = null;
        var sdp = BuildLocalSdp(rtpPort);
        var request = BuildInviteRequest(_callId, sdp);

        using var udp = new UdpClient();
        udp.Client.ReceiveTimeout = 500;
        var data = Encoding.UTF8.GetBytes(request);
        await udp.SendAsync(data, data.Length, _serverIp, _serverPort).ConfigureAwait(false);

        var responseText = await Task.Run(() => ReceiveSipResponse(udp, 5000)).ConfigureAwait(false);
        if (responseText == null || !responseText.Contains("200 OK")) return false;

        _toTag = GetSipParameter(GetSipHeader(responseText, "To"), "tag");
        var ack = BuildAckRequest(_callId);
        var ackData = Encoding.UTF8.GetBytes(ack);
        await udp.SendAsync(ackData, ackData.Length, _serverIp, _serverPort).ConfigureAwait(false);

        _rtpClient = new UdpClient(rtpPort);
        _rtpClient.Client.ReceiveTimeout = 1000;

        if (UsePs)
            _demuxer = new PsDemuxer();
        else
            _assembler = new RtpFrameAssembler(VideoTypes.H264);

        _playing = true;
        return true;
    }

    /// <summary>接收一个视频帧</summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>视频数据包；停止或取消时返回 null</returns>
    public async Task<VPacket> ReadFrameAsync(CancellationToken cancellationToken = default)
    {
        if (_frames.Count > 0) return _frames.Dequeue();
        if (!_playing || _rtpClient == null) return null;

        var client = _rtpClient;
        while (_playing && !cancellationToken.IsCancellationRequested)
        {
            Byte[] data;
            try
            {
                data = await Task.Run(() =>
                {
                    var remote = new IPEndPoint(IPAddress.Any, 0);
                    return client.Receive(ref remote);
                }, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (ObjectDisposedException)
            {
                return null;
            }
            catch (SocketException)
            {
                continue;
            }

            try
            {
                var header = RtpHeader.Parse(data);
                var payload = data.AsSpan(header.PayloadOffset, header.PayloadLength);

                if (_demuxer != null)
                {
                    var frames = _demuxer.Write(payload);
                    foreach (var item in frames)
                    {
                        if (item.Kind == PsStreamKind.Video)
                            _frames.Enqueue(new VPacket(new ArrayPacket(item.Data), item.VideoType)
                            {
                                PTS = item.PtsMs,
                                DTS = item.Dts / 90,
                                IsKeyFrame = item.IsKeyFrame,
                            });
                    }

                    if (header.Marker && _demuxer.HasPendingFrame)
                    {
                        var last = _demuxer.Flush();
                        if (last != null)
                            _frames.Enqueue(new VPacket(new ArrayPacket(last.Data), last.VideoType)
                            {
                                PTS = last.PtsMs,
                                DTS = last.Dts / 90,
                                IsKeyFrame = last.IsKeyFrame,
                            });
                    }
                }
                else if (_assembler != null)
                {
                    var frame = _assembler.Push(data.AsSpan(header.PayloadOffset, header.PayloadLength));
                    if (frame != null) _frames.Enqueue(frame);
                }
            }
            catch
            {
                // 忽略非法 RTP 包，继续接收
            }

            if (_frames.Count > 0) return _frames.Dequeue();
        }

        return null;
    }

    /// <summary>停止播放</summary>
    public async Task StopAsync()
    {
        if (!_playing) return;
        _playing = false;

        try { _rtpClient?.Close(); } catch { }
        _rtpClient = null;

        if (_callId == null) return;

        using var udp = new UdpClient();
        var bye = BuildByeRequest(_callId);
        var data = Encoding.UTF8.GetBytes(bye);
        try
        {
            await udp.SendAsync(data, data.Length, _serverIp, _serverPort).ConfigureAwait(false);
        }
        catch { }
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try { StopAsync().GetAwaiter().GetResult(); } catch { }
        try { _rtpClient?.Dispose(); } catch { }

        while (_frames.Count > 0) _frames.Dequeue().Dispose();
    }

    private String BuildLocalSdp(Int32 rtpPort)
    {
        var encoding = UsePs ? "PS/90000" : "H264/90000";
        return "v=0\r\n" +
            $"o={_deviceId} 0 0 IN IP4 {_serverIp}\r\n" +
            "s=Play\r\n" +
            "c=IN IP4 0.0.0.0\r\n" +
            "t=0 0\r\n" +
            $"m=video {rtpPort} RTP/AVP 96\r\n" +
            $"a=rtpmap:96 {encoding}\r\n" +
            "a=recvonly\r\n";
    }

    private String BuildInviteRequest(String callId, String sdp)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"INVITE sip:{_deviceId}@{_domain} SIP/2.0");
        sb.AppendLine($"Via: SIP/2.0/UDP {_serverIp}:{_serverPort};branch=z9hG4bK{Guid.NewGuid():N}");
        sb.AppendLine($"From: <sip:{_deviceId}@{_domain}>;tag={_fromTag}");
        sb.AppendLine($"To: <sip:{_deviceId}@{_domain}>");
        sb.AppendLine($"Call-ID: {callId}");
        sb.AppendLine($"CSeq: {_cSeq++} INVITE");
        sb.AppendLine($"Contact: <sip:{_deviceId}@{_serverIp}:{_serverPort}>");
        sb.AppendLine("Max-Forwards: 70");
        sb.AppendLine("Subject: Play");
        sb.AppendLine("Content-Type: application/sdp");
        sb.AppendLine($"Content-Length: {sdp.Length}");
        sb.AppendLine();
        sb.Append(sdp);
        return sb.ToString();
    }

    private String BuildAckRequest(String callId)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"ACK sip:{_deviceId}@{_domain} SIP/2.0");
        sb.AppendLine($"Via: SIP/2.0/UDP {_serverIp}:{_serverPort};branch=z9hG4bK{Guid.NewGuid():N}");
        sb.AppendLine($"From: <sip:{_deviceId}@{_domain}>;tag={_fromTag}");
        sb.AppendLine($"To: <sip:{_deviceId}@{_domain}>{(String.IsNullOrEmpty(_toTag) ? "" : $";tag={_toTag}")}");
        sb.AppendLine($"Call-ID: {callId}");
        sb.AppendLine($"CSeq: {_cSeq} ACK");
        sb.AppendLine("Content-Length: 0");
        sb.AppendLine();
        return sb.ToString();
    }

    private String BuildByeRequest(String callId)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"BYE sip:{_deviceId}@{_domain} SIP/2.0");
        sb.AppendLine($"Via: SIP/2.0/UDP {_serverIp}:{_serverPort};branch=z9hG4bK{Guid.NewGuid():N}");
        sb.AppendLine($"From: <sip:{_deviceId}@{_domain}>;tag={_fromTag}");
        sb.AppendLine($"To: <sip:{_deviceId}@{_domain}>{(String.IsNullOrEmpty(_toTag) ? "" : $";tag={_toTag}")}");
        sb.AppendLine($"Call-ID: {callId}");
        sb.AppendLine($"CSeq: {_cSeq++} BYE");
        sb.AppendLine("Content-Length: 0");
        sb.AppendLine();
        return sb.ToString();
    }

    private static String ReceiveSipResponse(UdpClient udp, Int32 timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        var buffer = new Byte[8192];
        EndPoint remote = new IPEndPoint(IPAddress.Any, 0);

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var length = udp.Client.ReceiveFrom(buffer, ref remote);
                var text = Encoding.UTF8.GetString(buffer, 0, length);
                if (text.Contains("100 Trying")) continue;
                return text;
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { return null; }
        }

        return null;
    }

    private static String GetSipHeader(String text, String name)
    {
        if (String.IsNullOrEmpty(text)) return null;

        foreach (var line in text.Split('\n'))
        {
            var value = line.TrimEnd('\r');
            if (value.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase))
                return value[(name.Length + 1)..].Trim();
        }
        return null;
    }

    private static String GetSipParameter(String value, String name)
    {
        if (String.IsNullOrEmpty(value)) return null;

        var index = value.IndexOf(name + "=", StringComparison.OrdinalIgnoreCase);
        if (index < 0) return null;

        index += name.Length + 1;
        var end = value.IndexOfAny([';', ' ', '\r', '\n'], index);
        if (end < 0) end = value.Length;
        return value[index..end].Trim();
    }
}

using NewLife.Data;
using NewLife.Log;
using NewLife.Video.MpegPs;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NewLife.Video.Streaming;

/// <summary>RTSP 传输方式</summary>
public enum RtspTransport
{
    /// <summary>RTP over UDP（默认）</summary>
    Udp,

    /// <summary>RTP over TCP interleaved</summary>
    TcpInterleaved,
}

/// <summary>RTSP 客户端。实现 RTSP 信令、SDP 解析、Digest/Basic 鉴权与 RTP 组帧</summary>
/// <remarks>
/// 流程：OPTIONS → DESCRIBE → SETUP → PLAY → (RTP/PS) → TEARDOWN。
/// 支持 RTP over UDP 与 TCP interleaved；<see cref="ReadFrameAsync"/> 返回完整 Annex B 视频帧。
/// 对 GB/T 28181 常见的 PS/90000 载荷自动启用 MPEG-PS 解封装。
/// </remarks>
public class RtspClient : IDisposable
{
    private readonly String _url;
    private readonly String _host;
    private readonly Int32 _port;
    private readonly String _userName;
    private readonly String _password;

    private TcpClient _tcpClient;
    private NetworkStream _networkStream;
    private UdpClient _rtpClient;
    private UdpClient _rtcpClient;
    private CancellationTokenSource _receiveCts;
    private Task _receiveTask;

    private Int32 _cSeq = 1;
    private String _sessionId;
    private String _sdp;
    private RtspSdp _sdpInfo;
    private RtspMediaTrack _videoTrack;
    private RtpFrameAssembler _assembler;
    private PsDemuxer _psDemuxer;
    private String _challenge;
    private Int32 _nonceCount;

    private readonly ConcurrentQueue<VPacket> _frames = new();
    private readonly SemaphoreSlim _frameSignal = new(0);
    private readonly MemoryStream _leftover = new();
    private Boolean _disposed;

    /// <summary>RTSP URL</summary>
    public String Url => _url;

    /// <summary>是否已连接</summary>
    public Boolean IsConnected => !_disposed && (_tcpClient?.Connected ?? false);

    /// <summary>SDP 描述</summary>
    public String Sdp => _sdp;

    /// <summary>解析后的 SDP</summary>
    public RtspSdp SdpInfo => _sdpInfo;

    /// <summary>媒体轨列表</summary>
    public IReadOnlyList<RtspMediaTrack> Tracks => _sdpInfo?.Tracks ?? [];

    /// <summary>视频轨</summary>
    public RtspMediaTrack VideoTrack => _videoTrack;

    /// <summary>视频编码类型</summary>
    public VideoTypes VideoCodec => _videoTrack?.VideoType ?? _assembler?.CodecType ?? VideoTypes.Unknown;

    /// <summary>传输方式，默认 UDP</summary>
    public RtspTransport Transport { get; set; } = RtspTransport.Udp;

    /// <summary>视频 RTP 端口（UDP 模式）</summary>
    public Int32 VideoRtpPort { get; private set; }

    /// <summary>创建 RTSP 客户端</summary>
    /// <param name="url">RTSP URL</param>
    /// <param name="userName">用户名，可覆盖 URL 中的凭证</param>
    /// <param name="password">密码</param>
    public RtspClient(String url, String userName = null, String password = null)
    {
        if (url == null) throw new ArgumentNullException(nameof(url));
        if (!url.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(L.T("The RTSP URL must start with rtsp://."), nameof(url));

        _url = url;
        var uri = new Uri(url);
        _host = uri.Host;
        _port = uri.IsDefaultPort ? 554 : uri.Port;

        if (!String.IsNullOrEmpty(uri.UserInfo))
        {
            var parts = uri.UserInfo.Split([':'], 2);
            _userName = userName ?? Uri.UnescapeDataString(parts[0]);
            _password = password ?? (parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : null);
        }
        else
        {
            _userName = userName;
            _password = password;
        }
    }

    /// <summary>连接到 RTSP 服务器</summary>
    public async Task<Boolean> ConnectAsync()
    {
        try
        {
            _tcpClient = new TcpClient();
            await _tcpClient.ConnectAsync(_host, _port).ConfigureAwait(false);
            _networkStream = _tcpClient.GetStream();
            _networkStream.ReadTimeout = 5000;
            _networkStream.WriteTimeout = 5000;
            _leftover.SetLength(0);
            return true;
        }
        catch (Exception ex)
        {
            VideoLog.Write(LogLevel.Warn, "[RTSP]", "Connection failed: {0}", ex.Message);
            return false;
        }
    }

    /// <summary>发送 OPTIONS 请求</summary>
    public Task<String> OptionsAsync() => SendRequestWithAuthAsync("OPTIONS", _url, null);

    /// <summary>发送 DESCRIBE 请求并解析 SDP</summary>
    public async Task<String> DescribeAsync()
    {
        var response = await SendRequestWithAuthAsync("DESCRIBE", _url, "Accept: application/sdp").ConfigureAwait(false);
        _sdp = ExtractSdp(response);
        _sdpInfo = RtspSdp.Parse(_sdp);
        _videoTrack = _sdpInfo.VideoTrack;

        if (_videoTrack != null && _videoTrack.IsPs)
        {
            _psDemuxer = new PsDemuxer();
        }
        else if (_videoTrack != null && (_videoTrack.VideoType == VideoTypes.H264 || _videoTrack.VideoType == VideoTypes.H265))
        {
            _assembler = new RtpFrameAssembler(_videoTrack.VideoType, _videoTrack.ClockRate)
            {
                ParameterSets = _videoTrack.BuildAnnexBParameterSets(),
            };
        }

        return response;
    }

    /// <summary>发送 SETUP 请求（视频轨）</summary>
    public async Task<String> SetupAsync()
    {
        var uri = ResolveTrackUri(_videoTrack?.Control);
        String transport;
        if (Transport == RtspTransport.Udp)
        {
            _rtpClient = new UdpClient(0);
            _rtpClient.Client.ReceiveTimeout = 1000;
            VideoRtpPort = ((IPEndPoint)_rtpClient.Client.LocalEndPoint).Port;
            try
            {
                _rtcpClient = new UdpClient(VideoRtpPort + 1);
            }
            catch
            {
                _rtcpClient = null;
            }
            transport = $"RTP/AVP;unicast;client_port={VideoRtpPort}-{VideoRtpPort + 1}";
        }
        else
        {
            transport = "RTP/AVP/TCP;unicast;interleaved=0-1";
        }

        var response = await SendRequestWithAuthAsync("SETUP", uri, $"Transport: {transport}").ConfigureAwait(false);
        ParseSetupResponse(response);
        return response;
    }

    /// <summary>发送 PLAY 请求并启动接收</summary>
    public async Task<String> PlayAsync()
    {
        var response = await SendRequestWithAuthAsync("PLAY", _url, "Range: npt=0.000-").ConfigureAwait(false);
        if (response.Contains(" 200 ") || response.Contains(" 200\r"))
        {
            _receiveCts = new CancellationTokenSource();
            var token = _receiveCts.Token;
            _receiveTask = Transport == RtspTransport.Udp
                ? Task.Run(() => UdpReceiveLoop(token), CancellationToken.None)
                : Task.Run(() => TcpReceiveLoop(token), CancellationToken.None);
        }
        return response;
    }

    /// <summary>发送 TEARDOWN 请求</summary>
    public async Task<String> TeardownAsync()
    {
        StopReceive();

        if (_networkStream == null) return String.Empty;

        var request = BuildRequest("TEARDOWN", _url, null);
        var data = Encoding.ASCII.GetBytes(request);
        try
        {
            await _networkStream.WriteAsync(data, 0, data.Length).ConfigureAwait(false);
        }
        catch { }
        return String.Empty;
    }

    /// <summary>读取一个完整视频帧</summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>视频帧；连接关闭或取消时返回 null</returns>
    public async Task<VPacket> ReadFrameAsync(CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested && !_disposed)
        {
            try
            {
                await _frameSignal.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (ObjectDisposedException)
            {
                return null;
            }

            if (_frames.TryDequeue(out var frame)) return frame;
        }

        return null;
    }

    #region 接收

    private void UdpReceiveLoop(CancellationToken cancellationToken)
    {
        var remote = new IPEndPoint(IPAddress.Any, 0);
        while (!cancellationToken.IsCancellationRequested && _rtpClient != null)
        {
            try
            {
                var data = _rtpClient.Receive(ref remote);
                PushRtp(data, 0, data.Length);
            }
            catch (SocketException)
            {
                if (cancellationToken.IsCancellationRequested) break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                VideoLog.Write(LogLevel.Warn, "[RTSP]", "RTP receive failed: {0}", ex.Message);
                break;
            }
        }
    }

    private async Task TcpReceiveLoop(CancellationToken cancellationToken)
    {
        var header = new Byte[4];
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (!await ReadExactAsync(header, 0, 4, cancellationToken).ConfigureAwait(false)) break;

                if (header[0] != (Byte)'$')
                {
                    await SkipRtspMessageAsync(header, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                var length = (header[2] << 8) | header[3];
                if (length <= 0 || length > 4 * 1024 * 1024) break;

                var payload = new Byte[length];
                if (!await ReadExactAsync(payload, 0, length, cancellationToken).ConfigureAwait(false)) break;

                PushRtp(payload, 0, payload.Length);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                VideoLog.Write(LogLevel.Warn, "[RTSP]", "Interleaved receive failed: {0}", ex.Message);
                break;
            }
        }
    }

    private void PushRtp(Byte[] data, Int32 offset, Int32 count)
    {
        try
        {
            if (_psDemuxer != null)
            {
                var header = RtpHeader.Parse(data.AsSpan(offset, count));
                var payload = data.AsSpan(offset + header.PayloadOffset, header.PayloadLength);
                var frames = _psDemuxer.Write(payload);
                foreach (var item in frames)
                {
                    if (item.Kind == PsStreamKind.Video)
                        EnqueueFrame(new VPacket(new ArrayPacket(item.Data), item.VideoType)
                        {
                            PTS = item.PtsMs,
                            DTS = item.Dts / 90,
                            IsKeyFrame = item.IsKeyFrame,
                        });
                }

                if (header.Marker && _psDemuxer.HasPendingFrame)
                {
                    var last = _psDemuxer.Flush();
                    if (last != null)
                        EnqueueFrame(new VPacket(new ArrayPacket(last.Data), last.VideoType)
                        {
                            PTS = last.PtsMs,
                            DTS = last.Dts / 90,
                            IsKeyFrame = last.IsKeyFrame,
                        });
                }
            }
            else if (_assembler != null)
            {
                var frame = _assembler.Push(data.AsSpan(offset, count));
                if (frame != null) EnqueueFrame(frame);
            }
        }
        catch (Exception ex)
        {
            VideoLog.Write(LogLevel.Warn, "[RTSP]", "RTP parse failed: {0}", ex.Message);
        }
    }

    private void EnqueueFrame(VPacket frame)
    {
        if (_disposed)
        {
            frame.Dispose();
            return;
        }

        _frames.Enqueue(frame);
        _frameSignal.Release();
    }

    private void StopReceive()
    {
        try { _receiveCts?.Cancel(); } catch { }
        try { _receiveTask?.Wait(1000); } catch { }
        _receiveCts?.Dispose();
        _receiveCts = null;
        _receiveTask = null;

        try { _rtpClient?.Dispose(); } catch { }
        try { _rtcpClient?.Dispose(); } catch { }
        _rtpClient = null;
        _rtcpClient = null;
    }

    #endregion

    #region 信令

    private async Task<String> SendRequestWithAuthAsync(String method, String uri, String extraHeaders)
    {
        var response = await SendRawAsync(BuildRequest(method, uri, extraHeaders)).ConfigureAwait(false);
        if (response.Contains(" 401 ") && !String.IsNullOrEmpty(_userName))
        {
            var challenge = GetHeader(response, "WWW-Authenticate");
            if (!String.IsNullOrEmpty(challenge))
            {
                _challenge = challenge;
                response = await SendRawAsync(BuildRequest(method, uri, extraHeaders)).ConfigureAwait(false);
            }
        }
        return response;
    }

    private async Task<String> SendRawAsync(String request)
    {
        if (_networkStream == null) throw new InvalidOperationException(L.T("Not connected."));

        var data = Encoding.ASCII.GetBytes(request);
        await _networkStream.WriteAsync(data, 0, data.Length).ConfigureAwait(false);
        return await ReadResponseAsync().ConfigureAwait(false);
    }

    private async Task<String> ReadResponseAsync()
    {
        var buffer = new Byte[8192];
        using var ms = new MemoryStream();
        var headerEnd = -1;
        var contentLength = 0;

        while (true)
        {
            var read = await ReadWithTimeoutAsync(buffer, 0, buffer.Length, 5000).ConfigureAwait(false);
            if (read <= 0) break;

            ms.Write(buffer, 0, read);
            var text = Encoding.ASCII.GetString(ms.GetBuffer(), 0, (Int32)ms.Length);

            if (headerEnd < 0)
            {
                headerEnd = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (headerEnd >= 0) contentLength = ParseContentLength(text);
            }

            if (headerEnd >= 0 && ms.Length >= headerEnd + 4 + contentLength) break;
            if (ms.Length > 4 * 1024 * 1024) break;
        }

        var responseLength = headerEnd >= 0 ? headerEnd + 4 + contentLength : (Int32)ms.Length;
        if (ms.Length > responseLength)
        {
            // 服务器的响应与后续 RTP interleaved 数据可能被合并到同一次读取中；
            // 多出的字节留给接收循环，避免丢帧。
            _leftover.SetLength(0);
            _leftover.Position = 0;
            _leftover.Write(ms.GetBuffer(), responseLength, (Int32)ms.Length - responseLength);
            _leftover.Position = 0;
        }

        return Encoding.ASCII.GetString(ms.GetBuffer(), 0, Math.Min(responseLength, (Int32)ms.Length));
    }

    private async Task<Int32> ReadWithTimeoutAsync(Byte[] buffer, Int32 offset, Int32 count, Int32 timeoutMs)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        try
        {
            return await _networkStream.ReadAsync(buffer, offset, count, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return 0;
        }
    }

    private async Task<Boolean> ReadExactAsync(Byte[] buffer, Int32 offset, Int32 count, CancellationToken cancellationToken)
    {
        var total = 0;

        var remaining = _leftover.Length - _leftover.Position;
        if (remaining > 0)
        {
            var read = _leftover.Read(buffer, offset, Math.Min(count, (Int32)remaining));
            total += read;
            if (_leftover.Position >= _leftover.Length)
            {
                _leftover.SetLength(0);
                _leftover.Position = 0;
            }
        }

        while (total < count)
        {
            var read = await _networkStream.ReadAsync(buffer, offset + total, count - total, cancellationToken).ConfigureAwait(false);
            if (read <= 0) return false;
            total += read;
        }
        return true;
    }

    private async Task SkipRtspMessageAsync(Byte[] first, CancellationToken cancellationToken)
    {
        // 已读取 4 字节，继续读取直到响应头结束；丢弃内容
        var buffer = new Byte[1024];
        var builder = new StringBuilder();
        builder.Append(Encoding.ASCII.GetString(first));

        while (!builder.ToString().Contains("\r\n\r\n"))
        {
            var read = await _networkStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
            if (read <= 0) return;
            builder.Append(Encoding.ASCII.GetString(buffer, 0, read));
            if (builder.Length > 64 * 1024) return;
        }

        var contentLength = ParseContentLength(builder.ToString());
        var bodyRead = 0;
        while (bodyRead < contentLength)
        {
            var read = await _networkStream.ReadAsync(buffer, 0, Math.Min(buffer.Length, contentLength - bodyRead), cancellationToken).ConfigureAwait(false);
            if (read <= 0) return;
            bodyRead += read;
        }
    }

    private String BuildRequest(String method, String uri, String extraHeaders)
    {
        var builder = new StringBuilder();
        builder.Append($"{method} {uri} RTSP/1.0\r\n");
        builder.Append($"CSeq: {_cSeq++}\r\n");
        builder.Append("User-Agent: NewLife.Video\r\n");
        if (_sessionId != null && method != "SETUP")
            builder.Append($"Session: {_sessionId}\r\n");
        if (!String.IsNullOrEmpty(_challenge) && !String.IsNullOrEmpty(_userName))
        {
            var authorization = RtspAuth.CreateAuthorization(_userName, _password ?? "", method, uri, _challenge, ref _nonceCount);
            if (!String.IsNullOrEmpty(authorization)) builder.Append($"Authorization: {authorization}\r\n");
        }
        if (!String.IsNullOrEmpty(extraHeaders)) builder.Append(extraHeaders).Append("\r\n");
        builder.Append("\r\n");
        return builder.ToString();
    }

    private void ParseSetupResponse(String response)
    {
        var session = GetHeader(response, "Session");
        if (!String.IsNullOrEmpty(session))
        {
            var semicolon = session.IndexOf(';');
            _sessionId = semicolon > 0 ? session[..semicolon].Trim() : session.Trim();
        }

        var transport = GetHeader(response, "Transport");
        if (!String.IsNullOrEmpty(transport))
        {
            var index = transport.IndexOf("server_port=", StringComparison.OrdinalIgnoreCase);
            if (index >= 0)
            {
                index += 12;
                var end = transport.IndexOfAny(['-', ';', '\r', '\n'], index);
                if (end < 0) end = transport.Length;
                if (Int32.TryParse(transport[index..end], out var port)) VideoRtpPort = port;
            }
        }
    }

    private String ResolveTrackUri(String control)
    {
        if (String.IsNullOrEmpty(control)) return _url;
        if (control.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase)) return control;

        return _url.TrimEnd('/') + "/" + control.TrimStart('/');
    }

    private static String ExtractSdp(String response)
    {
        var index = response.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        return index < 0 ? null : response[(index + 4)..].Trim();
    }

    private static Int32 ParseContentLength(String response)
    {
        var value = GetHeader(response, "Content-Length");
        return Int32.TryParse(value, out var length) ? length : 0;
    }

    private static String GetHeader(String response, String name)
    {
        var lines = response.Split('\n');
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd('\r');
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            if (line[..colon].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                return line[(colon + 1)..].Trim();
        }
        return null;
    }

    #endregion

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try { StopReceive(); } catch { }
        try { _networkStream?.Dispose(); } catch { }
        try { _tcpClient?.Dispose(); } catch { }
        try { _leftover.Dispose(); } catch { }

        while (_frames.TryDequeue(out var frame)) frame.Dispose();
        _frameSignal.Release();
        _frameSignal.Dispose();
    }
}

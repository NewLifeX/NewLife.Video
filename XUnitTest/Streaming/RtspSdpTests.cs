using NewLife.Video;
using NewLife.Video.Streaming;
using Xunit;

namespace XUnitTest.Streaming;

public class RtspSdpTests
{
    [Fact(DisplayName = "解析 H.264 SDP 与参数集")]
    public void Parse_H264()
    {
        var sdp = """
            v=0
            o=- 0 0 IN IP4 127.0.0.1
            s=Media
            m=video 0 RTP/AVP 96
            a=rtpmap:96 H264/90000
            a=fmtp:96 packetization-mode=1; sprop-parameter-sets=Z0IAHqtAgA==,aM48gA==
            a=control:track1
            """;

        var result = RtspSdp.Parse(sdp);
        var track = result.VideoTrack;

        Assert.NotNull(track);
        Assert.Equal(96, track.PayloadType);
        Assert.Equal("H264", track.EncodingName);
        Assert.Equal(90000, track.ClockRate);
        Assert.Equal("track1", track.Control);
        Assert.Equal(VideoTypes.H264, track.VideoType);
        Assert.NotNull(track.Sps);
        Assert.NotNull(track.Pps);
        Assert.True(track.BuildAnnexBParameterSets().Length > 8);
    }

    [Fact(DisplayName = "解析 H.265 SDP 与 VPS/SPS/PPS")]
    public void Parse_H265()
    {
        var sdp = """
            m=video 0 RTP/AVP 97
            a=rtpmap:97 H265/90000
            a=fmtp:97 sprop-vps=QAEMAf//AWAAAAMAkAAAAwAAAwB4; sprop-sps=QgEBAWAAAAMAkAAAAwAAAwB4; sprop-pps=RAHAcLBEQA==
            a=control:track2
            """;

        var result = RtspSdp.Parse(sdp);
        var track = result.VideoTrack;

        Assert.NotNull(track);
        Assert.Equal(VideoTypes.H265, track.VideoType);
        Assert.NotNull(track.Vps);
        Assert.NotNull(track.Sps);
        Assert.NotNull(track.Pps);
    }

    [Fact(DisplayName = "解析 PS 与音频轨")]
    public void Parse_PsAndAudio()
    {
        var sdp = """
            m=video 0 RTP/AVP 96
            a=rtpmap:96 PS/90000
            a=control:track1
            m=audio 0 RTP/AVP 8
            a=rtpmap:8 PCMA/8000
            a=control:track2
            """;

        var result = RtspSdp.Parse(sdp);

        Assert.True(result.VideoTrack.IsPs);
        Assert.True(result.VideoTrack.IsVideo);
        Assert.Equal("PCMA", result.AudioTrack.EncodingName);
        Assert.Equal(8000, result.AudioTrack.ClockRate);
    }

    [Fact(DisplayName = "空 SDP 不抛异常")]
    public void Parse_Empty_NoThrow()
    {
        Assert.Empty(RtspSdp.Parse(null).Tracks);
        Assert.Empty(RtspSdp.Parse("").Tracks);
        Assert.Empty(RtspSdp.Parse("invalid line").Tracks);
    }
}

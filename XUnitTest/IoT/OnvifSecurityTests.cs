using NewLife.Video.IoT;
using Xunit;

namespace XUnitTest.IoT;

public class OnvifSecurityTests
{
    [Fact(DisplayName = "WS-UsernameToken 头包含用户名、摘要、Nonce 与创建时间")]
    public void BuildUsernameToken_ContainsFields()
    {
        var xml = OnvifSecurity.BuildUsernameToken("admin", "secret");

        Assert.Contains("<Username>admin</Username>", xml);
        Assert.Contains("PasswordDigest", xml);
        Assert.Contains("<Nonce", xml);
        Assert.Contains("<Created", xml);
    }

    [Fact(DisplayName = "PasswordDigest 符合 SHA1(nonce+created+password) 规则")]
    public void ComputePasswordDigest_MatchesFormula()
    {
        var nonce = new Byte[] { 1, 2, 3, 4 };
        const String created = "2026-12-01T00:00:00.000Z";

        var digest = OnvifSecurity.ComputePasswordDigest(nonce, created, "pw");

        // 手工计算参考值
        var buffer = new List<Byte>(nonce);
        buffer.AddRange(System.Text.Encoding.UTF8.GetBytes(created));
        buffer.AddRange(System.Text.Encoding.UTF8.GetBytes("pw"));
        using var sha1 = System.Security.Cryptography.SHA1.Create();
        var expected = Convert.ToBase64String(sha1.ComputeHash(buffer.ToArray()));

        Assert.Equal(expected, digest);
    }

    [Fact(DisplayName = "SOAP 注入鉴权头；无凭据时不注入")]
    public void WrapSoap_WithAndWithoutCredentials()
    {
        const String body = "<GetProfiles xmlns=\"http://www.onvif.org/ver10/media/wsdl\"/>";

        var withAuth = OnvifSecurity.WrapSoap(body, "user", "pass");
        Assert.Contains("Security", withAuth);
        Assert.Contains(body, withAuth);

        var noAuth = OnvifSecurity.WrapSoap(body, null, null);
        Assert.Equal(body, noAuth);
    }

    [Fact(DisplayName = "构建 HTTP Basic 授权头")]
    public void BuildBasicHeader_Works()
    {
        var header = OnvifSecurity.BuildBasicHeader("admin", "pass");

        Assert.Equal("Basic " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("admin:pass")), header);
    }

    [Fact(DisplayName = "解析 Digest 质询并构建授权头")]
    public void DigestChallenge_AndHeader()
    {
        const String challenge = "Digest realm=\"IP Camera\", nonce=\"abc123\", qop=\"auth\", algorithm=MD5, opaque=\"op1\"";

        var p = OnvifSecurity.ParseDigestChallenge(challenge);
        Assert.Equal("IP Camera", p["realm"]);
        Assert.Equal("abc123", p["nonce"]);
        Assert.Equal("auth", p["qop"]);

        var header = OnvifSecurity.BuildDigestHeader(challenge, "admin", "pass", "POST", "/onvif/media_service");
        Assert.NotNull(header);
        Assert.StartsWith("Digest ", header);
        Assert.Contains("username=\"admin\"", header);
        Assert.Contains("nonce=\"abc123\"", header);
        Assert.Contains("qop=auth", header);
        Assert.Contains("opaque=\"op1\"", header);
        Assert.Contains("response=\"", header);
    }

    [Fact(DisplayName = "非 Digest 质询不构建授权头")]
    public void Digest_NonDigest_ReturnsNull()
    {
        Assert.Empty(OnvifSecurity.ParseDigestChallenge("Basic realm=\"x\""));
        Assert.Null(OnvifSecurity.BuildDigestHeader("Basic realm=\"x\"", "a", "b", "GET", "/"));
        Assert.Null(OnvifSecurity.BuildDigestHeader(null, "a", "b", "GET", "/"));
    }
}

public class OnvifEventClientTests
{
    [Fact(DisplayName = "订阅报文包含拉取点订阅与鉴权头")]
    public void BuildSubscribeSoap_ContainsBody()
    {
        using var client = new OnvifEventClient("http://192.168.1.10/onvif/events", "admin", "pass");

        var soap = client.BuildSubscribeSoap(30);

        Assert.Contains("CreatePullPointSubscription", soap);
        Assert.Contains("PT30M", soap);
        Assert.Contains("Security", soap);
    }

    [Fact(DisplayName = "拉取报文包含超时与条数限制")]
    public void BuildPullMessagesSoap_ContainsParams()
    {
        using var client = new OnvifEventClient("http://192.168.1.10/onvif/events");

        var soap = client.BuildPullMessagesSoap(3, 5);

        Assert.Contains("PullMessages", soap);
        Assert.Contains("PT3S", soap);
        Assert.Contains("<MessageLimit>5</MessageLimit>", soap);
    }

    [Fact(DisplayName = "解析订阅响应中的 SubscriptionReference 地址")]
    public void ParseSubscriptionUrl_Works()
    {
        const String xml = """
            <s:Envelope xmlns:s="http://www.w3.org/2003/05/soap-envelope">
              <s:Body>
                <CreatePullPointSubscriptionResponse xmlns="http://www.onvif.org/ver10/events/wsdl">
                  <SubscriptionReference>
                    <a:Address xmlns:a="http://www.w3.org/2005/08/addressing">http://192.168.1.10/onvif/subscription/1</a:Address>
                  </SubscriptionReference>
                </CreatePullPointSubscriptionResponse>
              </s:Body>
            </s:Envelope>
            """;

        Assert.Equal("http://192.168.1.10/onvif/subscription/1", OnvifEventClient.ParseSubscriptionUrl(xml));
        Assert.Null(OnvifEventClient.ParseSubscriptionUrl(""));
    }

    [Fact(DisplayName = "解析移动侦测事件主题与数据")]
    public void ParseEvents_MotionAlarm()
    {
        const String xml = """
            <s:Envelope xmlns:s="http://www.w3.org/2003/05/soap-envelope">
              <s:Body>
                <PullMessagesResponse xmlns="http://www.onvif.org/ver10/events/wsdl">
                  <NotificationMessage>
                    <Topic Dialect="http://www.onvif.org/ver10/tev/topicExpression/ConcreteSet">tns1:VideoSource/MotionAlarm</Topic>
                    <Message xmlns:tt="http://www.onvif.org/ver10/schema">
                      <tt:Source><tt:SimpleItem Name="Source" Value="VideoSource_1"/></tt:Source>
                      <tt:Data><tt:SimpleItem Name="State" Value="true"/></tt:Data>
                      <tt:MessageDescription><tt:UtcTime>2026-12-01T10:00:00Z</tt:UtcTime></tt:MessageDescription>
                    </Message>
                  </NotificationMessage>
                </PullMessagesResponse>
              </s:Body>
            </s:Envelope>
            """;

        var events = OnvifEventClient.ParseEvents(xml);

        Assert.Single(events);
        Assert.True(events[0].IsMotion);
        Assert.Equal("VideoSource_1", events[0].Source["Source"]);
        Assert.Equal("true", events[0].Data["State"]);
    }

    [Fact(DisplayName = "未订阅直接拉取抛异常")]
    public async Task PullBeforeSubscribe_Throws()
    {
        using var client = new OnvifEventClient("http://192.168.1.10/onvif/events");

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.PullMessagesAsync());
    }
}

public class Gb28181XmlTests
{
    [Fact(DisplayName = "构建目录查询报文")]
    public void BuildCatalogQuery_Works()
    {
        var xml = Gb28181Xml.BuildCatalogQuery("34020000001320000001", 7);

        Assert.Contains("<CmdType>Catalog</CmdType>", xml);
        Assert.Contains("<SN>7</SN>", xml);
        Assert.Contains("<DeviceID>34020000001320000001</DeviceID>", xml);
        Assert.StartsWith("<?xml", xml);
    }

    [Fact(DisplayName = "解析目录响应")]
    public void ParseCatalog_Works()
    {
        const String xml = """
            <Response>
              <CmdType>Catalog</CmdType>
              <SN>1</SN>
              <DeviceID>34020000001320000001</DeviceID>
              <SumNum>2</SumNum>
              <DeviceList Num="2">
                <Item>
                  <DeviceID>34020000001320000002</DeviceID>
                  <Name>通道一</Name>
                  <Manufacturer>NewLife</Manufacturer>
                  <Model>NC-1</Model>
                  <CivilCode>340200</CivilCode>
                  <Address>测试地址</Address>
                  <Status>ON</Status>
                </Item>
              </DeviceList>
            </Response>
            """;

        var items = Gb28181Xml.ParseCatalog(xml);

        Assert.Single(items);
        Assert.Equal("34020000001320000002", items[0].DeviceId);
        Assert.Equal("通道一", items[0].Name);
        Assert.True(items[0].IsOnline);
    }

    [Fact(DisplayName = "构建 PTZ 指令位与速度")]
    public void BuildPtzCommand_Bits()
    {
        var up = Gb28181Xml.BuildPtzCommand(up: true, speed: 0x80);
        Assert.Equal(0x08, up[0]);
        Assert.Equal(0x80, up[2]);

        var zoom = Gb28181Xml.BuildPtzCommand(zoomIn: true, zoomSpeed: 0x20);
        Assert.Equal(0x20, zoom[0]);
        Assert.Equal(0x20, zoom[3]);

        var right = Gb28181Xml.BuildPtzCommand(right: true, up: true, speed: 0x10);
        Assert.Equal(0x09, right[0]);
        Assert.Equal(0x10, right[1]);
        Assert.Equal(0x10, right[2]);

        Assert.All(Gb28181Xml.BuildPtzStop(), b => Assert.Equal(0, b));
    }

    [Fact(DisplayName = "构建 PTZ 控制报文并校验指令长度")]
    public void BuildPtzControl_Works()
    {
        var xml = Gb28181Xml.BuildPtzControl("34020000001320000002", Gb28181Xml.BuildPtzCommand(up: true), 3);

        Assert.Contains("<CmdType>DeviceControl</CmdType>", xml);
        Assert.Contains("<PTZCmd>0800400000000000</PTZCmd>", xml);

        Assert.Throws<ArgumentException>(() => Gb28181Xml.BuildPtzControl("x", new Byte[4]));
    }

    [Fact(DisplayName = "构建设备信息与状态查询报文")]
    public void BuildDeviceQueries_Work()
    {
        Assert.Contains("<CmdType>DeviceInfo</CmdType>", Gb28181Xml.BuildDeviceInfoQuery("d1"));
        Assert.Contains("<CmdType>DeviceStatus</CmdType>", Gb28181Xml.BuildDeviceStatusQuery("d1"));
    }

    [Fact(DisplayName = "解析设备信息与在线状态")]
    public void ParseDeviceInfoAndStatus()
    {
        const String info = """
            <Response><CmdType>DeviceInfo</CmdType><DeviceID>d1</DeviceID><DeviceName>枪机</DeviceName><Manufacturer>NewLife</Manufacturer></Response>
            """;
        var dict = Gb28181Xml.ParseDeviceInfo(info);
        Assert.Equal("枪机", dict["DeviceName"]);
        Assert.Equal("NewLife", dict["Manufacturer"]);

        const String status = "<Response><CmdType>DeviceStatus</CmdType><Online>ONLINE</Online></Response>";
        Assert.True(Gb28181Xml.ParseDeviceOnline(status));
        Assert.False(Gb28181Xml.ParseDeviceOnline("<Response><Online>OFFLINE</Online></Response>"));
    }

    [Fact(DisplayName = "解析报文头类型与序号")]
    public void TryParseHeader_Works()
    {
        Assert.True(Gb28181Xml.TryParseHeader("<Response><CmdType>Catalog</CmdType><SN>9</SN></Response>", out var cmd, out var sn));
        Assert.Equal("Catalog", cmd);
        Assert.Equal(9, sn);

        Assert.False(Gb28181Xml.TryParseHeader("not xml", out _, out _));
        Assert.False(Gb28181Xml.TryParseHeader("", out _, out _));
    }
}

public class Gb28181PlaybackTests
{
    [Fact(DisplayName = "构建录像检索报文")]
    public void BuildRecordInfoQuery_Works()
    {
        var xml = Gb28181Playback.BuildRecordInfoQuery(
            "34020000001320000002",
            new DateTime(2026, 12, 1, 0, 0, 0),
            new DateTime(2026, 12, 1, 1, 0, 0));

        Assert.Contains("<CmdType>RecordInfo</CmdType>", xml);
        Assert.Contains("<StartTime>2026-12-01T00:00:00</StartTime>", xml);
        Assert.Contains("<EndTime>2026-12-01T01:00:00</EndTime>", xml);
    }

    [Fact(DisplayName = "解析录像检索响应")]
    public void ParseRecordInfo_Works()
    {
        const String xml = """
            <Response>
              <CmdType>RecordInfo</CmdType>
              <DeviceList>
                <Item>
                  <DeviceID>34020000001320000002</DeviceID>
                  <Name>录像1</Name>
                  <StartTime>2026-12-01T00:00:00</StartTime>
                  <EndTime>2026-12-01T00:30:00</EndTime>
                  <Type>time</Type>
                </Item>
              </DeviceList>
            </Response>
            """;

        var items = Gb28181Playback.ParseRecordInfo(xml);

        Assert.Single(items);
        Assert.Equal("录像1", items[0].Name);
        Assert.Equal(1800, items[0].Duration);
    }

    [Fact(DisplayName = "构建回放 SDP 包含 Playback 与时间区间")]
    public void BuildPlaybackSdp_Works()
    {
        var sdp = Gb28181Playback.BuildPlaybackSdp(
            "0000001234", "192.168.1.100", 20000,
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 1, 0, 30, 0, DateTimeKind.Utc), 2);

        Assert.Contains("s=Playback", sdp);
        Assert.Contains("m=video 20000 RTP/AVP 96", sdp);
        Assert.Contains("y=0000001234", sdp);
        Assert.Contains("a=downloadspeed:2", sdp);
        Assert.Contains("a=rtpmap:96 PS/90000", sdp);
    }

    [Fact(DisplayName = "构建 MANSRTSP 控制报文")]
    public void BuildManSrtsp_Works()
    {
        Assert.Contains("PAUSE RTSP/1.0", Gb28181Playback.BuildPause());
        Assert.Contains("PLAY RTSP/1.0", Gb28181Playback.BuildPlay());
        Assert.Contains("Scale: 2.0", Gb28181Playback.BuildScale(2));
        Assert.Contains("Range: npt=", Gb28181Playback.BuildSeek(DateTime.UtcNow));
    }
}

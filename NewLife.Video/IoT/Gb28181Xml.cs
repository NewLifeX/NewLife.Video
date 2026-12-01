using System.Text;
using System.Xml.Linq;

namespace NewLife.Video.IoT;

/// <summary>GB/T 28181 目录项</summary>
public class GbCatalogItem
{
    /// <summary>设备编码</summary>
    public String DeviceId { get; set; }

    /// <summary>设备名称</summary>
    public String Name { get; set; }

    /// <summary>厂商</summary>
    public String Manufacturer { get; set; }

    /// <summary>型号</summary>
    public String Model { get; set; }

    /// <summary>归属</summary>
    public String Owner { get; set; }

    /// <summary>父设备编码</summary>
    public String Parental { get; set; }

    /// <summary>行政区划</summary>
    public String CivilCode { get; set; }

    /// <summary>安装地址</summary>
    public String Address { get; set; }

    /// <summary>状态（ON/OFF/UNKNOWN）</summary>
    public String Status { get; set; }

    /// <summary>是否在线</summary>
    public Boolean IsOnline => String.Equals(Status, "ON", StringComparison.OrdinalIgnoreCase);
}

/// <summary>GB/T 28181 录像项</summary>
public class GbRecordItem
{
    /// <summary>设备编码</summary>
    public String DeviceId { get; set; }

    /// <summary>录像名称</summary>
    public String Name { get; set; }

    /// <summary>开始时间</summary>
    public DateTime StartTime { get; set; }

    /// <summary>结束时间</summary>
    public DateTime EndTime { get; set; }

    /// <summary>录像类型（time/alarm/manual）</summary>
    public String Type { get; set; }

    /// <summary>持续时长（秒）</summary>
    public Int64 Duration => (Int64)Math.Max(0, (EndTime - StartTime).TotalSeconds);
}

/// <summary>GB/T 28181 MANSCDP 报文构建与解析。覆盖目录查询、设备信息/状态、PTZ 控制</summary>
/// <remarks>
/// 报文采用 MANSCDP XML（国标附录 A），经 SIP MESSAGE 承载。
/// 本类只负责 XML 与 PTZ 指令编解码，SIP 传输由调用方或 <see cref="Gb28181Registrar"/> 负责。
/// </remarks>
public static class Gb28181Xml
{
    /// <summary>构建目录查询报文</summary>
    /// <param name="deviceId">设备编码</param>
    /// <param name="sn">消息序号</param>
    /// <returns>MANSCDP XML</returns>
    public static String BuildCatalogQuery(String deviceId, Int32 sn = 1) => WrapXml($@"<Query>
<CmdType>Catalog</CmdType>
<SN>{sn}</SN>
<DeviceID>{deviceId}</DeviceID>
</Query>");

    /// <summary>构建设备信息查询报文</summary>
    /// <param name="deviceId">设备编码</param>
    /// <param name="sn">消息序号</param>
    /// <returns>MANSCDP XML</returns>
    public static String BuildDeviceInfoQuery(String deviceId, Int32 sn = 1) => WrapXml($@"<Query>
<CmdType>DeviceInfo</CmdType>
<SN>{sn}</SN>
<DeviceID>{deviceId}</DeviceID>
</Query>");

    /// <summary>构建设备状态查询报文</summary>
    /// <param name="deviceId">设备编码</param>
    /// <param name="sn">消息序号</param>
    /// <returns>MANSCDP XML</returns>
    public static String BuildDeviceStatusQuery(String deviceId, Int32 sn = 1) => WrapXml($@"<Query>
<CmdType>DeviceStatus</CmdType>
<SN>{sn}</SN>
<DeviceID>{deviceId}</DeviceID>
</Query>");

    /// <summary>构建 PTZ 控制报文</summary>
    /// <param name="deviceId">通道编码</param>
    /// <param name="ptzCommand">8 字节 PTZ 指令（见 <see cref="BuildPtzCommand"/>）</param>
    /// <param name="sn">消息序号</param>
    /// <returns>MANSCDP XML</returns>
    /// <exception cref="ArgumentException">指令长度不是 8 字节</exception>
    public static String BuildPtzControl(String deviceId, Byte[] ptzCommand, Int32 sn = 1)
    {
        if (ptzCommand == null || ptzCommand.Length != 8)
            throw new ArgumentException("PTZ command must be exactly 8 bytes.", nameof(ptzCommand));

        return WrapXml($@"<Control>
<CmdType>DeviceControl</CmdType>
<SN>{sn}</SN>
<DeviceID>{deviceId}</DeviceID>
<PTZCmd>{ToHex(ptzCommand)}</PTZCmd>
</Control>");
    }

    /// <summary>构建 8 字节 PTZ 指令（GB/T 28181 附录 A.3）</summary>
    /// <param name="up">向上</param>
    /// <param name="down">向下</param>
    /// <param name="left">向左</param>
    /// <param name="right">向右</param>
    /// <param name="zoomIn">放大</param>
    /// <param name="zoomOut">缩小</param>
    /// <param name="speed">速度（0~255）</param>
    /// <param name="zoomSpeed">变倍速度（0~255）</param>
    /// <returns>8 字节指令</returns>
    public static Byte[] BuildPtzCommand(Boolean up = false, Boolean down = false, Boolean left = false, Boolean right = false,
        Boolean zoomIn = false, Boolean zoomOut = false, Byte speed = 0x40, Byte zoomSpeed = 0x40)
    {
        var cmd = new Byte[8];
        Byte code = 0;
        if (up) code |= 0x08;
        if (down) code |= 0x04;
        if (left) code |= 0x02;
        if (right) code |= 0x01;
        if (zoomIn) code |= 0x20;
        if (zoomOut) code |= 0x10;

        cmd[0] = code;
        cmd[1] = (Byte)(left || right ? speed : 0);
        cmd[2] = (Byte)(up || down ? speed : 0);
        cmd[3] = (Byte)(zoomIn || zoomOut ? zoomSpeed : 0);
        return cmd;
    }

    /// <summary>构建停止指令</summary>
    /// <returns>8 字节全零指令</returns>
    public static Byte[] BuildPtzStop() => new Byte[8];

    /// <summary>解析目录响应</summary>
    /// <param name="xml">MANSCDP XML</param>
    /// <returns>目录项列表</returns>
    public static IList<GbCatalogItem> ParseCatalog(String xml)
    {
        var list = new List<GbCatalogItem>();
        if (String.IsNullOrEmpty(xml)) return list;

        var doc = XDocument.Parse(xml);
        foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "Item"))
        {
            list.Add(new GbCatalogItem
            {
                DeviceId = GetValue(el, "DeviceID"),
                Name = GetValue(el, "Name"),
                Manufacturer = GetValue(el, "Manufacturer"),
                Model = GetValue(el, "Model"),
                Owner = GetValue(el, "Owner"),
                Parental = GetValue(el, "Parental"),
                CivilCode = GetValue(el, "CivilCode"),
                Address = GetValue(el, "Address"),
                Status = GetValue(el, "Status"),
            });
        }

        return list;
    }

    /// <summary>解析设备信息响应</summary>
    /// <param name="xml">MANSCDP XML</param>
    /// <returns>设备信息键值表（DeviceID/DeviceName/Manufacturer/Model/Firmware/Channel）</returns>
    public static Dictionary<String, String> ParseDeviceInfo(String xml)
    {
        var dict = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        if (String.IsNullOrEmpty(xml)) return dict;

        var doc = XDocument.Parse(xml);
        var response = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Response");
        if (response == null) return dict;

        foreach (var el in response.Elements())
            dict[el.Name.LocalName] = el.Value;

        return dict;
    }

    /// <summary>解析设备状态响应（Online/Status/Encode/Record 等）</summary>
    /// <param name="xml">MANSCDP XML</param>
    /// <returns>是否在线；无法解析返回 false</returns>
    public static Boolean ParseDeviceOnline(String xml)
    {
        if (String.IsNullOrEmpty(xml)) return false;

        var doc = XDocument.Parse(xml);
        var online = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Online");
        return String.Equals(online?.Value?.Trim(), "ONLINE", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>解析响应类型与消息序号</summary>
    /// <param name="xml">MANSCDP XML</param>
    /// <param name="cmdType">命令类型</param>
    /// <param name="sn">消息序号</param>
    /// <returns>解析成功返回 true</returns>
    public static Boolean TryParseHeader(String xml, out String cmdType, out Int32 sn)
    {
        cmdType = null;
        sn = 0;
        if (String.IsNullOrEmpty(xml)) return false;

        try
        {
            var doc = XDocument.Parse(xml);
            var cmd = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "CmdType");
            var snEl = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "SN");
            cmdType = cmd?.Value;
            sn = Int32.TryParse(snEl?.Value, out var value) ? value : 0;
            return cmdType != null;
        }
        catch
        {
            return false;
        }
    }

    private static String GetValue(XElement parent, String name) =>
        parent.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value;

    private static String ToHex(Byte[] data)
    {
        var sb = new StringBuilder(data.Length * 2);
        foreach (var b in data) sb.Append(b.ToString("X2"));
        return sb.ToString();
    }

    private static String WrapXml(String body) =>
        "<?xml version=\"1.0\" encoding=\"GB2312\"?>\n" + body;
}

/// <summary>GB/T 28181 历史回放。构建录像检索、回放 INVITE SDP 与 MANSRTSP 控制报文</summary>
public static class Gb28181Playback
{
    /// <summary>构建录像文件检索报文</summary>
    /// <param name="deviceId">通道编码</param>
    /// <param name="start">开始时间</param>
    /// <param name="end">结束时间</param>
    /// <param name="sn">消息序号</param>
    /// <returns>MANSCDP XML</returns>
    public static String BuildRecordInfoQuery(String deviceId, DateTime start, DateTime end, Int32 sn = 1) =>
        $"<?xml version=\"1.0\" encoding=\"GB2312\"?>\n<Query>\n<CmdType>RecordInfo</CmdType>\n<SN>{sn}</SN>\n<DeviceID>{deviceId}</DeviceID>\n<StartTime>{Format(start)}</StartTime>\n<EndTime>{Format(end)}</EndTime>\n<Secrecy>0</Secrecy>\n<Type>all</Type>\n</Query>";

    /// <summary>解析录像检索响应</summary>
    /// <param name="xml">MANSCDP XML</param>
    /// <returns>录像列表</returns>
    public static IList<GbRecordItem> ParseRecordInfo(String xml)
    {
        var list = new List<GbRecordItem>();
        if (String.IsNullOrEmpty(xml)) return list;

        var doc = XDocument.Parse(xml);
        foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "Item"))
        {
            var item = new GbRecordItem
            {
                DeviceId = el.Elements().FirstOrDefault(e => e.Name.LocalName == "DeviceID")?.Value,
                Name = el.Elements().FirstOrDefault(e => e.Name.LocalName == "Name")?.Value,
                Type = el.Elements().FirstOrDefault(e => e.Name.LocalName == "Type")?.Value,
            };

            var startText = el.Elements().FirstOrDefault(e => e.Name.LocalName == "StartTime")?.Value;
            var endText = el.Elements().FirstOrDefault(e => e.Name.LocalName == "EndTime")?.Value;
            if (DateTime.TryParse(startText, out var start)) item.StartTime = start;
            if (DateTime.TryParse(endText, out var end)) item.EndTime = end;

            list.Add(item);
        }

        return list;
    }

    /// <summary>构建回放 INVITE 的 SDP（媒体描述）</summary>
    /// <param name="ssrc">SSRC（10 位十进制）</param>
    /// <param name="mediaIp">媒体接收 IP</param>
    /// <param name="mediaPort">媒体接收端口</param>
    /// <param name="start">回放开始时间</param>
    /// <param name="end">回放结束时间</param>
    /// <param name="downloadSpeed">下载倍速（如 2 表示 2 倍速）</param>
    /// <returns>SDP 文本</returns>
    public static String BuildPlaybackSdp(String ssrc, String mediaIp, Int32 mediaPort, DateTime start, DateTime end, Double downloadSpeed = 1)
    {
        var sb = new StringBuilder();
        sb.Append("v=0\r\n");
        sb.Append($"o={ssrc} 0 0 IN IP4 {mediaIp}\r\n");
        sb.Append("s=Playback\r\n");
        sb.Append($"c=IN IP4 {mediaIp}\r\n");
        sb.Append("t=").Append(ToSeconds(start)).Append(' ').Append(ToSeconds(end)).Append("\r\n");
        sb.Append($"m=video {mediaPort} RTP/AVP 96\r\n");
        sb.Append("a=recvonly\r\n");
        sb.Append("a=rtpmap:96 PS/90000\r\n");
        sb.Append($"y={ssrc}\r\n");
        sb.Append("f=v/2/5/25/1/4000a/1/8/1\r\n");
        if (downloadSpeed > 0 && Math.Abs(downloadSpeed - 1) > 0.001)
            sb.Append($"a=downloadspeed:{downloadSpeed}\r\n");

        return sb.ToString();
    }

    /// <summary>构建 MANSRTSP 暂停报文</summary>
    /// <returns>MANSRTSP 请求文本</returns>
    public static String BuildPause() => BuildRtsp("PAUSE");

    /// <summary>构建 MANSRTSP 继续播放报文</summary>
    /// <returns>MANSRTSP 请求文本</returns>
    public static String BuildPlay() => BuildRtsp("PLAY");

    /// <summary>构建 MANSRTSP 倍速报文</summary>
    /// <param name="scale">倍速（正数快放，负数慢放）</param>
    /// <returns>MANSRTSP 请求文本</returns>
    public static String BuildScale(Double scale) => BuildRtsp("PLAY", $"Scale: {scale.ToString("0.0")}");

    /// <summary>构建 MANSRTSP 拖动报文</summary>
    /// <param name="position">目标时间</param>
    /// <returns>MANSRTSP 请求文本</returns>
    public static String BuildSeek(DateTime position) =>
        BuildRtsp("PLAY", $"Range: npt={ToSeconds(position)}-");

    private static String BuildRtsp(String method, String header = null)
    {
        var sb = new StringBuilder();
        sb.Append($"{method} RTSP/1.0\r\n");
        sb.Append("CSeq: 1\r\n");
        if (!String.IsNullOrEmpty(header)) sb.Append(header).Append("\r\n");
        sb.Append("\r\n");
        return sb.ToString();
    }

    private static String Format(DateTime time) => time.ToString("yyyy-MM-ddTHH:mm:ss");

    private static Int64 ToSeconds(DateTime time) =>
        (Int64)(time.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
}

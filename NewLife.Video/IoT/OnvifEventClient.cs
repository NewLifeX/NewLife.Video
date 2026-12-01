using System.Net.Http;
using System.Text;
using System.Xml.Linq;

namespace NewLife.Video.IoT;

/// <summary>ONVIF 事件项（Topic 与 Source/Data 键值）</summary>
public class OnvifEvent
{
    /// <summary>事件主题，如 tns1:VideoSource/MotionAlarm</summary>
    public String Topic { get; set; }

    /// <summary>事件时间</summary>
    public DateTime Time { get; set; }

    /// <summary>源信息（SimpleItem 键值）</summary>
    public Dictionary<String, String> Source { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>数据信息（SimpleItem 键值）</summary>
    public Dictionary<String, String> Data { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>是否为移动侦测事件</summary>
    public Boolean IsMotion => Topic?.Contains("MotionAlarm", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>是否为报警输入事件</summary>
    public Boolean IsAlarm => Topic?.Contains("Alarm", StringComparison.OrdinalIgnoreCase) == true && !IsMotion;

    /// <summary>是否为视频丢失事件</summary>
    public Boolean IsVideoLoss => Topic?.Contains("VideoLoss", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>字符串表示</summary>
    /// <returns>主题与时间</returns>
    public override String ToString() => $"{Topic} @ {Time:O}";
}

/// <summary>ONVIF 事件客户端。通过 PullPointSubscription 拉取移动侦测/报警/视频丢失事件</summary>
/// <remarks>
/// 流程：CreatePullPointSubscription 获取 SubscriptionReference 地址 → PullMessages 轮询 → 解析 NotificationMessage。
/// 需要鉴权时自动注入 WS-UsernameToken 头。
/// </remarks>
public class OnvifEventClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly String _username;
    private readonly String _password;
    private readonly String _serviceUrl;
    private Boolean _disposed;

    /// <summary>订阅地址（CreatePullPointSubscription 返回的 SubscriptionReference）</summary>
    public String SubscriptionUrl { get; private set; }

    /// <summary>创建事件客户端</summary>
    /// <param name="serviceUrl">事件服务地址（GetEventProperties/Subscribe 所在设备服务地址）</param>
    /// <param name="username">用户名</param>
    /// <param name="password">密码</param>
    /// <exception cref="ArgumentNullException">地址为空</exception>
    public OnvifEventClient(String serviceUrl, String username = null, String password = null)
    {
        _serviceUrl = serviceUrl ?? throw new ArgumentNullException(nameof(serviceUrl));
        _username = username;
        _password = password;
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
    }

    /// <summary>构建 CreatePullPointSubscription 的 SOAP 报文</summary>
    /// <param name="initialTerminationMinutes">初始订阅有效期（分钟）</param>
    /// <returns>SOAP Envelope</returns>
    public String BuildSubscribeSoap(Int32 initialTerminationMinutes = 60)
    {
        var body = $@"    <CreatePullPointSubscription xmlns=""http://www.onvif.org/ver10/events/wsdl"">
      <InitialTerminationTime>PT{initialTerminationMinutes}M</InitialTerminationTime>
    </CreatePullPointSubscription>";
        return OnvifSecurity.WrapSoap(body, _username, _password);
    }

    /// <summary>构建 PullMessages 的 SOAP 报文</summary>
    /// <param name="timeoutSeconds">等待超时（秒）</param>
    /// <param name="messageLimit">最大返回条数</param>
    /// <returns>SOAP Envelope</returns>
    public String BuildPullMessagesSoap(Int32 timeoutSeconds = 5, Int32 messageLimit = 10)
    {
        var body = $@"    <PullMessages xmlns=""http://www.onvif.org/ver10/events/wsdl"">
      <Timeout>PT{timeoutSeconds}S</Timeout>
      <MessageLimit>{messageLimit}</MessageLimit>
    </PullMessages>";
        return OnvifSecurity.WrapSoap(body, _username, _password);
    }

    /// <summary>创建拉取点订阅</summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>订阅地址</returns>
    public async Task<String> SubscribeAsync(CancellationToken cancellationToken = default)
    {
        var soap = BuildSubscribeSoap();
        var xml = await SendSoapAsync(_serviceUrl, soap, cancellationToken).ConfigureAwait(false);

        SubscriptionUrl = ParseSubscriptionUrl(xml);
        return SubscriptionUrl;
    }

    /// <summary>拉取事件消息</summary>
    /// <param name="timeoutSeconds">等待超时（秒）</param>
    /// <param name="messageLimit">最大返回条数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>事件列表</returns>
    /// <exception cref="InvalidOperationException">尚未订阅</exception>
    public async Task<IList<OnvifEvent>> PullMessagesAsync(Int32 timeoutSeconds = 5, Int32 messageLimit = 10, CancellationToken cancellationToken = default)
    {
        if (SubscriptionUrl == null) throw new InvalidOperationException(L.T("Call SubscribeAsync before PullMessagesAsync."));

        var soap = BuildPullMessagesSoap(timeoutSeconds, messageLimit);
        var xml = await SendSoapAsync(SubscriptionUrl, soap, cancellationToken).ConfigureAwait(false);
        return ParseEvents(xml);
    }

    /// <summary>解析 CreatePullPointSubscription 响应中的订阅地址</summary>
    /// <param name="xml">SOAP 响应</param>
    /// <returns>订阅地址；未找到返回 null</returns>
    public static String ParseSubscriptionUrl(String xml)
    {
        if (String.IsNullOrEmpty(xml)) return null;

        var doc = XDocument.Parse(xml);
        var address = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Address");
        return address?.Value;
    }

    /// <summary>解析 PullMessages 响应中的事件列表</summary>
    /// <param name="xml">SOAP 响应</param>
    /// <returns>事件列表</returns>
    public static IList<OnvifEvent> ParseEvents(String xml)
    {
        var list = new List<OnvifEvent>();
        if (String.IsNullOrEmpty(xml)) return list;

        var doc = XDocument.Parse(xml);
        foreach (var message in doc.Descendants().Where(e => e.Name.LocalName == "NotificationMessage"))
        {
            var topicEl = message.Elements().FirstOrDefault(e => e.Name.LocalName == "Topic");
            var evt = new OnvifEvent { Topic = topicEl?.Value };

            var timeEl = message.Descendants().FirstOrDefault(e => e.Name.LocalName == "UtcTime");
            if (timeEl != null && DateTime.TryParse(timeEl.Value, out var time)) evt.Time = time.ToUniversalTime();

            // Message 下的 Data 结构：Source/Data → SimpleItem
            var container = message.Descendants().FirstOrDefault(e => e.Name.LocalName is "Source" or "Data");
            foreach (var simple in message.Descendants().Where(e => e.Name.LocalName == "SimpleItem"))
            {
                var name = simple.Attribute("Name")?.Value;
                var value = simple.Attribute("Value")?.Value;
                if (name == null) continue;

                // Source 段与 Data 段通过父节点区分
                var parent = simple.Ancestors().FirstOrDefault(a => a.Name.LocalName is "Source" or "Data");
                if (parent?.Name.LocalName == "Source") evt.Source[name] = value;
                else evt.Data[name] = value;
            }

            _ = container;
            list.Add(evt);
        }

        return list;
    }

    private async Task<String> SendSoapAsync(String url, String soap, CancellationToken cancellationToken)
    {
        using var content = new StringContent(soap, Encoding.UTF8, "application/soap+xml");
        using var response = await _httpClient.PostAsync(url, content, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

#if NET5_0_OR_GREATER
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
#else
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
#endif
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _httpClient?.Dispose();
    }
}

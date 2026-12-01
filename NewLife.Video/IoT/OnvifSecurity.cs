using System.Security.Cryptography;
using System.Text;

namespace NewLife.Video.IoT;

/// <summary>ONVIF 鉴权方式</summary>
public enum OnvifAuthMode
{
    /// <summary>不鉴权</summary>
    None,

    /// <summary>WS-UsernameToken（SOAP 头）</summary>
    UsernameToken,

    /// <summary>HTTP Digest（401 质询）</summary>
    HttpDigest,

    /// <summary>HTTP Basic</summary>
    HttpBasic,
}

/// <summary>ONVIF 鉴权工具。生成 WS-UsernameToken SOAP 头、HTTP Digest/Basic 授权头并解析 401 质询</summary>
/// <remarks>
/// WS-UsernameToken 按 OASIS WSS 规范：PasswordDigest = Base64(SHA1(nonce + created + password))，
/// nonce 为 16 字节随机数并做 Base64；created 使用 UTC ISO8601。
/// HTTP Digest 支持 qop=auth（MD5），兼容绝大多数 ONVIF 设备。
/// </remarks>
public static class OnvifSecurity
{
    /// <summary>生成 WS-UsernameToken SOAP 头 XML 片段</summary>
    /// <param name="username">用户名</param>
    /// <param name="password">密码</param>
    /// <returns>wsse:Security 头片段</returns>
    /// <exception cref="ArgumentNullException">用户名或密码为空</exception>
    public static String BuildUsernameToken(String username, String password)
    {
        if (username == null) throw new ArgumentNullException(nameof(username));
        if (password == null) throw new ArgumentNullException(nameof(password));

        var nonce = new Byte[16];
#if NET5_0_OR_GREATER
        RandomNumberGenerator.Fill(nonce);
#else
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(nonce);
#endif
        var created = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        var digest = ComputePasswordDigest(nonce, created, password);
        var nonceBase64 = Convert.ToBase64String(nonce);

        return $@"<s:Header>
    <Security s:mustUnderstand=""1"" xmlns=""http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd"">
      <UsernameToken>
        <Username>{username}</Username>
        <Password Type=""http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-username-token-profile-1.0#PasswordDigest"">{digest}</Password>
        <Nonce EncodingType=""http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-soap-message-security-1.0#Base64Binary"">{nonceBase64}</Nonce>
        <Created xmlns=""http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-utility-1.0.xsd"">{created}</Created>
      </UsernameToken>
    </Security>
  </s:Header>";
    }

    /// <summary>计算 WS-UsernameToken 的 PasswordDigest</summary>
    /// <param name="nonce">随机数（原始字节）</param>
    /// <param name="created">创建时间（ISO8601 UTC）</param>
    /// <param name="password">明文密码</param>
    /// <returns>Base64(SHA1(nonce + created + password))</returns>
    public static String ComputePasswordDigest(Byte[] nonce, String created, String password)
    {
        if (nonce == null) throw new ArgumentNullException(nameof(nonce));
        if (created == null) throw new ArgumentNullException(nameof(created));
        if (password == null) throw new ArgumentNullException(nameof(password));

        var createdBytes = Encoding.UTF8.GetBytes(created);
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        var buffer = new Byte[nonce.Length + createdBytes.Length + passwordBytes.Length];
        Buffer.BlockCopy(nonce, 0, buffer, 0, nonce.Length);
        Buffer.BlockCopy(createdBytes, 0, buffer, nonce.Length, createdBytes.Length);
        Buffer.BlockCopy(passwordBytes, 0, buffer, nonce.Length + createdBytes.Length, passwordBytes.Length);

#if NET5_0_OR_GREATER
        var hash = SHA1.HashData(buffer);
#else
        using var sha1 = SHA1.Create();
        var hash = sha1.ComputeHash(buffer);
#endif
        return Convert.ToBase64String(hash);
    }

    /// <summary>为 SOAP 报文注入鉴权头</summary>
    /// <param name="body">s:Body 片段或完整 Envelope</param>
    /// <param name="username">用户名，为空时不鉴权</param>
    /// <param name="password">密码</param>
    /// <returns>带鉴权头的 SOAP Envelope</returns>
    public static String WrapSoap(String body, String username, String password)
    {
        if (username == null || password == null || username.Length == 0) return body;

        var header = BuildUsernameToken(username, password);
        return $@"<s:Envelope xmlns:s=""http://www.w3.org/2003/05/soap-envelope"">
  {header}
  <s:Body>
{body}
  </s:Body>
</s:Envelope>";
    }

    /// <summary>构建 HTTP Basic 授权头值</summary>
    /// <param name="username">用户名</param>
    /// <param name="password">密码</param>
    /// <returns>Authorization 头值</returns>
    public static String BuildBasicHeader(String username, String password)
    {
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
        return $"Basic {token}";
    }

    /// <summary>从 401 质询头解析 HTTP Digest 参数</summary>
    /// <param name="wwwAuthenticate">WWW-Authenticate 头值</param>
    /// <returns>参数表；不是 Digest 质询时返回空表</returns>
    public static Dictionary<String, String> ParseDigestChallenge(String wwwAuthenticate)
    {
        var dict = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        if (wwwAuthenticate == null) return dict;
        if (!wwwAuthenticate.StartsWith("Digest", StringComparison.OrdinalIgnoreCase)) return dict;

        var text = wwwAuthenticate.Substring(6);
        var inQuotes = false;
        var start = 0;
        for (var i = 0; i <= text.Length; i++)
        {
            var end = i == text.Length;
            if (!end && text[i] == '"') inQuotes = !inQuotes;
            if (end || (!inQuotes && text[i] == ','))
            {
                var pair = text.Substring(start, i - start).Trim();
                var idx = pair.IndexOf('=');
                if (idx > 0)
                {
                    var value = pair.Substring(idx + 1).Trim().Trim('"');
                    dict[pair.Substring(0, idx)] = value;
                }
                start = i + 1;
            }
        }

        return dict;
    }

    /// <summary>构建 HTTP Digest 授权头值（qop=auth）</summary>
    /// <param name="challenge">WWW-Authenticate 质询头值</param>
    /// <param name="username">用户名</param>
    /// <param name="password">密码</param>
    /// <param name="method">HTTP 方法</param>
    /// <param name="uri">请求 URI</param>
    /// <returns>Authorization 头值；质询非法时返回 null</returns>
    public static String BuildDigestHeader(String challenge, String username, String password, String method, String uri)
    {
        var p = ParseDigestChallenge(challenge);
        if (p.Count == 0) return null;
        if (!p.TryGetValue("realm", out var realm) || !p.TryGetValue("nonce", out var nonce)) return null;

        p.TryGetValue("qop", out var qop);
        p.TryGetValue("opaque", out var opaque);
        var algorithm = p.TryGetValue("algorithm", out var alg) ? alg : "MD5";

        var nc = "00000001";
        var cnonce = Guid.NewGuid().ToString("N").Substring(0, 8);

        var ha1 = Md5Hex($"{username}:{realm}:{password}");
        var ha2 = Md5Hex($"{method}:{uri}");

        String response;
        if (qop != null && qop.Contains("auth"))
            response = Md5Hex($"{ha1}:{nonce}:{nc}:{cnonce}:{qop}:{ha2}");
        else
            response = Md5Hex($"{ha1}:{nonce}:{ha2}");

        var sb = new StringBuilder();
        sb.Append($"Digest username=\"{username}\", realm=\"{realm}\", nonce=\"{nonce}\", uri=\"{uri}\", response=\"{response}\", algorithm={algorithm}");
        if (qop != null && qop.Contains("auth")) sb.Append($", qop={qop}, nc={nc}, cnonce=\"{cnonce}\"");
        if (!String.IsNullOrEmpty(opaque)) sb.Append($", opaque=\"{opaque}\"");
        return sb.ToString();
    }

    /// <summary>计算 MD5 小写十六进制串</summary>
    /// <param name="text">输入文本</param>
    /// <returns>32 位小写十六进制</returns>
    public static String Md5Hex(String text)
    {
        var bytes = Encoding.UTF8.GetBytes(text ?? String.Empty);
#if NET5_0_OR_GREATER
        var hash = MD5.HashData(bytes);
#else
        using var md5 = MD5.Create();
        var hash = md5.ComputeHash(bytes);
#endif
        var sb = new StringBuilder(32);
        foreach (var b in hash) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }
}

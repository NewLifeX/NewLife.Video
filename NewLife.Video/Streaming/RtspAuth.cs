using System.Security.Cryptography;
using System.Text;

namespace NewLife.Video.Streaming;

/// <summary>RTSP 鉴权辅助。支持 Basic 与 Digest（MD5）</summary>
public static class RtspAuth
{
    /// <summary>创建 Authorization 头</summary>
    /// <param name="userName">用户名</param>
    /// <param name="password">密码</param>
    /// <param name="method">RTSP 方法</param>
    /// <param name="uri">请求 URI</param>
    /// <param name="wwwAuthenticate">服务器 WWW-Authenticate 头</param>
    /// <param name="nonceCount">nonce 计数，调用方维护并递增</param>
    /// <returns>Authorization 头值；无法处理时返回 null</returns>
    public static String CreateAuthorization(String userName, String password, String method, String uri, String wwwAuthenticate, ref Int32 nonceCount)
    {
        if (String.IsNullOrEmpty(wwwAuthenticate) || String.IsNullOrEmpty(userName)) return null;

        var space = wwwAuthenticate.IndexOf(' ');
        var scheme = space > 0 ? wwwAuthenticate[..space] : wwwAuthenticate;
        var parameters = space > 0 ? wwwAuthenticate[(space + 1)..] : "";

        if (String.Equals(scheme, "Basic", StringComparison.OrdinalIgnoreCase))
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));
            return $"Basic {token}";
        }

        if (!String.Equals(scheme, "Digest", StringComparison.OrdinalIgnoreCase)) return null;

        var values = ParseParameters(parameters);
        if (!values.TryGetValue("realm", out var realm) || !values.TryGetValue("nonce", out var nonce)) return null;

        nonceCount++;
        var nc = nonceCount.ToString("X8");
        var cnonce = Guid.NewGuid().ToString("N")[..16];
        var qop = values.TryGetValue("qop", out var qopValue) && qopValue.Split(',').Any(q => q.Trim().Equals("auth", StringComparison.OrdinalIgnoreCase))
            ? "auth"
            : null;
        var algorithm = values.TryGetValue("algorithm", out var algorithmValue) ? algorithmValue : "MD5";

        var response = ComputeDigest(userName, password, realm, nonce, method, uri, qop, nc, cnonce, algorithm);

        var builder = new StringBuilder();
        builder.Append($"Digest username=\"{userName}\", realm=\"{realm}\", nonce=\"{nonce}\", uri=\"{uri}\", response=\"{response}\"");
        builder.Append($", algorithm={algorithm}");
        if (qop != null) builder.Append($", qop={qop}, nc={nc}, cnonce=\"{cnonce}\"");
        if (values.TryGetValue("opaque", out var opaque)) builder.Append($", opaque=\"{opaque}\"");

        return builder.ToString();
    }

    /// <summary>计算 Digest response</summary>
    /// <param name="userName">用户名</param>
    /// <param name="password">密码</param>
    /// <param name="realm">realm</param>
    /// <param name="nonce">nonce</param>
    /// <param name="method">方法</param>
    /// <param name="uri">URI</param>
    /// <param name="qop">qop，可为 null</param>
    /// <param name="nc">nonce 计数（8 位十六进制）</param>
    /// <param name="cnonce">客户端 nonce</param>
    /// <param name="algorithm">算法，默认 MD5</param>
    /// <returns>response 十六进制字符串</returns>
    public static String ComputeDigest(String userName, String password, String realm, String nonce, String method, String uri,
        String qop, String nc, String cnonce, String algorithm = "MD5")
    {
        var ha1 = Md5($"{userName}:{realm}:{password}");
        if (String.Equals(algorithm, "MD5-sess", StringComparison.OrdinalIgnoreCase))
            ha1 = Md5($"{ha1}:{nonce}:{cnonce}");

        var ha2 = Md5($"{method}:{uri}");
        return qop == null
            ? Md5($"{ha1}:{nonce}:{ha2}")
            : Md5($"{ha1}:{nonce}:{nc}:{cnonce}:{qop}:{ha2}");
    }

    private static String Md5(String value)
    {
        using var md5 = MD5.Create();
        var hash = md5.ComputeHash(Encoding.UTF8.GetBytes(value));
        var builder = new StringBuilder(hash.Length * 2);
        foreach (var item in hash) builder.Append(item.ToString("x2"));
        return builder.ToString();
    }

    private static Dictionary<String, String> ParseParameters(String value)
    {
        var result = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        while (index < value.Length)
        {
            while (index < value.Length && (value[index] == ',' || Char.IsWhiteSpace(value[index]))) index++;
            if (index >= value.Length) break;

            var eq = value.IndexOf('=', index);
            if (eq < 0) break;

            var key = value[index..eq].Trim();
            index = eq + 1;
            while (index < value.Length && Char.IsWhiteSpace(value[index])) index++;

            String val;
            if (index < value.Length && value[index] == '"')
            {
                index++;
                var start = index;
                while (index < value.Length && value[index] != '"') index++;
                val = value[start..index];
                if (index < value.Length) index++;
            }
            else
            {
                var start = index;
                while (index < value.Length && value[index] != ',') index++;
                val = value[start..index].Trim();
            }

            result[key] = val;
        }

        return result;
    }
}

using NewLife.Video.Streaming;
using Xunit;

namespace XUnitTest.Streaming;

public class RtspAuthTests
{
    [Fact(DisplayName = "Digest response 匹配 RFC 2617 示例")]
    public void ComputeDigest_Rfc2617()
    {
        var response = RtspAuth.ComputeDigest(
            "Mufasa",
            "Circle Of Life",
            "testrealm@host.com",
            "dcd98b7102dd2f0e8b11d0f600bfb0c093",
            "GET",
            "/dir/index.html",
            "auth",
            "00000001",
            "0a4f113b");

        Assert.Equal("6629fae49393a05397450978507c4ef1", response);
    }

    [Fact(DisplayName = "Basic 鉴权头生成")]
    public void CreateAuthorization_Basic()
    {
        var nonceCount = 0;
        var value = RtspAuth.CreateAuthorization("user", "pass", "DESCRIBE", "rtsp://host/stream", "Basic realm=\"x\"", ref nonceCount);

        Assert.Equal("Basic dXNlcjpwYXNz", value);
    }

    [Fact(DisplayName = "Digest 鉴权头包含必要字段")]
    public void CreateAuthorization_Digest()
    {
        var nonceCount = 0;
        var challenge = "Digest realm=\"test\", nonce=\"abc123\", qop=\"auth\", opaque=\"op\"";
        var value = RtspAuth.CreateAuthorization("user", "pass", "DESCRIBE", "rtsp://host/stream", challenge, ref nonceCount);

        Assert.NotNull(value);
        Assert.Contains("Digest ", value);
        Assert.Contains("username=\"user\"", value);
        Assert.Contains("nonce=\"abc123\"", value);
        Assert.Contains("qop=auth", value);
        Assert.Contains("nc=00000001", value);
        Assert.Contains("opaque=\"op\"", value);
        Assert.Equal(1, nonceCount);
    }
}

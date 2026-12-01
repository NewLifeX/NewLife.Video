using NewLife.Video.FFmpeg;
using Xunit;

namespace XUnitTest.FFmpeg;

public class FFmpegInvokerTests
{
    [Fact(DisplayName = "FFmpegInvoker自动查找路径")]
    public void Constructor_AutoFind_SetsPath()
    {
        var invoker = new FFmpegInvoker();

        // 不抛异常即通过（路径可能不存在，但不影响构造）
        Assert.NotNull(invoker.FFmpegPath);
        Assert.NotNull(invoker.FFprobePath);
    }

    [Fact(DisplayName = "FFmpegInvoker可设置自定义路径")]
    public void Constructor_CustomPath_SetsCustom()
    {
        var invoker = new FFmpegInvoker(@"C:\custom\ffmpeg.exe");

        Assert.Equal(@"C:\custom\ffmpeg.exe", invoker.FFmpegPath);
    }

    [Fact(DisplayName = "FFmpegInvoker超时参数可设置")]
    public void TimeoutMs_CanBeSet()
    {
        var invoker = new FFmpegInvoker { TimeoutMs = 5000 };

        Assert.Equal(5000, invoker.TimeoutMs);
    }

    [Fact(DisplayName = "FFmpegInvoker工作目录可设置")]
    public void WorkingDirectory_CanBeSet()
    {
        var invoker = new FFmpegInvoker { WorkingDirectory = @"C:\temp" };

        Assert.Equal(@"C:\temp", invoker.WorkingDirectory);
    }

    [Fact(DisplayName = "FFmpegResult成功状态")]
    public void FFmpegResult_Success_Correct()
    {
        var result = new FFmpegResult { ExitCode = 0, Output = "ok" };

        Assert.True(result.Success);
        Assert.Equal("ok", result.Output);
    }

    [Fact(DisplayName = "FFmpegResult失败状态")]
    public void FFmpegResult_Failure_Correct()
    {
        var result = new FFmpegResult { ExitCode = 1, Error = "error" };

        Assert.False(result.Success);
        Assert.Equal("error", result.Error);
    }

    [Fact(DisplayName = "FFmpegInvoker解析编码器清单")]
    public void ParseItems_Encoders()
    {
        const String output = "Encoders:\n"
            + " V..... = Video\n"
            + " A..... = Audio\n"
            + " ------\n"
            + " V....D libx264              libx264 H.264 / AVC (codec h264)\n"
            + " V....D libvvenc             libvvenc VVC (codec vvc)\n"
            + " A....D aac                  AAC (Advanced Audio Coding)\n";

        var names = FFmpegInvoker.ParseItems(output);

        Assert.Contains("libx264", names);
        Assert.Contains("libvvenc", names);
        Assert.Contains("aac", names);
        Assert.DoesNotContain("=", names);
        Assert.DoesNotContain("Encoders:", names);
    }

    [Fact(DisplayName = "FFmpegInvoker解析封装器清单")]
    public void ParseItems_Muxers()
    {
        const String output = "File formats:\n"
            + " D. = Demuxing supported\n"
            + " .E = Muxing supported\n"
            + " --\n"
            + " E 3g2                     3GP2 (3GPP2 file format)\n"
            + " DE vvc                     raw H.266/VVC video\n"
            + " DE h264                    raw H.264 video\n";

        var names = FFmpegInvoker.ParseItems(output);

        Assert.Contains("vvc", names);
        Assert.Contains("h264", names);
        Assert.DoesNotContain("Demuxing", names);
    }

    [Fact(DisplayName = "FFmpegInvoker解析空清单返回空数组")]
    public void ParseItems_Empty()
    {
        Assert.Empty(FFmpegInvoker.ParseItems(null));
        Assert.Empty(FFmpegInvoker.ParseItems(""));
    }

    [Fact(DisplayName = "FFmpegInvoker能力查询在可用时返回清单")]
    public void Query_WhenAvailable()
    {
        var invoker = new FFmpegInvoker();
        if (!invoker.IsAvailable()) return;

        var muxers = invoker.Query("-muxers");
        var encoders = invoker.Query("-encoders");

        Assert.Contains("mp4", muxers);
        Assert.Contains("rawvideo", encoders);
    }
}

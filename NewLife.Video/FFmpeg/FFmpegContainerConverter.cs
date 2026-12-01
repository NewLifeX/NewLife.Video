using NewLife;
using NewLife.Video.Codecs;

namespace NewLife.Video.FFmpeg;

/// <summary>传统/专业容器 FFmpeg 回退转码器。为 WMV/ASF、MPEG-1/2 PS、Ogg、MXF 等长尾容器提供统一转码入口</summary>
/// <remarks>
/// 不做原生解析：输入交给 FFmpeg 解码，输出转码为 MP4/FLV/TS/MKV 等本库原生支持的容器。
/// 依赖外部 ffmpeg 可执行文件；不可用时抛出明确异常，由调用方决定降级策略。
/// </remarks>
public static class FFmpegContainerConverter
{
    /// <summary>可通过 FFmpeg 回退处理的长尾容器扩展名</summary>
    public static readonly String[] LegacyExtensions =
    [
        ".wmv", ".asf", ".mpg", ".mpeg", ".vob", ".m2p", ".ogv", ".ogg", ".mxf", ".rm", ".rmvb", ".3g2", ".dv", ".f4v", ".mts",
    ];

    /// <summary>判断扩展名是否属于需要 FFmpeg 回退的长尾容器</summary>
    /// <param name="filePath">文件路径或扩展名</param>
    /// <returns>需要回退处理返回 true</returns>
    public static Boolean CanHandle(String filePath)
    {
        if (filePath.IsNullOrEmpty()) return false;
        var ext = Path.GetExtension(filePath);
        if (ext.IsNullOrEmpty()) ext = filePath;

        foreach (var item in LegacyExtensions)
        {
            if (String.Equals(ext, item, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>检查 FFmpeg 是否可用</summary>
    /// <param name="ffmpegPath">ffmpeg 路径，可为空</param>
    /// <returns>可用返回 true</returns>
    public static Boolean IsAvailable(String ffmpegPath = null) => new FFmpegInvoker(ffmpegPath).IsAvailable();

    /// <summary>把长尾容器转码为原生支持的容器</summary>
    /// <param name="inputPath">输入文件路径</param>
    /// <param name="outputPath">输出文件路径（.mp4/.flv/.ts/.mkv 等）</param>
    /// <param name="options">转码选项，可指定编码器与额外参数</param>
    /// <returns>FFmpeg 执行结果</returns>
    /// <exception cref="ArgumentNullException">路径为空</exception>
    /// <exception cref="FileNotFoundException">输入文件不存在</exception>
    /// <exception cref="InvalidOperationException">FFmpeg 不可用或执行失败</exception>
    public static FFmpegResult TranscodeToNative(String inputPath, String outputPath, FFmpegCodecOptions options = null)
    {
        if (inputPath == null) throw new ArgumentNullException(nameof(inputPath));
        if (outputPath == null) throw new ArgumentNullException(nameof(outputPath));
        if (!File.Exists(inputPath)) throw new FileNotFoundException(L.T("Input file not found: {0}.", inputPath), inputPath);

        var invoker = FFmpegArgsBuilder.CreateInvoker(options);
        if (!invoker.IsAvailable())
            throw new InvalidOperationException(L.T("FFmpeg is required to convert the legacy container [{0}]. Install ffmpeg or provide FFmpegPath.", Path.GetExtension(inputPath)));

        var args = BuildArgs(inputPath, outputPath, options);
        var result = invoker.Execute(args);
        if (!result.Success)
            throw new InvalidOperationException(L.T("FFmpeg conversion failed (exit code {0}): {1}", result.ExitCode, TrimError(result.Error)));

        return result;
    }

    /// <summary>构建转码参数</summary>
    /// <param name="inputPath">输入路径</param>
    /// <param name="outputPath">输出路径</param>
    /// <param name="options">转码选项</param>
    /// <returns>FFmpeg 参数串</returns>
    public static String BuildArgs(String inputPath, String outputPath, FFmpegCodecOptions options = null)
    {
        options ??= new FFmpegCodecOptions();

        var parts = new List<String> { "-y", "-i", Quote(inputPath) };
        if (!options.ExtraArgs.IsNullOrEmpty()) parts.Add(options.ExtraArgs);

        // 默认把视频转为 H.264 + AAC，保证输出容器通用可播
        var muxer = GetMuxer(outputPath);
        if (!options.EncoderName.IsNullOrEmpty())
        {
            parts.Add("-c:v");
            parts.Add(options.EncoderName);
        }
        else if (muxer is "mp4" or "mov" or "flv" or "matroska" or "mpegts")
        {
            parts.Add("-c:v");
            parts.Add("libx264");
            parts.Add("-c:a");
            parts.Add("aac");
        }

        if (options.BitRate > 0)
        {
            parts.Add("-b:v");
            parts.Add($"{options.BitRate}k");
        }

        if (!muxer.IsNullOrEmpty())
        {
            parts.Add("-f");
            parts.Add(muxer);
        }
        parts.Add(Quote(outputPath));

        return parts.Join(" ");
    }

    /// <summary>按输出扩展名获取 FFmpeg 封装格式</summary>
    /// <param name="outputPath">输出路径</param>
    /// <returns>封装格式名称；未知返回 null</returns>
    public static String GetMuxer(String outputPath) => Path.GetExtension(outputPath)?.ToLowerInvariant() switch
    {
        ".mp4" or ".m4v" => "mp4",
        ".mov" => "mov",
        ".flv" => "flv",
        ".ts" => "mpegts",
        ".mkv" or ".webm" => "matroska",
        ".avi" => "avi",
        _ => null,
    };

    private static String Quote(String value) => value.Contains(' ') ? $"\"{value}\"" : value;

    private static String TrimError(String error)
    {
        if (error.IsNullOrEmpty()) return "unknown error";

        var text = error.Trim();
        const Int32 max = 400;
        return text.Length <= max ? text : text.Substring(0, max) + "...";
    }
}

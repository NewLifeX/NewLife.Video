using NewLife;
using NewLife.Video.FFmpeg;

namespace NewLife.Video.Codecs;

/// <summary>FFmpeg 编解码器选项。承载硬件加速器、编解码器名称、额外参数与像素格式等透传配置</summary>
/// <remarks>
/// 编码侧与解码侧共用同一选项对象：<see cref="EncoderName"/>/<see cref="DecoderName"/> 指定软/硬编解码器，
/// <see cref="HwAccel"/>/<see cref="DeviceId"/> 指定硬件加速后端与设备号，
/// <see cref="ExtraArgs"/> 原样追加到 FFmpeg 命令行，用于预设、GOP、quality 等长尾参数。
/// </remarks>
public class FFmpegCodecOptions
{
    /// <summary>ffmpeg 可执行文件路径（null 时自动查找）</summary>
    public String FFmpegPath { get; set; }

    /// <summary>解码器名称，如 h264_cuvid / hevc_qsv / h264</summary>
    public String DecoderName { get; set; }

    /// <summary>编码器名称，如 libx264 / h264_nvenc / hevc_qsv</summary>
    public String EncoderName { get; set; }

    /// <summary>硬件加速后端，如 d3d11va / dxva2 / vaapi / videotoolbox</summary>
    public String HwAccel { get; set; }

    /// <summary>硬件加速设备号（-1 表示不指定）</summary>
    public Int32 DeviceId { get; set; } = -1;

    /// <summary>额外 FFmpeg 参数，原样追加到命令行</summary>
    public String ExtraArgs { get; set; }

    /// <summary>解码输出像素格式（默认 YUV420P）</summary>
    public VideoTypes OutputPixelFormat { get; set; } = VideoTypes.YUV420P;

    /// <summary>编码输入像素格式（默认 YUV420P）</summary>
    public VideoTypes InputPixelFormat { get; set; } = VideoTypes.YUV420P;

    /// <summary>码率（kbps，默认 2000）</summary>
    public Int32 BitRate { get; set; } = 2000;

    /// <summary>帧率（默认 25）</summary>
    public Int32 FrameRate { get; set; } = 25;

    /// <summary>输入解复用格式（-f，null 时按编码类型推断）</summary>
    public String InputFormat { get; set; }

    /// <summary>输出封装格式（-f，null 时按编码类型推断）</summary>
    public String OutputFormat { get; set; }

    /// <summary>创建默认选项</summary>
    public FFmpegCodecOptions() { }

    /// <summary>创建指定解码器的选项</summary>
    /// <param name="decoderName">解码器名称，如 h264_cuvid</param>
    /// <param name="hwAccel">硬件加速后端，如 d3d11va</param>
    /// <param name="deviceId">设备号</param>
    public FFmpegCodecOptions(String decoderName, String hwAccel = null, Int32 deviceId = -1)
    {
        DecoderName = decoderName;
        HwAccel = hwAccel;
        DeviceId = deviceId;
    }

    /// <summary>复制一份选项，供编解码器内部改写而不影响调用方</summary>
    /// <returns>选项副本</returns>
    public FFmpegCodecOptions Clone() => (FFmpegCodecOptions)MemberwiseClone();
}

/// <summary>FFmpeg 命令行参数构建器。统一拼装解码/编码参数，保证软硬编解码与长尾格式参数一致</summary>
public static class FFmpegArgsBuilder
{
    /// <summary>构建解码参数。stdin 输入编码流，stdout 输出原始像素帧</summary>
    /// <param name="codecType">输入编码类型</param>
    /// <param name="options">编解码选项，可为 null</param>
    /// <param name="width">已知宽度（0 表示未知，由 FFmpeg 探测）</param>
    /// <param name="height">已知高度（0 表示未知）</param>
    /// <returns>FFmpeg 参数串</returns>
    public static String BuildDecodeArgs(VideoTypes codecType, FFmpegCodecOptions options = null, Int32 width = 0, Int32 height = 0)
    {
        options ??= new FFmpegCodecOptions();

        var parts = new List<String>();

        // 硬件加速需在输入之前声明
        if (!options.HwAccel.IsNullOrEmpty())
        {
            parts.Add("-hwaccel");
            parts.Add(options.HwAccel);
            if (options.DeviceId >= 0)
            {
                parts.Add("-hwaccel_device");
                parts.Add(options.DeviceId.ToString());
            }
        }

        var inputFormat = !options.InputFormat.IsNullOrEmpty() ? options.InputFormat : VideoTypesHelper.GetFFmpegDemuxer(codecType);
        if (!inputFormat.IsNullOrEmpty())
        {
            parts.Add("-f");
            parts.Add(inputFormat);
        }
        parts.Add("-i");
        parts.Add("pipe:0");

        // 指定解码器需在输入之后声明
        if (!options.DecoderName.IsNullOrEmpty())
        {
            parts.Add("-c:v");
            parts.Add(options.DecoderName);
        }

        parts.Add("-f");
        parts.Add("rawvideo");
        parts.Add("-pix_fmt");
        parts.Add(VideoTypesHelper.ToFFmpegName(options.OutputPixelFormat));
        if (width > 0 && height > 0)
        {
            parts.Add("-s");
            parts.Add($"{width}x{height}");
        }
        if (!options.ExtraArgs.IsNullOrEmpty()) parts.Add(options.ExtraArgs);
        parts.Add("pipe:1");

        return parts.Join(" ");
    }

    /// <summary>构建编码参数。stdin 输入原始像素帧，stdout 输出编码流</summary>
    /// <param name="codecType">输出编码类型</param>
    /// <param name="options">编解码选项，可为 null</param>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <returns>FFmpeg 参数串</returns>
    public static String BuildEncodeArgs(VideoTypes codecType, FFmpegCodecOptions options, Int32 width, Int32 height)
    {
        options ??= new FFmpegCodecOptions();

        var parts = new List<String>
        {
            "-f",
            "rawvideo",
            "-pix_fmt",
            VideoTypesHelper.ToFFmpegName(options.InputPixelFormat),
            "-s",
            $"{width}x{height}",
            "-r",
            options.FrameRate.ToString(),
            "-i",
            "pipe:0",
        };

        var encoderName = !options.EncoderName.IsNullOrEmpty() ? options.EncoderName : VideoTypesHelper.GetFFmpegEncoder(codecType);
        if (!encoderName.IsNullOrEmpty())
        {
            parts.Add("-c:v");
            parts.Add(encoderName);
        }
        if (!options.ExtraArgs.IsNullOrEmpty()) parts.Add(options.ExtraArgs);
        if (options.BitRate > 0)
        {
            parts.Add("-b:v");
            parts.Add($"{options.BitRate}k");
        }

        var muxer = !options.OutputFormat.IsNullOrEmpty() ? options.OutputFormat : VideoTypesHelper.GetFFmpegMuxer(codecType);
        if (!muxer.IsNullOrEmpty())
        {
            parts.Add("-f");
            parts.Add(muxer);
        }

        parts.Add("pipe:1");

        return parts.Join(" ");
    }

    /// <summary>创建 FFmpeg 调用器</summary>
    /// <param name="options">编解码选项，可为 null</param>
    /// <returns>调用器实例</returns>
    public static FFmpegInvoker CreateInvoker(FFmpegCodecOptions options = null) => new(options?.FFmpegPath);
}

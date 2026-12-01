using System.Diagnostics;

namespace NewLife.Video.Devices;

/// <summary>macOS AVFoundation 视频后端。枚举摄像头并建立采集链路</summary>
/// <remarks>
/// 枚举与采集都通过 FFmpeg 的 avfoundation 输入完成，不引入 .NET MAUI/Xamarin.Mac 绑定：
/// 枚举执行 ffmpeg -f avfoundation -list_devices true -i ""；
/// 采集由 <see cref="FFmpegCaptureDevice"/> 以 -f avfoundation -i "序号:none" 转 rawvideo 管道。
/// 未安装 ffmpeg 时枚举返回空数组，创建设备给出明确错误；非 macOS 平台直接拒绝。
/// </remarks>
public class AVFoundationBackend : IVideoBackend
{
    /// <summary>后端名称</summary>
    public String Name => "AVFoundation";

    /// <summary>枚举视频捕获设备</summary>
    /// <returns>AVFoundation 视频设备列表；非 macOS 或缺少 ffmpeg 时返回空数组</returns>
    public VideoDeviceInfo[] EnumerateDevices()
    {
        if (!Runtime.OSX) return [];

        var ffmpeg = FFmpeg.FFmpegSetup.GetFFmpegPath();
        if (ffmpeg == null) return [];

        var psi = new ProcessStartInfo
        {
            FileName = ffmpeg,
            Arguments = "-hide_banner -f avfoundation -list_devices true -i \"\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        try
        {
            using var process = Process.Start(psi);
            if (process == null) return [];

            // 设备清单输出在 stderr
            var text = process.StandardError.ReadToEnd();
            process.WaitForExit(5000);

            return ParseDevices(text);
        }
        catch
        {
            return [];
        }
    }

    /// <summary>创建视频捕获设备</summary>
    /// <param name="deviceId">设备 ID（AVFoundation 视频设备序号，如 "0"）</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="frameRate">帧率</param>
    /// <param name="pixelFormat">像素格式</param>
    /// <returns>采集设备；设备 ID 无效返回 null</returns>
    /// <exception cref="NotSupportedException">非 macOS 平台</exception>
    /// <exception cref="InvalidOperationException">缺少 ffmpeg</exception>
    public IVideoCaptureDevice CreateCaptureDevice(String deviceId, Int32 width, Int32 height, Double frameRate, VideoTypes pixelFormat)
    {
        if (String.IsNullOrEmpty(deviceId)) return null;
        if (!Runtime.OSX) throw new NotSupportedException(L.T("AVFoundation capture is only available on macOS."));
        if (deviceId.StartsWith("screen:", StringComparison.OrdinalIgnoreCase)) return null;

        var ffmpeg = FFmpeg.FFmpegSetup.GetFFmpegPath();
        if (ffmpeg == null) throw new InvalidOperationException(L.T("FFmpeg is required for camera capture. Install ffmpeg or provide FFmpegPath."));

        var name = EnumerateDevices().FirstOrDefault(e => e.DeviceId == deviceId)?.Name ?? $"AVFoundation {deviceId}";

        return new FFmpegCaptureDevice(VideoCaptureSources.AVFoundation, $"{deviceId}:none", name, width, height, frameRate, pixelFormat, FFmpegCaptureDevice.GetCommonFormats(pixelFormat));
    }

    /// <summary>解析 ffmpeg avfoundation 设备清单</summary>
    /// <param name="output">ffmpeg 标准错误输出</param>
    /// <returns>视频设备列表（不含音频设备）</returns>
    public static VideoDeviceInfo[] ParseDevices(String output)
    {
        if (output == null) return [];

        var devices = new List<VideoDeviceInfo>();
        var inVideoSection = false;
        foreach (var line in output.Split('\n'))
        {
            if (line.Contains("AVFoundation video devices", StringComparison.Ordinal))
            {
                inVideoSection = true;
                continue;
            }
            if (line.Contains("AVFoundation audio devices", StringComparison.Ordinal))
            {
                inVideoSection = false;
                continue;
            }
            if (!inVideoSection) continue;

            // 形如 [AVFoundation indev @ 0x123] [0] FaceTime HD Camera
            var close = line.IndexOf("] [", StringComparison.Ordinal);
            if (close < 0) continue;

            var start = close + 3;
            var end = line.IndexOf(']', start);
            if (end <= start) continue;

            var index = line.Substring(start, end - start).Trim();
            var name = line.Substring(end + 1).Trim();
            if (index.Length == 0 || name.Length == 0) continue;

            devices.Add(new VideoDeviceInfo
            {
                Name = name,
                DeviceId = index,
                BackendType = "AVFoundation",
                SupportedFormats = FFmpegCaptureDevice.GetCommonFormats(VideoTypes.YUV420P),
            });
        }

        return devices.ToArray();
    }
}

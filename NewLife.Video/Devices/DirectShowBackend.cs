using System.Diagnostics;

namespace NewLife.Video.Devices;

/// <summary>Windows DirectShow 视频后端。枚举 DirectShow 摄像头并建立采集链路</summary>
/// <remarks>
/// 枚举与采集都通过 FFmpeg 的 dshow 输入完成，不引入 DirectShowLib 等 COM 绑定，保持主包零原生依赖：
/// 枚举执行 ffmpeg -list_devices true -f dshow -i dummy；
/// 采集由 <see cref="FFmpegCaptureDevice"/> 以 -f dshow -i video="设备名" 转 rawvideo 管道。
/// 未安装 ffmpeg 时枚举返回空数组，创建设备给出明确错误；非 Windows 平台直接拒绝。
/// </remarks>
public class DirectShowBackend : IVideoBackend
{
    /// <summary>后端名称</summary>
    public String Name => "DirectShow";

    /// <summary>枚举视频捕获设备</summary>
    /// <returns>DirectShow 摄像头列表；非 Windows 或缺少 ffmpeg 时返回空数组</returns>
    public VideoDeviceInfo[] EnumerateDevices()
    {
        if (!Runtime.Windows) return [];

        var ffmpeg = FFmpeg.FFmpegSetup.GetFFmpegPath();
        if (ffmpeg == null) return [];

        var psi = new ProcessStartInfo
        {
            FileName = ffmpeg,
            Arguments = "-hide_banner -list_devices true -f dshow -i dummy",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        return EnumerateWith(psi, "DirectShow");
    }

    /// <summary>创建视频捕获设备</summary>
    /// <param name="deviceId">设备 ID（DirectShow 设备名）</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="frameRate">帧率</param>
    /// <param name="pixelFormat">像素格式</param>
    /// <returns>采集设备；设备 ID 无效返回 null</returns>
    /// <exception cref="NotSupportedException">非 Windows 平台</exception>
    /// <exception cref="InvalidOperationException">缺少 ffmpeg</exception>
    public IVideoCaptureDevice CreateCaptureDevice(String deviceId, Int32 width, Int32 height, Double frameRate, VideoTypes pixelFormat)
    {
        if (String.IsNullOrEmpty(deviceId)) return null;
        if (!Runtime.Windows) throw new NotSupportedException(L.T("DirectShow capture is only available on Windows."));
        if (deviceId.StartsWith("screen:", StringComparison.OrdinalIgnoreCase)) return null;

        var ffmpeg = FFmpeg.FFmpegSetup.GetFFmpegPath();
        if (ffmpeg == null) throw new InvalidOperationException(L.T("FFmpeg is required for camera capture. Install ffmpeg or provide FFmpegPath."));

        return new FFmpegCaptureDevice(VideoCaptureSources.DirectShow, deviceId, deviceId, width, height, frameRate, pixelFormat, FFmpegCaptureDevice.GetCommonFormats(pixelFormat));
    }

    /// <summary>执行设备清单命令并解析 stderr 中的设备行</summary>
    /// <param name="psi">进程启动参数</param>
    /// <param name="backendType">后端类型名称</param>
    /// <returns>设备列表</returns>
    internal static VideoDeviceInfo[] EnumerateWith(ProcessStartInfo psi, String backendType)
    {
        var devices = new List<VideoDeviceInfo>();
        try
        {
            using var process = Process.Start(psi);
            if (process == null) return [];

            var text = process.StandardError.ReadToEnd();
            process.WaitForExit(5000);

            foreach (var line in text.Split('\n'))
            {
                var info = ParseDeviceLine(line, backendType);
                if (info != null) devices.Add(info);
            }
        }
        catch
        {
            // ffmpeg 不可执行或参数不受支持时按枚举失败处理
        }

        return devices.ToArray();
    }

    /// <summary>解析单行设备清单，形如 [dshow @ 000] "Integrated Camera" (video)</summary>
    /// <param name="line">清单行</param>
    /// <param name="backendType">后端类型名称</param>
    /// <returns>设备信息；非视频设备行返回 null</returns>
    public static VideoDeviceInfo ParseDeviceLine(String line, String backendType)
    {
        if (line == null) return null;

        var index = line.IndexOf("(video)", StringComparison.Ordinal);
        if (index < 0) return null;

        var head = line.Substring(0, index);
        var first = head.IndexOf('"');
        var last = head.LastIndexOf('"');
        if (first < 0 || last <= first) return null;

        var name = head.Substring(first + 1, last - first - 1);
        if (name.Length == 0) return null;

        return new VideoDeviceInfo
        {
            Name = name,
            DeviceId = name,
            BackendType = backendType,
            SupportedFormats = FFmpegCaptureDevice.GetCommonFormats(VideoTypes.YUV420P),
        };
    }
}

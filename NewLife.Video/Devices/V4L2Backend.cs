namespace NewLife.Video.Devices;

/// <summary>Linux V4L2 (Video4Linux2) 视频后端。枚举 /dev/video* 摄像头并建立采集链路</summary>
/// <remarks>
/// 设备枚举读取 /dev/video* 与 /sys/class/video4linux/videoN/name（失败时退回设备节点名）；
/// 采集由 <see cref="FFmpegCaptureDevice"/> 以 -f v4l2 输入转 rawvideo 管道完成，不引入 ioctl/mmap 绑定。
/// 未安装 ffmpeg 时枚举仍可用（仅设备节点），创建设备给出明确错误；非 Linux 平台直接拒绝。
/// </remarks>
public class V4L2Backend : IVideoBackend
{
    /// <summary>后端名称</summary>
    public String Name => "V4L2";

    /// <summary>枚举视频捕获设备</summary>
    /// <returns>Linux 下返回 /dev/video* 设备列表，其他平台返回空数组</returns>
    public VideoDeviceInfo[] EnumerateDevices()
    {
        if (!Runtime.Linux) return [];

        var devices = new List<VideoDeviceInfo>();
        for (var i = 0; i < 64; i++)
        {
            var path = $"/dev/video{i}";
            if (!File.Exists(path)) continue;

            devices.Add(new VideoDeviceInfo
            {
                Name = ReadDeviceName(i) ?? $"V4L2 Video{i}",
                DeviceId = path,
                BackendType = "V4L2",
                SupportedFormats = FFmpegCaptureDevice.GetCommonFormats(VideoTypes.YUV420P),
            });
        }

        return devices.ToArray();
    }

    /// <summary>创建视频捕获设备</summary>
    /// <param name="deviceId">设备 ID（/dev/videoN）</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="frameRate">帧率</param>
    /// <param name="pixelFormat">像素格式</param>
    /// <returns>采集设备；设备不存在返回 null</returns>
    /// <exception cref="NotSupportedException">非 Linux 平台</exception>
    /// <exception cref="InvalidOperationException">缺少 ffmpeg</exception>
    public IVideoCaptureDevice CreateCaptureDevice(String deviceId, Int32 width, Int32 height, Double frameRate, VideoTypes pixelFormat)
    {
        if (String.IsNullOrEmpty(deviceId)) return null;
        if (!Runtime.Linux) throw new NotSupportedException(L.T("V4L2 capture is only available on Linux."));
        if (!File.Exists(deviceId)) return null;

        var ffmpeg = FFmpeg.FFmpegSetup.GetFFmpegPath();
        if (ffmpeg == null) throw new InvalidOperationException(L.T("FFmpeg is required for camera capture. Install ffmpeg or provide FFmpegPath."));

        var index = GetDeviceIndex(deviceId);
        var name = index >= 0 ? ReadDeviceName(index) : null;

        return new FFmpegCaptureDevice(VideoCaptureSources.V4L2, deviceId, name ?? deviceId, width, height, frameRate, pixelFormat, FFmpegCaptureDevice.GetCommonFormats(pixelFormat));
    }

    /// <summary>读取 sysfs 中的设备名称</summary>
    /// <param name="index">设备序号</param>
    /// <returns>设备名称；读取失败返回 null</returns>
    private static String ReadDeviceName(Int32 index)
    {
        try
        {
            var path = $"/sys/class/video4linux/video{index}/name";
            if (!File.Exists(path)) return null;

            var name = File.ReadAllText(path).Trim();
            return name.Length > 0 ? name : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>从设备路径解析序号，形如 /dev/video0</summary>
    private static Int32 GetDeviceIndex(String deviceId)
    {
        const String prefix = "/dev/video";
        if (!deviceId.StartsWith(prefix, StringComparison.Ordinal)) return -1;

        return Int32.TryParse(deviceId.Substring(prefix.Length), out var index) ? index : -1;
    }
}

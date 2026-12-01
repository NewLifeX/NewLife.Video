using System.Diagnostics;

namespace NewLife.Video.Devices;

/// <summary>摄像头采集源类型</summary>
public enum VideoCaptureSources
{
    /// <summary>Windows DirectShow</summary>
    DirectShow,

    /// <summary>Linux V4L2</summary>
    V4L2,

    /// <summary>macOS AVFoundation</summary>
    AVFoundation,
}

/// <summary>基于 FFmpeg 进程的摄像头采集设备</summary>
/// <remarks>
/// 通过 FFmpeg 的 dshow/v4l2/avfoundation 输入把摄像头转成 rawvideo 管道输出，
/// 由后台线程按帧尺寸读取并触发 <see cref="FrameCaptured"/>。
/// 纯托管实现，不引入 COM 或 ioctl 绑定；要求系统可用的 ffmpeg（见 NewLife.Video.FFmpeg.FFmpegSetup）。
/// </remarks>
public class FFmpegCaptureDevice : IVideoCaptureDevice
{
    #region 属性
    /// <summary>设备名称</summary>
    public String Name { get; }

    /// <summary>设备 ID（DirectShow 为设备名，V4L2 为设备路径，AVFoundation 为设备序号）</summary>
    public String DeviceId { get; }

    /// <summary>采集源类型</summary>
    public VideoCaptureSources Source { get; }

    /// <summary>当前视频宽度</summary>
    public Int32 VideoWidth { get; private set; }

    /// <summary>当前视频高度</summary>
    public Int32 VideoHeight { get; private set; }

    /// <summary>当前帧率</summary>
    public Double FrameRate { get; private set; }

    /// <summary>当前像素格式</summary>
    public VideoTypes PixelFormat { get; private set; }

    /// <summary>支持的视频格式列表</summary>
    public IReadOnlyList<VideoCaptureFormat> SupportedFormats { get; }

    /// <summary>是否正在采集</summary>
    public Boolean IsCapturing => _running;

    /// <summary>帧采集事件</summary>
    public event EventHandler<VideoFrame> FrameCaptured;
    #endregion

    #region 构造
    /// <summary>创建 FFmpeg 摄像头采集设备</summary>
    /// <param name="source">采集源类型</param>
    /// <param name="deviceId">设备 ID（DirectShow 设备名 / V4L2 设备路径 / AVFoundation 设备序号）</param>
    /// <param name="name">设备名称</param>
    /// <param name="width">采集宽度</param>
    /// <param name="height">采集高度</param>
    /// <param name="frameRate">采集帧率</param>
    /// <param name="pixelFormat">采集像素格式</param>
    /// <param name="formats">支持格式列表，可为 null</param>
    public FFmpegCaptureDevice(VideoCaptureSources source, String deviceId, String name, Int32 width, Int32 height, Double frameRate, VideoTypes pixelFormat, IReadOnlyList<VideoCaptureFormat> formats = null)
    {
        if (deviceId == null) throw new ArgumentNullException(nameof(deviceId));

        Source = source;
        DeviceId = deviceId;
        Name = name ?? deviceId;
        VideoWidth = width > 0 ? width : 1280;
        VideoHeight = height > 0 ? height : 720;
        FrameRate = frameRate > 0 ? frameRate : 25;
        PixelFormat = pixelFormat;
        SupportedFormats = formats ?? [new VideoCaptureFormat { Width = VideoWidth, Height = VideoHeight, MaxFrameRate = FrameRate, PixelFormat = pixelFormat }];
    }
    #endregion

    #region 方法
    /// <summary>启动采集（使用构造时的格式）</summary>
    public void StartCapture() => StartCapture(VideoWidth, VideoHeight, FrameRate, PixelFormat);

    /// <summary>启动采集（指定格式）</summary>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="frameRate">帧率</param>
    /// <param name="pixelFormat">像素格式</param>
    /// <exception cref="ArgumentOutOfRangeException">宽高或帧率非正数</exception>
    /// <exception cref="InvalidOperationException">已在采集，或 ffmpeg 不可用/启动失败</exception>
    public void StartCapture(Int32 width, Int32 height, Double frameRate, VideoTypes pixelFormat)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), L.T("Capture width and height must be positive."));
        if (frameRate <= 0) throw new ArgumentOutOfRangeException(nameof(frameRate), L.T("Capture frame rate must be positive."));
        if (_running) throw new InvalidOperationException(L.T("Capture is already running; call StopCapture before changing the format."));

        var ffmpeg = FFmpeg.FFmpegSetup.GetFFmpegPath();
        if (ffmpeg == null) throw new InvalidOperationException(L.T("FFmpeg is required for camera capture. Install ffmpeg or provide FFmpegPath."));

        VideoWidth = width;
        VideoHeight = height;
        FrameRate = frameRate;
        PixelFormat = pixelFormat;

        var psi = new ProcessStartInfo
        {
            FileName = ffmpeg,
            Arguments = BuildArguments(width, height, frameRate, pixelFormat),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        var process = Process.Start(psi);
        if (process == null) throw new InvalidOperationException(L.T("Failed to start ffmpeg for camera capture."));

        _process = process;
        _running = true;
        _frameIndex = 0;
        _thread = new Thread(CaptureLoop) { IsBackground = true, Name = "FFmpegCapture" };
        _thread.Start();
    }

    /// <summary>停止采集</summary>
    public void StopCapture()
    {
        _running = false;

        var process = _process;
        _process = null;
        if (process != null)
        {
            try
            {
                if (!process.HasExited) process.Kill();
            }
            catch { }
            try
            {
                process.WaitForExit(2000);
            }
            catch { }
            process.Dispose();
        }

        var thread = _thread;
        _thread = null;
        if (thread != null && thread != Thread.CurrentThread) thread.Join(2000);
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        StopCapture();
        FrameCaptured = null;
    }
    #endregion

    #region 辅助
    private Process _process;
    private Thread _thread;
    private volatile Boolean _running;
    private Int64 _frameIndex;

    /// <summary>按采集源构建 FFmpeg 参数：输入设备 → rawvideo 管道输出</summary>
    private String BuildArguments(Int32 width, Int32 height, Double frameRate, VideoTypes pixelFormat)
    {
        var size = $"{width}x{height}";
        var rate = frameRate.ToString("0.###");
        var input = Source switch
        {
            VideoCaptureSources.DirectShow => $"-f dshow -rtbufsize 100M -framerate {rate} -video_size {size} -i video=\"{Escape(DeviceId)}\"",
            VideoCaptureSources.V4L2 => $"-f v4l2 -framerate {rate} -video_size {size} -i \"{Escape(DeviceId)}\"",
            VideoCaptureSources.AVFoundation => $"-f avfoundation -framerate {rate} -video_size {size} -i \"{Escape(DeviceId)}\"",
            _ => throw new ArgumentOutOfRangeException(nameof(Source), Source, L.T("Unsupported capture source.")),
        };

        return $"-hide_banner -loglevel error {input} -an -f rawvideo -pix_fmt {VideoTypesHelper.ToFFmpegName(pixelFormat)} pipe:1";
    }

    /// <summary>采集循环：整帧读取管道并触发帧事件</summary>
    private void CaptureLoop()
    {
        var frameSize = VideoFrame.CalculateDataSize(VideoWidth, VideoHeight, PixelFormat);
        if (frameSize <= 0)
        {
            _running = false;
            return;
        }

        var buffer = new Byte[frameSize];
        try
        {
            var stream = _process?.StandardOutput.BaseStream;
            if (stream == null)
            {
                _running = false;
                return;
            }

            while (_running)
            {
                var read = 0;
                while (read < frameSize)
                {
                    var count = stream.Read(buffer, read, frameSize - read);
                    if (count <= 0) return;
                    read += count;
                }

                var frame = new VideoFrame
                {
                    Data = new Byte[frameSize],
                    Width = VideoWidth,
                    Height = VideoHeight,
                    PixelFormat = PixelFormat,
                    Timestamp = DateTime.Now.Ticks / 10000,
                    IsKeyFrame = true,
                    FrameIndex = _frameIndex++,
                };
                Buffer.BlockCopy(buffer, 0, frame.Data, 0, frameSize);

                FrameCaptured?.Invoke(this, frame);
            }
        }
        catch { }
        finally
        {
            _running = false;
        }
    }

    /// <summary>转义 ffmpeg 命令行中的双引号</summary>
    private static String Escape(String value) => value.Replace("\"", "\\\"");

    /// <summary>常见采集分辨率，供后端枚举时参考</summary>
    /// <param name="pixelFormat">像素格式</param>
    /// <returns>格式列表</returns>
    internal static List<VideoCaptureFormat> GetCommonFormats(VideoTypes pixelFormat) =>
    [
        new VideoCaptureFormat { Width = 1920, Height = 1080, MaxFrameRate = 30, PixelFormat = pixelFormat },
        new VideoCaptureFormat { Width = 1280, Height = 720, MaxFrameRate = 30, PixelFormat = pixelFormat },
        new VideoCaptureFormat { Width = 640, Height = 480, MaxFrameRate = 30, PixelFormat = pixelFormat },
    ];
    #endregion
}

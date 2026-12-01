using BenchmarkDotNet.Attributes;
using NewLife.Video.Processing;

namespace NewLife.Video.Bench;

/// <summary>帧处理管线基准。覆盖缩放、裁剪、运动检测与色彩调整</summary>
[MemoryDiagnoser]
[InvocationCount(8)]
public class ProcessingBenchmarks
{
    private VideoFrame _yuv1080p = null!;
    private VideoFrame _rgb1080p = null!;
    private FrameResizer _resizer = null!;
    private FrameCropper _cropper = null!;
    private ColorAdjuster _adjuster = null!;
    private MotionDetector _detector = null!;

    /// <summary>准备源帧与各处理器</summary>
    [GlobalSetup]
    public void Setup()
    {
        _yuv1080p = BenchmarkData.CreateYuv420P(1920, 1080);

        _rgb1080p = VideoFrame.Create(1920, 1080, VideoTypes.RGB24);
        _rgb1080p.Data = BenchmarkData.CreateRgb24(1920, 1080);

        _resizer = new FrameResizer(640, 360);
        _cropper = new FrameCropper(0, 0, 1280, 720);
        _adjuster = new ColorAdjuster(0.1, 1.1, 1.1);
        _detector = new MotionDetector();
        _detector.Detect(_yuv1080p); // 首帧作为参考帧，避免计入初始化
    }

    /// <summary>1920x1080 缩放到 640x360（含 YUV→RGB 转换）</summary>
    /// <returns>缩放后的帧</returns>
    [Benchmark]
    public VideoFrame Resize1080pTo360p() => _resizer.ProcessFrame(_yuv1080p);

    /// <summary>裁剪 1280x720 区域</summary>
    /// <returns>裁剪后的帧</returns>
    [Benchmark]
    public VideoFrame Crop1280x720() => _cropper.ProcessFrame(_rgb1080p);

    /// <summary>亮度/对比度/饱和度调整</summary>
    /// <returns>调整后的帧</returns>
    [Benchmark]
    public VideoFrame ColorAdjust() => _adjuster.ProcessFrame(_rgb1080p);

    /// <summary>运动检测（逐像素差分 + 区域聚合）</summary>
    /// <returns>运动区域</returns>
    [Benchmark]
    public MotionRegion[] MotionDetect() => _detector.Detect(_yuv1080p);
}

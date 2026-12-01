using BenchmarkDotNet.Attributes;
using NewLife.Video.Processing;

namespace NewLife.Video.Bench;

/// <summary>像素格式转换基准。覆盖 YUV420P 解码最常用的三条路径与通道重排</summary>
[MemoryDiagnoser]
[InvocationCount(16)]
public class PixelConvertBenchmarks
{
    private VideoFrame _yuv = null!;
    private Byte[] _nv12 = null!;
    private Byte[] _rgb = null!;
    private Byte[] _bgra = null!;

    /// <summary>画面宽度（高度按 16:9 计算）</summary>
    [Params(640, 1280, 1920)]
    public Int32 Width { get; set; }

    /// <summary>画面高度</summary>
    public Int32 Height => Width * 9 / 16;

    /// <summary>准备测试数据</summary>
    [GlobalSetup]
    public void Setup()
    {
        _yuv = BenchmarkData.CreateYuv420P(Width, Height);
        _nv12 = BenchmarkData.CreateNv12(Width, Height);
        _rgb = BenchmarkData.CreateRgb24(Width, Height);
        _bgra = BenchmarkData.CreateBgra32(Width, Height);
    }

    /// <summary>YUV420P → RGB24（SIMD 路径，含输出数组分配）</summary>
    /// <returns>RGB24 数据</returns>
    [Benchmark]
    public Byte[] Yuv420PToRgb24() => PixelFormatConverter.ToRgb24(_yuv);

    /// <summary>YUV420P → BGRA32（渲染直出路径）</summary>
    /// <returns>BGRA32 数据</returns>
    [Benchmark]
    public Byte[] Yuv420PToBgra32() => PixelFormatConverter.ToBGRA32(_yuv);

    /// <summary>NV12 → RGB24（硬件解码器常见输出）</summary>
    /// <returns>RGB24 数据</returns>
    [Benchmark]
    public Byte[] Nv12ToRgb24() => PixelFormatConverter.NV12ToRGB24(_nv12, Width, Height);

    /// <summary>RGB24 → BGRA32</summary>
    /// <returns>BGRA32 数据</returns>
    [Benchmark]
    public Byte[] Rgb24ToBgra32() => PixelFormatConverter.RGB24ToBGRA32(_rgb, Width, Height);

    /// <summary>BGRA32 → RGB24</summary>
    /// <returns>RGB24 数据</returns>
    [Benchmark]
    public Byte[] Bgra32ToRgb24() => PixelFormatConverter.BGRA32ToRGB24(_bgra, Width, Height);
}

using BenchmarkDotNet.Attributes;
using NewLife.Video.Codecs;

namespace NewLife.Video.Bench;

/// <summary>MJPEG 编解码基准。VGA 与 720p 的典型子码流分辨率，编解码委托 NewLife.Imaging</summary>
[MemoryDiagnoser]
[InvocationCount(8)]
public class MjpegBenchmarks
{
    private readonly MjpegCodec _codec = new();
    private VideoFrame _frame = null!;
    private VPacket _packet = null!;

    /// <summary>画面宽度</summary>
    [Params(640, 1280)]
    public Int32 Width { get; set; }

    /// <summary>画面高度（按 4:3 计算）</summary>
    public Int32 Height => Width * 3 / 4;

    /// <summary>准备源帧与参考码流</summary>
    [GlobalSetup]
    public void Setup()
    {
        _frame = BenchmarkData.CreateYuv420P(Width, Height);
        _packet = _codec.Encode([_frame]);
    }

    /// <summary>JPEG 编码（RGB 转换 + FDCT + 量化 + Huffman）</summary>
    /// <returns>编码后的数据包</returns>
    [Benchmark]
    public VPacket Encode() => _codec.Encode([_frame]);

    /// <summary>JPEG 解码（Huffman + 反量化 + IDCT + YCbCr→RGB）</summary>
    /// <returns>解码后的帧</returns>
    [Benchmark]
    public VideoFrame[] Decode() => _codec.Decode(_packet);
}

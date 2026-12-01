using BenchmarkDotNet.Attributes;
using NewLife.Video.Flv;
using NewLife.Video.FMp4;
using NewLife.Video.MpegPs;
using NewLife.Video.Ts;

namespace NewLife.Video.Bench;

/// <summary>容器封装基准。文件类场景包含建文件与落盘，内存类场景只测封装本身</summary>
[MemoryDiagnoser]
[InvocationCount(4)]
public class ContainerBenchmarks
{
    private const Int32 FrameCount = 300;

    private VPacket[] _packets = null!;
    private String _dir = null!;

    /// <summary>准备合成 H.264 帧序列与临时目录</summary>
    [GlobalSetup]
    public void Setup()
    {
        _packets = new VPacket[FrameCount];
        for (var i = 0; i < FrameCount; i++)
            _packets[i] = BenchmarkData.CreateH264Packet(i % 30 == 0 ? 30_000 : 6_000, i % 30 == 0, i * 40);

        _dir = Path.Combine(Path.GetTempPath(), "nlvideo-bench-" + Environment.ProcessId);
        Directory.CreateDirectory(_dir);
    }

    /// <summary>清理临时目录</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    /// <summary>MP4 流式写入 300 帧（边写边落盘，长录像模式）</summary>
    /// <returns>文件大小</returns>
    [Benchmark]
    public Int64 Mp4Write_Streaming()
    {
        var path = Path.Combine(_dir, "streaming.mp4");
        using (var writer = new Mp4Writer(path, true))
        {
            writer.WriteMetadata(1920, 1080, VideoTypes.H264, 25);
            foreach (var packet in _packets) writer.WriteFrame(packet);
        }

        return new FileInfo(path).Length;
    }

    /// <summary>MP4 缓冲写入 300 帧（帧全部驻留内存后一次成文）</summary>
    /// <returns>文件大小</returns>
    [Benchmark]
    public Int64 Mp4Write_Buffered()
    {
        var path = Path.Combine(_dir, "buffered.mp4");
        using (var writer = new Mp4Writer(path))
        {
            writer.WriteMetadata(1920, 1080, VideoTypes.H264, 25);
            foreach (var packet in _packets) writer.WriteFrame(packet);
        }

        return new FileInfo(path).Length;
    }

    /// <summary>TS 写入 300 帧</summary>
    /// <returns>文件大小</returns>
    [Benchmark]
    public Int64 TsWrite()
    {
        var path = Path.Combine(_dir, "output.ts");
        using (var writer = new TsWriter(path))
        {
            writer.WriteMetadata(1920, 1080, VideoTypes.H264, 25);
            foreach (var packet in _packets) writer.WriteFrame(packet);
        }

        return new FileInfo(path).Length;
    }

    /// <summary>FLV 封装 300 帧（写入丢弃流，纯封装开销）</summary>
    /// <returns>输出字节数</returns>
    [Benchmark]
    public Int64 FlvMux_Memory()
    {
        using var sink = new SinkStream();
        using (var muxer = new FlvMuxer(sink, true))
        {
            muxer.WriteHeader(1920, 1080, VideoTypes.H264, 25);
            foreach (var packet in _packets) muxer.WriteVideo(packet);
        }

        return sink.Total;
    }

    /// <summary>MPEG-PS 封装 300 帧（GB28181 与 PS 流核心路径）</summary>
    /// <returns>输出字节数</returns>
    [Benchmark]
    public Int64 PsMux_Memory()
    {
        var muxer = new PsMuxer(VideoTypes.H264);
        var total = 0;
        foreach (var packet in _packets) total += muxer.WriteVideo(packet).Length;
        return total;
    }
}

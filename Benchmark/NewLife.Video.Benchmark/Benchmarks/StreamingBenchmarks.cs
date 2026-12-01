using BenchmarkDotNet.Attributes;
using NewLife.Video.Streaming;

namespace NewLife.Video.Bench;

/// <summary>流式传输基准。RTP 打包/解包是 RTSP 推流与 GB28181 转发的热路径</summary>
[MemoryDiagnoser]
public class StreamingBenchmarks
{
    private Byte[][] _nalUnits = null!;
    private Byte[][] _smallNalUnits = null!;
    private RtpPacket[] _packets = null!;
    private VPacket[] _burstPackets = null!;
    private RtpH264Packetizer _packetizer = null!;

    /// <summary>准备 NAL 单元（关键帧 30KB 与 P 帧 6KB，1400 字节 MTU）</summary>
    [GlobalSetup]
    public void Setup()
    {
        var key = BenchmarkData.CreateH264Packet(30_000, true, 0);
        _nalUnits = [key.Data.GetSpan().ToArray()];

        var pFrame = BenchmarkData.CreateH264Packet(6_000, false, 40);
        _smallNalUnits = [pFrame.Data.GetSpan().ToArray()];

        _packetizer = new RtpH264Packetizer();
        _packets = _packetizer.Packetize(_nalUnits, 90000, 1);

        _burstPackets = new VPacket[500];
        for (var i = 0; i < _burstPackets.Length; i++)
            _burstPackets[i] = BenchmarkData.CreateH264Packet(512, false, i * 40);
    }

    /// <summary>30KB 关键帧 RTP 打包（分片成多个 FU-A）</summary>
    /// <returns>RTP 包</returns>
    [Benchmark]
    public RtpPacket[] PacketizeKeyFrame() => _packetizer.Packetize(_nalUnits, 90000, 1);

    /// <summary>6KB P 帧 RTP 打包</summary>
    /// <returns>RTP 包</returns>
    [Benchmark]
    public RtpPacket[] PacketizePFrame() => _packetizer.Packetize(_smallNalUnits, 90360, 32);

    /// <summary>关键帧 RTP 解包还原 NAL</summary>
    /// <returns>NAL 单元</returns>
    [Benchmark]
    public Byte[][] DepacketizeKeyFrame() => _packetizer.Depacketize(_packets);

    /// <summary>抖动缓冲入队 500 包并清空</summary>
    /// <returns>清空前的包数</returns>
    [Benchmark]
    public Int32 JitterBufferBurst()
    {
        var buffer = new JitterBuffer(200);
        foreach (var packet in _burstPackets) buffer.Enqueue(packet);

        var drained = buffer.Drain();
        return drained.Count;
    }
}

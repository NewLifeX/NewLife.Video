using NewLife.Data;

namespace NewLife.Video.Bench;

/// <summary>基准测试用数据构造器。所有数据确定性生成，保证多次运行可比</summary>
internal static class BenchmarkData
{
    /// <summary>标准 H.264 Baseline SPS（640x480）</summary>
    private static readonly Byte[] _sps = [0x67, 0x42, 0x00, 0x1E, 0xF4, 0x05, 0x01, 0xEC, 0x80];

    /// <summary>标准 H.264 PPS</summary>
    private static readonly Byte[] _pps = [0x68, 0xCE, 0x3C, 0x80];

    /// <summary>创建带渐变的 YUV420P 帧</summary>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <returns>视频帧</returns>
    public static VideoFrame CreateYuv420P(Int32 width, Int32 height)
    {
        var frame = VideoFrame.Create(width, height, VideoTypes.YUV420P);
        var data = frame.Data;
        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            for (var x = 0; x < width; x++) data[row + x] = (Byte)((x + y) & 0xFF);
        }

        var chroma = width / 2 * (height / 2);
        for (var i = 0; i < chroma; i++)
        {
            data[frame.UOffset + i] = (Byte)(0x60 + (i & 0x0F));
            data[frame.VOffset + i] = (Byte)(0xA0 - (i & 0x0F));
        }

        return frame;
    }

    /// <summary>创建 RGB24 缓冲区</summary>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <returns>RGB24 数据</returns>
    public static Byte[] CreateRgb24(Int32 width, Int32 height) => Fill(width * height * 3);

    /// <summary>创建 BGRA32 缓冲区</summary>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <returns>BGRA32 数据</returns>
    public static Byte[] CreateBgra32(Int32 width, Int32 height) => Fill(width * height * 4);

    /// <summary>创建 NV12 缓冲区</summary>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <returns>NV12 数据</returns>
    public static Byte[] CreateNv12(Int32 width, Int32 height) => Fill(width * height * 3 / 2);

    /// <summary>创建合成 H.264 Annex B 数据包。关键帧包含 SPS/PPS/IDR，非关键帧为单个 P 片</summary>
    /// <param name="payloadBytes">切片载荷字节数</param>
    /// <param name="keyFrame">是否关键帧</param>
    /// <param name="pts">显示时间戳（毫秒）</param>
    /// <returns>视频数据包</returns>
    public static VPacket CreateH264Packet(Int32 payloadBytes, Boolean keyFrame, Int64 pts)
    {
        var data = new List<Byte>(payloadBytes + 64);
        if (keyFrame)
        {
            AppendNal(data, _sps);
            AppendNal(data, _pps);
            AppendNal(data, BuildPayload(payloadBytes, 0x65));
        }
        else
        {
            AppendNal(data, BuildPayload(payloadBytes, 0x41));
        }

        return new VPacket(new ArrayPacket(data.ToArray()), VideoTypes.H264)
        {
            PTS = pts,
            DTS = pts,
            IsKeyFrame = keyFrame,
        };
    }

    /// <summary>填充确定性字节序列，避开 0x00 以免被当作起始码</summary>
    /// <param name="length">长度</param>
    /// <returns>字节数组</returns>
    private static Byte[] Fill(Int32 length)
    {
        var data = new Byte[length];
        for (var i = 0; i < length; i++) data[i] = (Byte)(0x10 + (i * 37) % 0xE0);
        return data;
    }

    /// <summary>构造带 NAL 头的载荷</summary>
    /// <param name="length">载荷长度</param>
    /// <param name="nalHeader">NAL 头字节</param>
    /// <returns>NAL 单元</returns>
    private static Byte[] BuildPayload(Int32 length, Byte nalHeader)
    {
        var nal = new Byte[length];
        nal[0] = nalHeader;
        var body = Fill(length - 1);
        Array.Copy(body, 0, nal, 1, body.Length);
        return nal;
    }

    /// <summary>追加 4 字节起始码与 NAL 单元</summary>
    /// <param name="buffer">目标缓冲区</param>
    /// <param name="nal">NAL 单元</param>
    private static void AppendNal(List<Byte> buffer, Byte[] nal)
    {
        buffer.Add(0x00);
        buffer.Add(0x00);
        buffer.Add(0x00);
        buffer.Add(0x01);
        buffer.AddRange(nal);
    }
}

/// <summary>只计数不落盘的输出流，用于测量封装的纯 CPU 开销</summary>
internal class SinkStream : Stream
{
    /// <summary>累计写入字节数</summary>
    public Int64 Total { get; private set; }

    /// <summary>是否可写</summary>
    public override Boolean CanWrite => true;

    /// <summary>是否可读</summary>
    public override Boolean CanRead => false;

    /// <summary>是否可定位</summary>
    public override Boolean CanSeek => false;

    /// <summary>长度不支持</summary>
    public override Int64 Length => throw new NotSupportedException();

    /// <summary>位置不支持</summary>
    public override Int64 Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>写入数据（丢弃）</summary>
    /// <param name="buffer">缓冲区</param>
    /// <param name="offset">偏移</param>
    /// <param name="count">字节数</param>
    public override void Write(Byte[] buffer, Int32 offset, Int32 count) => Total += count;

    /// <summary>写入数据（丢弃）</summary>
    /// <param name="buffer">缓冲区</param>
    public override void Write(ReadOnlySpan<Byte> buffer) => Total += buffer.Length;

    /// <summary>刷新（无操作）</summary>
    public override void Flush() { }

    /// <summary>读取不支持</summary>
    /// <param name="buffer">缓冲区</param>
    /// <param name="offset">偏移</param>
    /// <param name="count">字节数</param>
    /// <returns>永远抛出异常</returns>
    public override Int32 Read(Byte[] buffer, Int32 offset, Int32 count) => throw new NotSupportedException();

    /// <summary>定位不支持</summary>
    /// <param name="offset">偏移</param>
    /// <param name="origin">起点</param>
    /// <returns>永远抛出异常</returns>
    public override Int64 Seek(Int64 offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <summary>截断不支持</summary>
    /// <param name="value">长度</param>
    public override void SetLength(Int64 value) => throw new NotSupportedException();
}

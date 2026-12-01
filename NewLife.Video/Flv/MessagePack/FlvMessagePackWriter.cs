using System.Buffers.Binary;

namespace NewLife.Video.Flv.MessagePack;

/// <summary>FLV 消息打包写入器</summary>
public ref partial struct FlvMessagePackWriter
{
    private FlvBufferWriter writer;
    /// <summary>初始化 FlvMessagePackWriter 实例</summary>
    /// <param name="buffer">目标缓冲区</param>
    public FlvMessagePackWriter(Span<Byte> buffer) => writer = new FlvBufferWriter(buffer);
    /// <summary>刷新并返回已写入的字节数组</summary>
    /// <returns>已写入的字节数组</returns>
    public Byte[] FlushAndGetArray() => writer.Written.ToArray();
    /// <summary>写入字节</summary>
    /// <param name="value">要写入的值</param>
    public void WriteByte(Byte value)
    {
        var span = writer.Free;
        span[0] = value;
        writer.Advance(1);
    }

    /// <summary>写入 16 位无符号整数</summary>
    /// <param name="value">要写入的值</param>
    public void WriteUInt16(UInt16 value)
    {
        BinaryPrimitives.WriteUInt16BigEndian(writer.Free, value);
        writer.Advance(2);
    }

    /// <summary>写入 32 位有符号整数</summary>
    /// <param name="value">要写入的值</param>
    public void WriteInt32(Int32 value)
    {
        BinaryPrimitives.WriteInt32BigEndian(writer.Free, value);
        writer.Advance(4);
    }

    /// <summary>写入 64 位无符号整数</summary>
    /// <param name="value">要写入的值</param>
    public void WriteUInt64(UInt64 value)
    {
        BinaryPrimitives.WriteUInt64BigEndian(writer.Free, value);
        writer.Advance(8);
    }

    /// <summary>写入 32 位无符号整数</summary>
    /// <param name="value">要写入的值</param>
    public void WriteUInt32(UInt32 value)
    {
        BinaryPrimitives.WriteUInt32BigEndian(writer.Free, value);
        writer.Advance(4);
    }

    /// <summary>写入字节数组</summary>
    /// <param name="src">源数据</param>
    public void WriteArray(ReadOnlySpan<Byte> src)
    {
        src.CopyTo(writer.Free);
        writer.Advance(src.Length);
    }

    /// <summary>跳过指定数量的字节</summary>
    /// <param name="count">数量</param>
    /// <param name="position">回填位置</param>
    public void Skip(Int32 count, out Int32 position)
    {
        position = writer.WrittenCount;
        var tmp = new Byte[count];
        tmp.CopyTo(writer.Free);
        writer.Advance(count);
    }

    /// <summary>获取当前写入位置</summary>
    /// <returns>当前写入位置</returns>
    public Int32 GetCurrentPosition() => writer.WrittenCount;
}

using NewLife.Buffers;
using System.Text;

namespace NewLife.Video.Streaming;

/// <summary>AMF0 (Action Message Format 0) 编码器。用于 RTMP 命令消息的序列化</summary>
/// <remarks>
/// 支持 AMF0 基本类型：Number, Boolean, String, Object, Null, ECMA Array。
/// RTMP connect/createStream/publish 等命令均依赖此编码器。
/// </remarks>
public class Amf0Encoder : IDisposable
{
    private readonly MemoryStream _stream;
    private Boolean _disposed;

    /// <summary>初始化 Amf0Encoder 实例</summary>
    public Amf0Encoder() => _stream = new MemoryStream(256);

    /// <summary>获取长度</summary>
    public Int32 Length => (Int32)_stream.Length;
    /// <summary>转换为字节数组</summary>
    /// <returns>序列化后的字节数组</returns>
    public Byte[] ToArray() => _stream.ToArray();

    /// <summary>写入 AMF0 数值</summary>
    /// <param name="value">要写入的值</param>
    public void WriteNumber(Double value)
    {
        _stream.WriteByte(0x00); // type marker
        var buf = new Byte[8];
        var w = new SpanWriter(buf) { IsLittleEndian = false };
        w.Write(value);
        _stream.Write(buf, 0, 8);
    }

    /// <summary>写入 AMF0 布尔值</summary>
    /// <param name="value">要写入的值</param>
    public void WriteBoolean(Boolean value)
    {
        _stream.WriteByte(0x01);
        _stream.WriteByte(value ? (Byte)0x01 : (Byte)0x00);
    }

    /// <summary>写入 AMF0 字符串</summary>
    /// <param name="value">要写入的值</param>
    public void WriteString(String value)
    {
        _stream.WriteByte(0x02);
        var b = Encoding.UTF8.GetBytes(value ?? "");
        WriteUInt16BE((UInt16)b.Length);
        _stream.Write(b, 0, b.Length);
    }

    /// <summary>写入 AMF0 对象</summary>
    /// <param name="key">键名</param>
    /// <param name="value">要写入的值</param>
    public void WriteObject(String key, Amf0Encoder value)
    {
        _stream.WriteByte(0x03); // object marker
        // key-value pairs
        var keyBytes = Encoding.UTF8.GetBytes(key);
        WriteUInt16BE((UInt16)keyBytes.Length);
        _stream.Write(keyBytes, 0, keyBytes.Length);
        // nested value
        var nested = value.ToArray();
        _stream.Write(nested, 0, nested.Length);
        // object end marker
        WriteUInt24BE(0x000009); // UTF-8-empty + object end
    }

    /// <summary>开始写入 AMF0 对象</summary>
    public void WriteObjectBegin()
    {
        _stream.WriteByte(0x03);
    }

    /// <summary>写入 AMF0 对象属性</summary>
    /// <param name="name">名称</param>
    /// <param name="value">要写入的值</param>
    public void WriteObjectProperty(String name, String value)
    {
        var keyBytes = Encoding.UTF8.GetBytes(name);
        WriteUInt16BE((UInt16)keyBytes.Length);
        _stream.Write(keyBytes, 0, keyBytes.Length);
        // string value
        _stream.WriteByte(0x02);
        var valBytes = Encoding.UTF8.GetBytes(value ?? "");
        WriteUInt16BE((UInt16)valBytes.Length);
        _stream.Write(valBytes, 0, valBytes.Length);
    }

    /// <summary>写入 AMF0 对象属性</summary>
    /// <param name="name">名称</param>
    /// <param name="value">要写入的值</param>
    public void WriteObjectProperty(String name, Double value)
    {
        var keyBytes = Encoding.UTF8.GetBytes(name);
        WriteUInt16BE((UInt16)keyBytes.Length);
        _stream.Write(keyBytes, 0, keyBytes.Length);
        WriteNumber(value);
    }

    /// <summary>写入 AMF0 对象属性</summary>
    /// <param name="name">名称</param>
    /// <param name="value">要写入的值</param>
    public void WriteObjectProperty(String name, Boolean value)
    {
        var keyBytes = Encoding.UTF8.GetBytes(name);
        WriteUInt16BE((UInt16)keyBytes.Length);
        _stream.Write(keyBytes, 0, keyBytes.Length);
        WriteBoolean(value);
    }

    /// <summary>结束写入 AMF0 对象</summary>
    public void WriteObjectEnd()
    {
        WriteUInt24BE(0x000009); // UTF-8-empty terminator
    }

    /// <summary>写入 AMF0 空值</summary>
    public void WriteNull()
    {
        _stream.WriteByte(0x05);
    }

    /// <summary>写入 AMF0 ECMA 数组</summary>
    /// <param name="count">数量</param>
    public void WriteEcmaArray(Int32 count)
    {
        _stream.WriteByte(0x08); // ECMA array marker
        WriteUInt32BE((UInt32)count);
    }

    private void WriteUInt16BE(UInt16 v)
    {
        var buf = new Byte[2];
        var w = new SpanWriter(buf) { IsLittleEndian = false };
        w.Write(v);
        _stream.Write(buf, 0, 2);
    }

    private void WriteUInt24BE(Int32 v)
    {
        _stream.WriteByte((Byte)(v >> 16));
        _stream.WriteByte((Byte)(v >> 8));
        _stream.WriteByte((Byte)v);
    }

    private void WriteUInt32BE(UInt32 v)
    {
        var buf = new Byte[4];
        var w = new SpanWriter(buf) { IsLittleEndian = false };
        w.Write(v);
        _stream.Write(buf, 0, 4);
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stream?.Dispose();
    }
}

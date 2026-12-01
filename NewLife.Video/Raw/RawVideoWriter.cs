using NewLife.Data;
using NewLife.Video.Containers;

namespace NewLife.Video.Raw;

/// <summary>原始视频帧写入器。将原始像素数据（YUV/RGB）逐帧写入文件</summary>
public class RawVideoWriter : IVideoContainerWriter
{
    private readonly FileStream _stream;
    private Int32 _width;
    private Int32 _height;
    private VideoTypes _pixelFormat;

    /// <summary>初始化 RawVideoWriter 实例</summary>
    /// <param name="filePath">文件路径</param>
    public RawVideoWriter(String filePath)
    {
        _stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
    }

    /// <summary>写入流元数据</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <param name="codecType">编码类型</param>
    /// <param name="frameRate">帧率</param>
    public void WriteMetadata(Int32 width, Int32 height, VideoTypes codecType, Double frameRate)
    {
        _width = width;
        _height = height;
        _pixelFormat = codecType;
    }

    /// <summary>写入一帧视频</summary>
    /// <param name="packet">视频数据包</param>
    public void WriteFrame(VPacket packet)
    {
        if (packet?.Data == null) return;
        if (packet.Data.TryGetArray(out var seg))
            _stream.Write(seg.Array, seg.Offset, seg.Count);
        else
        {
            var data = packet.Data.ToArray();
            _stream.Write(data, 0, data.Length);
        }
    }

    /// <summary>刷新并写出缓冲数据</summary>
    public void Flush() => _stream.Flush();

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Flush();
        _stream?.Dispose();
    }
    private Boolean _disposed;
}

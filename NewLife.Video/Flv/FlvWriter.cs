using NewLife.Video.Containers;

namespace NewLife.Video.Flv;

/// <summary>FLV 容器写入器。将视频/音频编码数据封装为 FLV 文件</summary>
/// <remarks>
/// 内部复用 <see cref="FlvMuxer"/>，自动写入 FLV 头、onMetaData 和 AVC/HEVC 序列头。
/// 视频载荷会转换为 AVCC 长度前缀格式，生成的 FLV 可被标准播放器读取。
/// </remarks>
public class FlvWriter : IVideoContainerWriter
{
    private readonly FlvMuxer _muxer;
    private Boolean _disposed;

    /// <summary>创建 FLV 写入器</summary>
    /// <param name="filePath">输出文件路径</param>
    public FlvWriter(String filePath)
    {
        if (filePath == null) throw new ArgumentNullException(nameof(filePath));

        var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        _muxer = new FlvMuxer(stream);
    }

    /// <summary>写入视频元数据</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <param name="codecType">编码类型</param>
    /// <param name="frameRate">帧率</param>
    public void WriteMetadata(Int32 width, Int32 height, VideoTypes codecType, Double frameRate) =>
        _muxer.WriteHeader(width, height, codecType, frameRate);

    /// <summary>写入一帧视频数据</summary>
    /// <param name="packet">视频数据包（Annex B）</param>
    public void WriteFrame(VPacket packet) => _muxer.WriteVideo(packet);

    /// <summary>写入音频元数据</summary>
    /// <param name="sampleRate">采样率</param>
    /// <param name="channels">声道数</param>
    /// <param name="sampleBits">采样位深</param>
    public void WriteAudioMetadata(Int32 sampleRate = 44100, Int32 channels = 2, Int32 sampleBits = 16) =>
        _muxer.WriteAudioMetadata(sampleRate, channels, sampleBits);

    /// <summary>写入一帧音频数据</summary>
    /// <param name="data">AAC 裸帧或 ADTS 数据</param>
    /// <param name="timestamp">时间戳（毫秒）</param>
    /// <param name="isSequenceHeader">是否为 AAC AudioSpecificConfig</param>
    public void WriteAudioFrame(Byte[] data, Int64 timestamp, Boolean isSequenceHeader = false) =>
        _muxer.WriteAudio(data, timestamp, isSequenceHeader);

    /// <summary>写入 onMetaData。元数据已在写入 FLV 头时自动写入，此方法保留用于兼容</summary>
    public void WriteScriptTag() { }

    /// <summary>刷新缓冲区</summary>
    public void Flush() => _muxer.Flush();

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _muxer.Dispose();
    }
}

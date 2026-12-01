namespace NewLife.Video.Containers;

/// <summary>音频轨信息</summary>
public class AudioTrackInfo
{
    /// <summary>采样率（Hz）</summary>
    public Int32 SampleRate { get; set; }

    /// <summary>声道数</summary>
    public Int32 Channels { get; set; }

    /// <summary>AudioSpecificConfig（AAC），未知时为 null</summary>
    public Byte[] AudioSpecificConfig { get; set; }

    /// <summary>是否 AAC 编码</summary>
    public Boolean IsAac { get; set; } = true;

    /// <summary>是否包含有效元数据</summary>
    public Boolean IsValid => SampleRate > 0;
}

/// <summary>AAC 音频帧</summary>
public class AacFrame
{
    /// <summary>裸 AAC 帧数据（不含 ADTS 头）</summary>
    public Byte[] Data { get; set; }

    /// <summary>时间戳（毫秒）</summary>
    public Int64 Timestamp { get; set; }

    /// <summary>帧内采样数（AAC-LC 固定 1024）</summary>
    public Int32 SampleCount { get; set; } = 1024;
}

/// <summary>音频轨读取器接口。从容器中解封装 AAC 音频帧</summary>
public interface IAudioTrackReader : IDisposable
{
    /// <summary>音频轨信息；部分容器需读到首帧后才能确定采样率</summary>
    AudioTrackInfo AudioInfo { get; }

    /// <summary>音频帧总数；未知时为 -1</summary>
    Int64 TotalFrames { get; }

    /// <summary>读取下一个音频帧</summary>
    /// <returns>音频帧；到达末尾返回 null</returns>
    AacFrame ReadAudioFrame();
}

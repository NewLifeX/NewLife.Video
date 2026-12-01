namespace NewLife.Video.Streaming;

/// <summary>播放器控制接口。统一播放/暂停/停止/跳转与帧回调</summary>
/// <remarks>由 <see cref="FfmpegPlayer"/> 实现，便于上层以接口方式替换播放引擎或做单元测试替身。</remarks>
public interface IPlayerControl : IDisposable
{
    /// <summary>是否正在播放（暂停时为 false）</summary>
    Boolean IsPlaying { get; }

    /// <summary>视频宽度（探测后更新，未知为 0）</summary>
    Int32 Width { get; }

    /// <summary>视频高度（探测后更新，未知为 0）</summary>
    Int32 Height { get; }

    /// <summary>当前帧率统计</summary>
    Double FrameRate { get; }

    /// <summary>帧解码完成事件</summary>
    event EventHandler<VideoFrame> FrameDecoded;

    /// <summary>播放状态变化事件</summary>
    event EventHandler<PlayState> StateChanged;

    /// <summary>打开媒体源（RTSP/RTMP/HLS 或本地文件）</summary>
    /// <param name="url">媒体地址</param>
    void Open(String url);

    /// <summary>开始播放</summary>
    void Play();

    /// <summary>暂停或继续</summary>
    void Pause();

    /// <summary>停止播放并释放解码进程</summary>
    void Stop();

    /// <summary>跳转到指定时间位置（仅对本地文件等可定位源有效）</summary>
    /// <param name="position">目标位置</param>
    void Seek(TimeSpan position);
}

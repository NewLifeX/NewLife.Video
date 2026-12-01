namespace NewLife.Video.Distribution;

/// <summary>流订阅。每个订阅者拥有独立的有界队列，从流中心接收视频帧</summary>
/// <remarks>
/// 订阅者收到 <see cref="VPacket"/> 后负责释放；若 <see cref="VPacket.Data"/> 是池化句柄，
/// 未释放会导致缓冲区无法归还内存池。建议使用 <c>using var packet = await subscription.ReadAsync(ct);</c>。
/// 单个订阅只允许一个读取者。
/// </remarks>
public sealed class StreamSubscription : IDisposable
{
    private readonly StreamBuffer _buffer;
    private readonly Action<StreamSubscription> _onDispose;
    private Boolean _disposed;

    /// <summary>流标识</summary>
    public String StreamId { get; }

    /// <summary>队列容量（帧）</summary>
    public Int32 Capacity => _buffer.Capacity;

    /// <summary>已因溢出丢弃的帧数</summary>
    public Int64 DroppedFrames => _buffer.Dropped;

    /// <summary>是否正在等待关键帧</summary>
    public Boolean IsWaitingKeyFrame => _buffer.IsWaitingKeyFrame;

    internal StreamBuffer Buffer => _buffer;

    internal StreamSubscription(String streamId, StreamBuffer buffer, Action<StreamSubscription> onDispose)
    {
        StreamId = streamId;
        _buffer = buffer;
        _onDispose = onDispose;
    }

    /// <summary>异步读取一帧。流关闭或取消时返回 null</summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>视频数据包，调用方负责释放</returns>
    public Task<VPacket> ReadAsync(CancellationToken cancellationToken = default) => _buffer.ReadAsync(cancellationToken);

    /// <summary>尝试读取一帧</summary>
    /// <param name="packet">视频数据包，调用方负责释放</param>
    /// <returns>是否读到</returns>
    public Boolean TryRead(out VPacket packet) => _buffer.TryRead(out packet);

    /// <summary>释放订阅并从流中心移除</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _buffer.Dispose();
        _onDispose?.Invoke(this);
    }
}

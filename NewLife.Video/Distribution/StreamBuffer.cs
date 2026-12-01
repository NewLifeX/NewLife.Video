using System.Threading;

namespace NewLife.Video.Distribution;

/// <summary>单订阅者有界帧队列。队列溢出时清空并等待关键帧，避免下游解码器花屏</summary>
internal sealed class StreamBuffer : IDisposable
{
    private readonly Queue<VPacket> _queue = [];
    private readonly Object _lock = new();
    private readonly SemaphoreSlim _semaphore = new(0);
    private readonly CancellationTokenSource _disposeCts = new();

    private volatile Boolean _disposed;
    private Boolean _waitingKeyFrame;
    private Int64 _dropped;

    /// <summary>队列容量</summary>
    public Int32 Capacity { get; }

    /// <summary>已丢弃帧数</summary>
    public Int64 Dropped => Interlocked.Read(ref _dropped);

    /// <summary>是否正在等待关键帧</summary>
    public Boolean IsWaitingKeyFrame
    {
        get { lock (_lock) return _waitingKeyFrame; }
    }

    /// <summary>创建有界帧队列</summary>
    /// <param name="capacity">容量（帧）</param>
    public StreamBuffer(Int32 capacity)
    {
        Capacity = capacity > 0 ? capacity : 32;
    }

    /// <summary>写入一帧。返回 false 表示帧被丢弃（调用方无需再释放）</summary>
    /// <param name="packet">视频数据包，所有权转移给队列</param>
    /// <returns>是否入队</returns>
    public Boolean Write(VPacket packet)
    {
        if (packet == null) return false;

        lock (_lock)
        {
            if (_disposed)
            {
                packet.Dispose();
                return false;
            }

            if (_waitingKeyFrame && !packet.IsKeyFrame)
            {
                Drop(packet);
                return false;
            }

            if (_queue.Count >= Capacity)
            {
                // 清空积压，丢弃到下一个关键帧为止
                while (_queue.Count > 0)
                {
                    var old = _queue.Dequeue();
                    old.Dispose();
                    Interlocked.Increment(ref _dropped);
                }
                _waitingKeyFrame = true;

                if (!packet.IsKeyFrame)
                {
                    Drop(packet);
                    return false;
                }
            }

            _waitingKeyFrame = false;
            _queue.Enqueue(packet);
            _semaphore.Release();
        }

        return true;
    }

    /// <summary>异步读取一帧。流关闭时返回 null</summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>视频数据包，调用方负责释放</returns>
    public async Task<VPacket> ReadAsync(CancellationToken cancellationToken)
    {
        if (_disposed) return null;

        CancellationTokenSource linked;
        try
        {
            linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeCts.Token);
        }
        catch (ObjectDisposedException)
        {
            return null;
        }

        using (linked)
        {
            try
            {
                await _semaphore.WaitAsync(linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (ObjectDisposedException)
            {
                return null;
            }
        }

        lock (_lock)
        {
            if (_disposed) return null;
            if (_queue.Count == 0) return null;
            return _queue.Dequeue();
        }
    }

    /// <summary>尝试读取一帧</summary>
    /// <param name="packet">视频数据包，调用方负责释放</param>
    /// <returns>是否读到</returns>
    public Boolean TryRead(out VPacket packet)
    {
        lock (_lock)
        {
            packet = null;
            if (_disposed || _queue.Count == 0) return false;
            packet = _queue.Dequeue();
            return true;
        }
    }

    /// <summary>释放队列与残留帧</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;

            while (_queue.Count > 0)
            {
                var packet = _queue.Dequeue();
                packet.Dispose();
            }
        }

        _disposeCts.Cancel();
        _disposeCts.Dispose();
        _semaphore.Dispose();
    }

    private void Drop(VPacket packet)
    {
        packet.Dispose();
        Interlocked.Increment(ref _dropped);
    }
}

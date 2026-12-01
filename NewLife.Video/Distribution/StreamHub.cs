using NewLife.Data;
using System.Collections.Concurrent;

namespace NewLife.Video.Distribution;

/// <summary>媒体流分发中心。接收任意来源的视频帧，按流标识分发给多个订阅者</summary>
/// <remarks>
/// 设计要点：
/// <list type="bullet">
/// <item>每个订阅者独立有界队列，慢订阅者不会阻塞发布者；</item>
/// <item>队列溢出时清空积压并等待下一个关键帧，避免下游解码器花屏；</item>
/// <item>缓存首个关键帧中的 SPS/PPS/VPS，迟到订阅者可立即拿到解码器配置；</item>
/// <item>使用 <see cref="OwnerPacket"/> 切片共享底层缓冲，多订阅不重复拷贝。</item>
/// </list>
/// 发布者保留自己的数据所有权；订阅者收到的每一帧都必须释放。
/// </remarks>
public sealed class StreamHub : IDisposable
{
    private readonly ConcurrentDictionary<String, StreamContext> _streams = new(StringComparer.Ordinal);
    private Boolean _disposed;

    /// <summary>注册一路媒体流</summary>
    /// <param name="streamId">流标识</param>
    /// <param name="options">分发选项，为 null 时使用默认值</param>
    /// <returns>流信息快照</returns>
    public StreamInfo RegisterStream(String streamId, StreamOptions options = null)
    {
        if (streamId == null) throw new ArgumentNullException(nameof(streamId));
        if (streamId.Length == 0) throw new ArgumentException(L.T("Stream ID cannot be empty."), nameof(streamId));

        var ctx = _streams.GetOrAdd(streamId, id => new StreamContext(id, options ?? new StreamOptions()));
        return ctx.GetInfo();
    }

    /// <summary>注销一路媒体流，并释放全部订阅</summary>
    /// <param name="streamId">流标识</param>
    /// <returns>是否找到并移除</returns>
    public Boolean UnregisterStream(String streamId)
    {
        if (streamId == null) return false;
        if (!_streams.TryRemove(streamId, out var ctx)) return false;

        ctx.Dispose();
        return true;
    }

    /// <summary>订阅一路媒体流</summary>
    /// <param name="streamId">流标识</param>
    /// <param name="capacity">队列容量，0 表示使用流选项</param>
    /// <returns>订阅实例；流不存在时返回 null</returns>
    public StreamSubscription Subscribe(String streamId, Int32 capacity = 0)
    {
        if (streamId == null) throw new ArgumentNullException(nameof(streamId));

        if (!_streams.TryGetValue(streamId, out var ctx)) return null;

        var queueCapacity = capacity > 0 ? capacity : ctx.Options.QueueCapacity;
        var buffer = new StreamBuffer(queueCapacity);
        var subscription = new StreamSubscription(streamId, buffer, OnSubscriptionDisposed);
        ctx.Add(subscription);
        return subscription;
    }

    /// <summary>发布一帧视频数据</summary>
    /// <param name="streamId">流标识</param>
    /// <param name="packet">视频数据包；发布后调用方仍保留自己的引用</param>
    public void Publish(String streamId, VPacket packet)
    {
        if (streamId == null) throw new ArgumentNullException(nameof(streamId));
        if (packet?.Data == null) return;
        if (_disposed) return;

        var ctx = _streams.GetOrAdd(streamId, id => new StreamContext(id, new StreamOptions()));

        var isKeyFrame = packet.IsKeyFrame;
        var owner = packet.Data as OwnerPacket;
        var temporary = false;
        if (owner == null)
        {
            owner = new OwnerPacket(packet.Data.Length);
            packet.Data.GetSpan().CopyTo(owner.GetSpan());
            temporary = true;
        }

        try
        {
            var span = owner.GetSpan();
            if (!isKeyFrame && (packet.CodecType == VideoTypes.H264 || packet.CodecType == VideoTypes.H265))
                isKeyFrame = VideoCodecConfig.ContainsKeyFrame(span, packet.CodecType);

            VideoCodecConfig config = null;
            if (isKeyFrame)
            {
                var current = ctx.GetInfo();
                if (current?.VideoConfig == null)
                    config = VideoCodecConfig.Parse(span, packet.CodecType);
            }

            ctx.Update(packet, isKeyFrame, config);

            var subscriptions = ctx.GetSubscriptions();
            if (subscriptions.Length == 0) return;

            foreach (var subscription in subscriptions)
            {
                var slice = owner.Slice(0, owner.Length);
                var copy = new VPacket(slice, packet.CodecType)
                {
                    PTS = packet.PTS,
                    DTS = packet.DTS,
                    IsKeyFrame = isKeyFrame,
                    FrameIndex = packet.FrameIndex,
                };
                subscription.Buffer.Write(copy);
            }
        }
        finally
        {
            if (temporary) owner.Dispose();
        }
    }

    /// <summary>获取流信息快照</summary>
    /// <param name="streamId">流标识</param>
    /// <returns>流信息；不存在时返回 null</returns>
    public StreamInfo GetInfo(String streamId)
    {
        if (streamId == null) return null;
        return _streams.TryGetValue(streamId, out var ctx) ? ctx.GetInfo() : null;
    }

    /// <summary>获取全部流标识</summary>
    /// <returns>流标识数组</returns>
    public String[] GetStreamIds() => _streams.Keys.ToArray();

    /// <summary>释放流中心及全部订阅</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var ctx in _streams.Values)
            ctx.Dispose();

        _streams.Clear();
    }

    private void OnSubscriptionDisposed(StreamSubscription subscription)
    {
        if (_streams.TryGetValue(subscription.StreamId, out var ctx))
            ctx.Remove(subscription);
    }

    /// <summary>单路流的上下文</summary>
    private sealed class StreamContext : IDisposable
    {
        private readonly Object _sync = new();
        private readonly List<StreamSubscription> _subscriptions = [];
        private StreamInfo _info;
        private Int64 _publishedFrames;
        private Boolean _disposed;

        public String StreamId { get; }

        public StreamOptions Options { get; }

        public StreamContext(String streamId, StreamOptions options)
        {
            StreamId = streamId;
            Options = options;
            _info = new StreamInfo
            {
                StreamId = streamId,
                FrameRate = options.FrameRate,
                LastPublishTime = DateTime.MinValue,
            };
        }

        public StreamInfo GetInfo()
        {
            lock (_sync) return _info;
        }

        public StreamSubscription[] GetSubscriptions()
        {
            lock (_sync) return _subscriptions.ToArray();
        }

        public void Add(StreamSubscription subscription)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    subscription.Dispose();
                    return;
                }

                _subscriptions.Add(subscription);
                _info = Copy(_info, subscriberCount: _subscriptions.Count);
            }
        }

        public void Remove(StreamSubscription subscription)
        {
            lock (_sync)
            {
                _subscriptions.Remove(subscription);
                _info = Copy(_info, subscriberCount: _subscriptions.Count);
            }
        }

        public void Update(VPacket packet, Boolean isKeyFrame, VideoCodecConfig config)
        {
            lock (_sync)
            {
                _publishedFrames++;
                _info = new StreamInfo
                {
                    StreamId = StreamId,
                    CodecType = packet.CodecType != VideoTypes.Unknown ? packet.CodecType : _info.CodecType,
                    VideoConfig = config ?? _info.VideoConfig,
                    HasKeyFrame = _info.HasKeyFrame || isKeyFrame,
                    LastPts = packet.PTS,
                    LastPublishTime = DateTime.Now,
                    PublishedFrames = _publishedFrames,
                    DroppedFrames = _subscriptions.Sum(s => s.DroppedFrames),
                    SubscriberCount = _subscriptions.Count,
                    FrameRate = Options.FrameRate,
                };
            }
        }

        public void Dispose()
        {
            StreamSubscription[] subscriptions;
            lock (_sync)
            {
                if (_disposed) return;
                _disposed = true;
                subscriptions = _subscriptions.ToArray();
                _subscriptions.Clear();
                _info = Copy(_info, subscriberCount: 0);
            }

            foreach (var subscription in subscriptions)
                subscription.Dispose();
        }

        private static StreamInfo Copy(StreamInfo info, Int32 subscriberCount) => new()
        {
            StreamId = info.StreamId,
            CodecType = info.CodecType,
            VideoConfig = info.VideoConfig,
            HasKeyFrame = info.HasKeyFrame,
            LastPts = info.LastPts,
            LastPublishTime = info.LastPublishTime,
            PublishedFrames = info.PublishedFrames,
            DroppedFrames = info.DroppedFrames,
            SubscriberCount = subscriberCount,
            FrameRate = info.FrameRate,
        };
    }
}

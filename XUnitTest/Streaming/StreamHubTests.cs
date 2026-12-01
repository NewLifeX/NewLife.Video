using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Distribution;
using Xunit;

namespace XUnitTest.Streaming;

public class StreamHubTests
{
    private static VPacket CreatePacket(Byte value, Boolean keyFrame = false, Int64 pts = 0)
    {
        var data = new Byte[32];
        for (var i = 0; i < data.Length; i++) data[i] = value;
        return new VPacket(new ArrayPacket(data), VideoTypes.H264)
        {
            IsKeyFrame = keyFrame,
            PTS = pts,
        };
    }

    [Fact(DisplayName = "流中心多订阅者收到相同数据")]
    public async Task Publish_MultipleSubscribers_ReceiveSameData()
    {
        using var hub = new StreamHub();
        hub.RegisterStream("cam");
        using var sub1 = hub.Subscribe("cam");
        using var sub2 = hub.Subscribe("cam");

        hub.Publish("cam", CreatePacket(0x11, true, 100));

        using var p1 = await sub1.ReadAsync();
        using var p2 = await sub2.ReadAsync();

        Assert.NotNull(p1);
        Assert.NotNull(p2);
        Assert.Equal(p1.Data.ToArray(), p2.Data.ToArray());
        Assert.Equal(100, p1.PTS);
        Assert.True(p1.IsKeyFrame);
    }

    [Fact(DisplayName = "发布后释放原句柄订阅者仍可读取")]
    public async Task Publish_OwnerPacket_KeepsDataAlive()
    {
        using var hub = new StreamHub();
        hub.RegisterStream("cam");
        using var sub = hub.Subscribe("cam");

        var owner = new OwnerPacket(16);
        for (var i = 0; i < 16; i++) owner.GetSpan()[i] = (Byte)i;
        var packet = new VPacket(owner, VideoTypes.H264) { IsKeyFrame = true };

        hub.Publish("cam", packet);
        owner.Dispose();

        using var received = await sub.ReadAsync();
        Assert.NotNull(received);
        Assert.Equal(16, received.Data.Length);
        Assert.Equal(5, received.Data[5]);
    }

    [Fact(DisplayName = "队列溢出清空并等待关键帧")]
    public async Task Overflow_ClearsQueueAndWaitsKeyFrame()
    {
        using var hub = new StreamHub();
        hub.RegisterStream("cam");
        using var sub = hub.Subscribe("cam", 2);

        hub.Publish("cam", CreatePacket(1, false, 1));
        hub.Publish("cam", CreatePacket(2, false, 2));
        hub.Publish("cam", CreatePacket(3, false, 3));

        Assert.True(sub.IsWaitingKeyFrame);
        Assert.False(sub.TryRead(out _));

        hub.Publish("cam", CreatePacket(4, false, 4));
        Assert.False(sub.TryRead(out _));

        hub.Publish("cam", CreatePacket(5, true, 5));
        Assert.True(sub.TryRead(out var frame));
        using (frame)
        {
            Assert.True(frame.IsKeyFrame);
            Assert.Equal(5, frame.PTS);
        }
    }

    [Fact(DisplayName = "注销流后订阅返回空")]
    public async Task UnregisterStream_EndsSubscription()
    {
        using var hub = new StreamHub();
        hub.RegisterStream("cam");
        var sub = hub.Subscribe("cam");

        Assert.True(hub.UnregisterStream("cam"));

        var packet = await sub.ReadAsync();
        Assert.Null(packet);
        sub.Dispose();
    }

    [Fact(DisplayName = "关键帧后流信息带解码器配置")]
    public void Publish_KeyFrame_UpdatesInfo()
    {
        using var hub = new StreamHub();
        hub.RegisterStream("cam");
        using var sub = hub.Subscribe("cam");

        var sps = new Byte[] { 0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80 };
        var pps = new Byte[] { 0x68, 0xCE, 0x3C, 0x80 };
        var idr = new Byte[] { 0x65, 0x88, 0x84, 0x00 };
        var frame = new Byte[3 + sps.Length + 3 + pps.Length + 3 + idr.Length];
        var offset = 0;
        foreach (var nal in new[] { sps, pps, idr })
        {
            frame[offset++] = 0;
            frame[offset++] = 0;
            frame[offset++] = 1;
            Array.Copy(nal, 0, frame, offset, nal.Length);
            offset += nal.Length;
        }

        hub.Publish("cam", new VPacket(new ArrayPacket(frame), VideoTypes.H264) { IsKeyFrame = true });

        var info = hub.GetInfo("cam");
        Assert.NotNull(info);
        Assert.True(info.HasKeyFrame);
        Assert.NotNull(info.VideoConfig);
        Assert.True(info.VideoConfig.IsValid);
        Assert.Equal(1, info.SubscriberCount);
    }

    [Fact(DisplayName = "释放流中心后发布不抛异常")]
    public void Publish_AfterDispose_NoThrow()
    {
        var hub = new StreamHub();
        hub.Dispose();

        hub.Publish("cam", CreatePacket(1, true));
    }
}

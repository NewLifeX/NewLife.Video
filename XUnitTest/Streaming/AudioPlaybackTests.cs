using NewLife.Video.Streaming;
using Xunit;

namespace XUnitTest.Streaming;

public class AudioPlaybackTests
{
    [Fact(DisplayName = "音量缩放半幅样本")]
    public void ApplyVolume_Half()
    {
        var pcm = new Byte[] { 0x00, 0x40, 0x00, 0xC0 }; // 16384, -16384
        var settings = new PcmAudioSettings { Volume = 0.5 };

        PcmAudioProcessor.ApplyVolume(pcm, settings);

        Assert.Equal(8192, BitConverter.ToInt16(pcm, 0));
        Assert.Equal(-8192, BitConverter.ToInt16(pcm, 2));
    }

    [Fact(DisplayName = "静音清零 PCM")]
    public void ApplyVolume_Muted_Clears()
    {
        var pcm = new Byte[] { 0xFF, 0x7F, 0xFF, 0x7F };
        var settings = new PcmAudioSettings { Muted = true };

        PcmAudioProcessor.ApplyVolume(pcm, settings);

        Assert.All(pcm, b => Assert.Equal(0, b));
    }

    [Fact(DisplayName = "音量 1.0 保持原始样本")]
    public void ApplyVolume_Unity_NoChange()
    {
        var pcm = new Byte[] { 0x34, 0x12, 0x78, 0x56 };
        var original = (Byte[])pcm.Clone();

        PcmAudioProcessor.ApplyVolume(pcm, new PcmAudioSettings { Volume = 1.0 });

        Assert.Equal(original, pcm);
    }

    [Fact(DisplayName = "空音频输出按采样统计帧数")]
    public void NullAudioSink_CountsSamples()
    {
        var sink = new NullAudioSink(8000, 1) { Pacing = false };
        var pcm = new Byte[3200]; // 1600 samples * 2 bytes

        sink.Write(pcm);

        Assert.Equal(1600, sink.SamplesWritten);
        Assert.Equal(8000, sink.SampleRate);
        Assert.Equal(1, sink.Channels);
    }

    [Fact(DisplayName = "WAV 文件输出生成合法 RIFF 头并回填长度")]
    public void WaveFileAudioSink_WritesValidWav()
    {
        var path = TestFile.GetTempPath(".wav");
        try
        {
            using (var sink = new WaveFileAudioSink(path, 8000, 1))
            {
                sink.Write(new Byte[160]);
            }

            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length >= 44);
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(bytes, 8, 4));
            Assert.Equal("fmt ", System.Text.Encoding.ASCII.GetString(bytes, 12, 4));
            Assert.Equal("data", System.Text.Encoding.ASCII.GetString(bytes, 36, 4));
            Assert.Equal(160, BitConverter.ToInt32(bytes, 40));
            Assert.Equal(8000, BitConverter.ToInt32(bytes, 24));
            Assert.Equal(1, BitConverter.ToInt16(bytes, 22));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact(DisplayName = "音视频同步以音频时钟为准建议等待/渲染/丢帧")]
    public void AvSync_Controller()
    {
        var sync = new AvSyncController { AudioSampleRate = 1000, AudioChannels = 1, DropThresholdMs = 120 };
        sync.Start(DateTime.UtcNow);

        Assert.False(sync.HasAudio);

        // 未收到音频时回退到墙钟，TickCount64 精度约 10~16ms，允许少量已流逝时间
        Assert.InRange(sync.GetAudioClockMs(), 0, 100);

        // 输出 1 秒音频（1000 帧）
        sync.ReportAudioFrames(1000);
        Assert.True(sync.HasAudio);
        Assert.Equal(1000, sync.GetAudioClockMs());

        var wait = sync.SyncVideo(1100);
        Assert.Equal(AvSyncAction.Wait, wait.Action);
        Assert.True(wait.DelayMs >= 90);

        var render = sync.SyncVideo(1000);
        Assert.Equal(AvSyncAction.Render, render.Action);

        var drop = sync.SyncVideo(700);
        Assert.Equal(AvSyncAction.Drop, drop.Action);
    }

    [Fact(DisplayName = "FFmpeg 音频播放器校验参数与启动失败")]
    public void FfmpegAudioPlayer_Validation()
    {
        Assert.Throws<ArgumentNullException>(() => new FfmpegAudioPlayer(null));

        var sink = new NullAudioSink(8000, 1);
        using var player = new FfmpegAudioPlayer(sink);

        Assert.Equal(8000, player.Settings.SampleRate);
        Assert.False(player.IsPlaying);
        Assert.Throws<ArgumentNullException>(() => player.Start(null));
    }
}

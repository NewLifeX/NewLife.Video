using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Containers;
using NewLife.Video.FMp4;
using NewLife.Video.Ts;
using Xunit;

namespace XUnitTest.Containers;

public class AudioTrackTests
{
    [Fact(DisplayName = "MP4 音视频封装后音轨可解封装")]
    public void Mp4_AudioVideo_RoundTrip()
    {
        var path = TestFile.GetTempPath(".mp4");
        try
        {
            var audioFrames = MakeAudioFrames(4);
            using (var w = new Mp4Writer(path))
            {
                w.WriteMetadata(320, 240, VideoTypes.H264, 25);
                w.WriteAudioMetadata(8000, 1);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeAnnexBKeyFrame()), CodecType = VideoTypes.H264, IsKeyFrame = true });
                foreach (var frame in audioFrames)
                    w.WriteAudioFrame(new VPacket { Data = new ArrayPacket(frame) });
            }

            using var r = new Mp4AudioReader(path);
            Assert.Equal(8000, r.AudioInfo.SampleRate);
            Assert.Equal(1, r.AudioInfo.Channels);
            Assert.NotNull(r.AudioInfo.AudioSpecificConfig);
            Assert.Equal(audioFrames.Length, r.TotalFrames);

            for (var i = 0; i < audioFrames.Length; i++)
            {
                var frame = r.ReadAudioFrame();
                Assert.NotNull(frame);
                Assert.Equal(audioFrames[i], frame.Data);
                Assert.Equal(i * 128L, frame.Timestamp); // 1024/8000*1000 = 128ms
            }
            Assert.Null(r.ReadAudioFrame());
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "MP4 流式写入模式可读回视频与音频")]
    public void Mp4_StreamingMode_RoundTrip()
    {
        var path = TestFile.GetTempPath(".mp4");
        try
        {
            var audioFrames = MakeAudioFrames(3);
            using (var w = new Mp4Writer(path, true))
            {
                Assert.True(w.IsStreaming);
                w.WriteMetadata(320, 240, VideoTypes.H264, 25);
                w.WriteAudioMetadata(16000, 2);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeAnnexBKeyFrame()), CodecType = VideoTypes.H264, IsKeyFrame = true });
                w.WriteFrame(new VPacket { Data = new ArrayPacket(new Byte[] { 0x00, 0x00, 0x00, 0x01, 0x41, 0x9A, 0x80 }), CodecType = VideoTypes.H264 });
                foreach (var frame in audioFrames)
                    w.WriteAudioFrame(new VPacket { Data = new ArrayPacket(frame) });
                w.Flush();
            }

            Assert.True(new FileInfo(path).Length > 0);

            using (var vr = new Mp4Reader(path))
            {
                Assert.Equal(VideoTypes.H264, vr.VideoCodecType);
                Assert.Equal(320, vr.VideoWidth);
                var f1 = vr.ReadFrame();
                Assert.NotNull(f1);
                Assert.True(f1.Data.Total > 0);
                var f2 = vr.ReadFrame();
                Assert.NotNull(f2);
                Assert.True(f2.Data.Total > 0);
            }

            using var ar = new Mp4AudioReader(path);
            Assert.Equal(2, ar.AudioInfo.Channels);
            Assert.Equal(audioFrames.Length, ar.TotalFrames);
            for (var i = 0; i < audioFrames.Length; i++)
                Assert.Equal(audioFrames[i], ar.ReadAudioFrame().Data);
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "MP4 未写音频元数据时写音频帧抛异常")]
    public void Mp4_AudioFrameWithoutMetadata_Throws()
    {
        var path = TestFile.GetTempPath(".mp4");
        try
        {
            using var w = new Mp4Writer(path);
            w.WriteMetadata(320, 240, VideoTypes.H264, 25);

            Assert.Throws<InvalidOperationException>(() => w.WriteAudioFrame(new VPacket { Data = new ArrayPacket(new Byte[10]) }));
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "AAC AudioSpecificConfig 按采样率与声道生成")]
    public void BuildAacSpecificConfig_Standard()
    {
        var asc = Mp4Writer.BuildAacSpecificConfig(44100, 2);

        Assert.Equal(2, asc.Length);
        // AAC-LC(2) << 3 | index(4)>>1 = 0x12；index 低位 0 << 7 | channel(2) << 3 = 0x10
        Assert.Equal(0x12, asc[0]);
        Assert.Equal(0x10, asc[1]);
        Assert.Equal(4, Mp4Writer.GetSampleRateIndex(44100));
        Assert.Equal(11, Mp4Writer.GetSampleRateIndex(8000));
        Assert.Equal(15, Mp4Writer.GetSampleRateIndex(12345));
    }

    [Fact(DisplayName = "TS 音视频封装后音轨可解封装")]
    public void Ts_AudioVideo_RoundTrip()
    {
        var path = TestFile.GetTempPath(".ts");
        try
        {
            var audioFrames = MakeAudioFrames(3);
            using (var w = new TsWriter(path))
            {
                w.WriteMetadata(320, 240, VideoTypes.H264, 25);
                w.WriteAudioMetadata(8000, 1);
                Assert.True(w.HasAudio);

                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeAnnexBKeyFrame()), CodecType = VideoTypes.H264, IsKeyFrame = true });
                foreach (var frame in audioFrames)
                    w.WriteAudioFrame(new VPacket { Data = new ArrayPacket(frame), PTS = 40 });
            }

            using var r = new TsAudioReader(path);
            Assert.True(r.HasAudio);

            var got = new List<Byte[]>();
            for (var i = 0; i < audioFrames.Length; i++)
            {
                var frame = r.ReadAudioFrame();
                Assert.NotNull(frame);
                got.Add(frame.Data);
            }
            Assert.Null(r.ReadAudioFrame());

            Assert.Equal(8000, r.AudioInfo.SampleRate);
            Assert.Equal(1, r.AudioInfo.Channels);
            for (var i = 0; i < audioFrames.Length; i++)
                Assert.Equal(audioFrames[i], got[i]);
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "TS 未写音频元数据时写音频帧抛异常")]
    public void Ts_AudioFrameWithoutMetadata_Throws()
    {
        var path = TestFile.GetTempPath(".ts");
        try
        {
            using var w = new TsWriter(path);
            w.WriteMetadata(320, 240, VideoTypes.H264, 25);

            Assert.Throws<InvalidOperationException>(() => w.WriteAudioFrame(new VPacket { Data = new ArrayPacket(new Byte[10]) }));
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "TS 无音频轨时音频读取器返回空")]
    public void TsAudioReader_NoAudio_ReturnsNull()
    {
        var path = TestFile.GetTempPath(".ts");
        try
        {
            using (var w = new TsWriter(path))
            {
                w.WriteMetadata(320, 240, VideoTypes.H264, 25);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeAnnexBKeyFrame()), CodecType = VideoTypes.H264, IsKeyFrame = true });
            }

            using var r = new TsAudioReader(path);
            Assert.False(r.HasAudio);
            Assert.Null(r.ReadAudioFrame());
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    #region 辅助

    private static Byte[][] MakeAudioFrames(Int32 count)
    {
        var frames = new Byte[count][];
        for (var i = 0; i < count; i++)
        {
            frames[i] = new Byte[48];
            for (var j = 0; j < frames[i].Length; j++) frames[i][j] = (Byte)(0x20 + i * 7 + j);
        }
        return frames;
    }

    private static Byte[] MakeAnnexBKeyFrame()
    {
        var sps = new Byte[] { 0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80 };
        var pps = new Byte[] { 0x68, 0xCE, 0x3C, 0x80 };
        var idr = new Byte[] { 0x65, 0x88, 0x80 };

        var data = new Byte[4 + sps.Length + 4 + pps.Length + 4 + idr.Length];
        var offset = 0;
        foreach (var nal in new[] { sps, pps, idr })
        {
            data[offset++] = 0; data[offset++] = 0; data[offset++] = 0; data[offset++] = 1;
            Array.Copy(nal, 0, data, offset, nal.Length);
            offset += nal.Length;
        }
        return data;
    }

    #endregion
}

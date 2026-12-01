using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Streaming;
using Xunit;

namespace XUnitTest.Streaming;

public class StreamRecorderTests
{
    [Fact(DisplayName = "录像器按帧数切片并生成回放列表")]
    public void Recorder_RotatesByFrames()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nlvideo-rec-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var recorder = new StreamRecorder(new StreamRecorderOptions
            {
                Directory = dir,
                Extension = ".flv",
                MaxFrames = 2,
            });
            recorder.WriteMetadata(64, 48, VideoTypes.H264, 25);

            recorder.Write(MakePacket(0, true));
            recorder.Write(MakePacket(40, false));
            recorder.Write(MakePacket(80, false));
            recorder.Write(MakePacket(120, true));
            recorder.Write(MakePacket(160, false));
            recorder.Stop();

            var list = recorder.GetRecordings();
            Assert.Equal(2, list.Count);
            Assert.All(list, e => Assert.True(File.Exists(e.FilePath), "录像文件应存在"));
            Assert.True(list[0].FrameCount >= 2, "首段应包含至少 2 帧");
            Assert.True(list[0].Duration > 0);
            Assert.Equal(DateTimeKind.Utc, list[0].StartTime.Kind);
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact(DisplayName = "录像器按时长切片")]
    public void Recorder_RotatesByDuration()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nlvideo-rec-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var recorder = new StreamRecorder(new StreamRecorderOptions
            {
                Directory = dir,
                Extension = ".ts",
                MaxDurationSeconds = 1,
            });
            recorder.WriteMetadata(64, 48, VideoTypes.H264, 25);

            recorder.Write(MakePacket(0, true));
            recorder.Write(MakePacket(500, false));
            recorder.Write(MakePacket(1000, false));
            recorder.Write(MakePacket(1200, true));
            recorder.Stop();

            var list = recorder.GetRecordings();
            Assert.Equal(2, list.Count);
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact(DisplayName = "录像器按文件大小切片")]
    public void Recorder_RotatesByFileSize()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nlvideo-rec-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var recorder = new StreamRecorder(new StreamRecorderOptions
            {
                Directory = dir,
                Extension = ".flv",
                MaxFrames = 1,
                MaxFileSize = 1,
            });
            recorder.WriteMetadata(64, 48, VideoTypes.H264, 25);

            recorder.Write(MakePacket(0, true));
            recorder.Write(MakePacket(40, true));
            recorder.Stop();

            var list = recorder.GetRecordings();
            Assert.Equal(2, list.Count);
            Assert.All(list, e => Assert.True(e.Size > 0));
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }
    [Fact(DisplayName = "录像器按最大文件数清理最旧录像")]
    public void Recorder_CleanupByMaxFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nlvideo-rec-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var recorder = new StreamRecorder(new StreamRecorderOptions
            {
                Directory = dir,
                Extension = ".flv",
                MaxFrames = 1,
                MaxFiles = 1,
            });
            recorder.WriteMetadata(64, 48, VideoTypes.H264, 25);

            for (var i = 0; i < 3; i++)
            {
                recorder.Write(MakePacket(i * 100, true));
                recorder.Write(MakePacket(i * 100 + 40, false));
            }
            recorder.Stop();

            var list = recorder.GetRecordings();
            Assert.Single(list);
            Assert.Single(Directory.GetFiles(dir, "*.flv"));
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact(DisplayName = "录像器在无关键帧时不创建文件")]
    public void Recorder_NonKeyFrameFirst_NoFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nlvideo-rec-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var recorder = new StreamRecorder(new StreamRecorderOptions { Directory = dir });
            recorder.WriteMetadata(64, 48, VideoTypes.H264, 25);

            recorder.Write(MakePacket(0, false));
            recorder.Stop();

            Assert.Empty(recorder.GetRecordings());
            Assert.Empty(Directory.GetFiles(dir));
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact(DisplayName = "录像器未写元数据直接写帧抛异常")]
    public void Recorder_WriteBeforeMetadata_Throws()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nlvideo-rec-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var recorder = new StreamRecorder(new StreamRecorderOptions { Directory = dir });

            Assert.Throws<InvalidOperationException>(() => recorder.Write(MakePacket(0, true)));
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact(DisplayName = "录像器构造校验参数")]
    public void Recorder_Constructor_Validation()
    {
        Assert.Throws<ArgumentNullException>(() => new StreamRecorder(null));
        Assert.Throws<ArgumentException>(() => new StreamRecorder(new StreamRecorderOptions()));
    }

    [Fact(DisplayName = "录像器按时间范围查询回放")]
    public void Recorder_QueryByTimeRange()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nlvideo-rec-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var recorder = new StreamRecorder(new StreamRecorderOptions { Directory = dir });
            recorder.WriteMetadata(64, 48, VideoTypes.H264, 25);
            recorder.Write(MakePacket(0, true));
            recorder.Stop();

            Assert.Single(recorder.GetRecordings(DateTime.UtcNow.AddMinutes(-5)));
            Assert.Empty(recorder.GetRecordings(DateTime.UtcNow.AddMinutes(5)));
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }

    private static VPacket MakePacket(Int64 pts, Boolean key)
    {
        var data = key
            ? new Byte[] { 0, 0, 0, 1, 0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80, 0, 0, 0, 1, 0x68, 0xCE, 0x3C, 0x80, 0, 0, 0, 1, 0x65, 0x88, 0x80 }
            : new Byte[] { 0, 0, 0, 1, 0x41, 0x9A, 0x80 };

        return new VPacket { Data = new ArrayPacket(data), CodecType = VideoTypes.H264, IsKeyFrame = key, PTS = pts };
    }
}

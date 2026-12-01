using NewLife.Data;
using NewLife.Video;
using NewLife.Video.Codecs;
using NewLife.Video.Containers;
using NewLife.Video.FFmpeg;
using NewLife.Video.FMp4;
using NewLife.Video.Mkv;
using Xunit;

namespace XUnitTest.Containers;

public class ProbeAndLegacyTests
{
    [Fact(DisplayName = "MP4 写入 AV1 使用 av01/av1C")]
    public void Mp4_Av1_SampleEntry()
    {
        var path = TestFile.GetTempPath(".mp4");
        try
        {
            using (var w = new Mp4Writer(path))
            {
                w.WriteMetadata(320, 240, VideoTypes.AV1, 25);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(new Byte[] { 0x0A, 0x0B, 0x0C }), CodecType = VideoTypes.AV1, IsKeyFrame = true });
            }

            var bytes = File.ReadAllBytes(path);
            var text = System.Text.Encoding.ASCII.GetString(bytes);
            Assert.Contains("av01", text);
            Assert.Contains("av1C", text);
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "MP4 写入 VP9 使用 vp09/vpcC")]
    public void Mp4_Vp9_SampleEntry()
    {
        var path = TestFile.GetTempPath(".mp4");
        try
        {
            using (var w = new Mp4Writer(path))
            {
                w.WriteMetadata(320, 240, VideoTypes.VP9, 25);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(new Byte[] { 0x01, 0x02, 0x03 }), CodecType = VideoTypes.VP9, IsKeyFrame = true });
            }

            var text = System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(path));
            Assert.Contains("vp09", text);
            Assert.Contains("vpcC", text);
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "MOV/3GP/M4V 使用对应 ftyp 品牌")]
    public void Mp4_Brands_ByExtension()
    {
        Assert.Equal("qt  ", Mp4Writer.GetBrands(".mov").Major);
        Assert.Equal("3gp4", Mp4Writer.GetBrands(".3gp").Major);
        Assert.Equal("3g2a", Mp4Writer.GetBrands(".3g2").Major);
        Assert.Equal("M4V ", Mp4Writer.GetBrands(".m4v").Major);
        Assert.Equal("isom", Mp4Writer.GetBrands(".mp4").Major);
    }

    [Fact(DisplayName = "MOV 写入后含 qt 品牌并可被读取器解析")]
    public void Mp4_Mov_WriterReader()
    {
        var path = TestFile.GetTempPath(".mov");
        try
        {
            using (var w = new Mp4Writer(path))
            {
                w.WriteMetadata(320, 240, VideoTypes.H264, 25);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeKey()), CodecType = VideoTypes.H264, IsKeyFrame = true });
            }

            var text = System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(path));
            Assert.Contains("qt  ", text);

            using var r = new Mp4Reader(path);
            Assert.Equal(VideoTypes.H264, r.VideoCodecType);
            Assert.Equal(320, r.VideoWidth);
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "容器工厂路由 MOV/3GP 与 fMP4 扩展名")]
    public void Factory_RoutesNewExtensions()
    {
        Assert.IsType<Mp4Writer>(VideoContainerFactory.CreateWriter(TestFile.GetTempPath(".mov")));
        Assert.IsType<Mp4Writer>(VideoContainerFactory.CreateWriter(TestFile.GetTempPath(".3gp")));

        var mov = TestFile.GetTempPath(".mov");
        try
        {
            using (var w = new Mp4Writer(mov))
            {
                w.WriteMetadata(320, 240, VideoTypes.H264, 25);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeKey()), CodecType = VideoTypes.H264, IsKeyFrame = true });
            }
            using var r = VideoContainerFactory.CreateReader(mov);
            Assert.IsType<Mp4Reader>(r);
        }
        finally { try { if (File.Exists(mov)) File.Delete(mov); } catch { } }
    }

    [Fact(DisplayName = "MKV 写入 AV1 使用 V_AV1 编码 ID")]
    public void Mkv_Av1_CodecId()
    {
        var path = TestFile.GetTempPath(".mkv");
        try
        {
            using (var w = new MkvWriter(path))
            {
                w.WriteMetadata(320, 240, VideoTypes.AV1, 25);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(new Byte[] { 0x0A, 0x0B, 0x0C }), CodecType = VideoTypes.AV1, IsKeyFrame = true });
            }

            var text = System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(path));
            Assert.Contains("V_AV1", text);
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "长尾容器扩展名识别")]
    public void Converter_CanHandleLegacyExtensions()
    {
        Assert.True(FFmpegContainerConverter.CanHandle("a.wmv"));
        Assert.True(FFmpegContainerConverter.CanHandle("b.MXF"));
        Assert.True(FFmpegContainerConverter.CanHandle(".ogv"));
        Assert.False(FFmpegContainerConverter.CanHandle("c.mp4"));
        Assert.False(FFmpegContainerConverter.CanHandle((String)null));
    }

    [Fact(DisplayName = "长尾容器转码参数包含 H.264 与目标封装")]
    public void Converter_BuildArgs()
    {
        var args = FFmpegContainerConverter.BuildArgs("in.wmv", "out.mp4", new FFmpegCodecOptions { BitRate = 3000 });

        Assert.Contains("-i in.wmv", args);
        Assert.Contains("-c:v libx264", args);
        Assert.Contains("-b:v 3000k", args);
        Assert.Contains("-f mp4", args);
        Assert.Contains("out.mp4", args);
    }

    [Fact(DisplayName = "长尾容器转码缺少输入文件抛异常")]
    public void Converter_MissingInput_Throws()
    {
        Assert.Throws<FileNotFoundException>(() => FFmpegContainerConverter.TranscodeToNative("Z:\\nonexistent.wmv", "out.mp4"));
        Assert.Throws<ArgumentNullException>(() => FFmpegContainerConverter.TranscodeToNative(null, "out.mp4"));
    }

    [Fact(DisplayName = "解析 ffprobe 文本输出得到音视频信息")]
    public void MediaInfo_ParseFFprobeText()
    {
        const String text = """
            format_name=mov,mp4,m4a,3gp,3g2,mj2
            duration=2.500000
            bit_rate=1000000

            [STREAM]
            index=0
            codec_type=video
            codec_name=h264
            codec_long_name=H.264 / AVC
            width=1280
            height=720
            r_frame_rate=25/1
            bit_rate=900000
            [/STREAM]

            [STREAM]
            index=1
            codec_type=audio
            codec_name=aac
            sample_rate=8000
            channels=1
            [/STREAM]
            """;

        var info = MediaInfoProbe.ParseFFprobeText(text, TestFile.GetTempPath(".mp4"));

        Assert.Equal("mov,mp4,m4a,3gp,3g2,mj2", info.Container);
        Assert.Equal(2500, info.Duration);
        Assert.Single(info.VideoStreams);
        Assert.Single(info.AudioStreams);
        Assert.Equal("h264", info.VideoStreams[0].CodecName);
        Assert.Equal(1280, info.VideoStreams[0].Width);
        Assert.Equal(25, info.VideoStreams[0].FrameRate);
        Assert.Equal(8000, info.AudioStreams[0].SampleRate);
    }

    [Fact(DisplayName = "无 ffprobe 时用内置容器解析媒体信息")]
    public void MediaInfo_ProbeByContainer()
    {
        var path = TestFile.GetTempPath(".mp4");
        try
        {
            using (var w = new Mp4Writer(path))
            {
                w.WriteMetadata(320, 240, VideoTypes.H264, 25);
                w.WriteAudioMetadata(8000, 1);
                w.WriteFrame(new VPacket { Data = new ArrayPacket(MakeKey()), CodecType = VideoTypes.H264, IsKeyFrame = true });
                w.WriteAudioFrame(new VPacket { Data = new ArrayPacket(new Byte[16]) });
            }

            var info = MediaInfoProbe.Probe(path, preferFFprobe: false);

            Assert.True(info.HasVideo);
            Assert.True(info.HasAudio);
            Assert.Equal(320, info.VideoStreams[0].Width);
            Assert.Equal(240, info.VideoStreams[0].Height);
            Assert.Equal(8000, info.AudioStreams[0].SampleRate);
            Assert.True(info.Size > 0);
        }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }

    [Fact(DisplayName = "ffprobe 参数使用 -show_entries 语法并处理含空格路径")]
    public void MediaInfo_BuildFFprobeArgs()
    {
        var args = MediaInfoProbe.BuildFFprobeArgs("C:\\media\\a.mp4");

        Assert.Contains("-show_entries format=format_name", args);
        Assert.DoesNotContain("-show_entries:", args);
        Assert.EndsWith("-i C:\\media\\a.mp4", args);

        var withSpace = MediaInfoProbe.BuildFFprobeArgs("C:\\my media\\a.mp4");
        Assert.Contains("-i \"C:\\my media\\a.mp4\"", withSpace);
    }
    [Fact(DisplayName = "媒体信息探测文件不存在抛异常")]
    public void MediaInfo_MissingFile_Throws()
    {
        Assert.Throws<FileNotFoundException>(() => MediaInfoProbe.Probe("Z:\\nonexistent.mp4", preferFFprobe: false));
        Assert.Throws<ArgumentNullException>(() => MediaInfoProbe.Probe(null));
    }

    private static Byte[] MakeKey()
    {
        var list = new List<Byte>();
        foreach (var nal in new[] { new Byte[] { 0x67, 0x42, 0x00, 0x1E, 0xAB, 0x40, 0x80 }, new Byte[] { 0x68, 0xCE, 0x3C, 0x80 }, new Byte[] { 0x65, 0x88, 0x80 } })
        {
            list.AddRange([0, 0, 0, 1]);
            list.AddRange(nal);
        }
        return [.. list];
    }
}

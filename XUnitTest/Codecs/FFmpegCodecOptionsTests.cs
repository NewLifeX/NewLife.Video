using NewLife.Video;
using NewLife.Video.Codecs;
using Xunit;

namespace XUnitTest.Codecs;

public class FFmpegCodecOptionsTests
{
    [Fact(DisplayName = "解码参数包含硬件加速器与设备号")]
    public void BuildDecodeArgs_WithHwAccel_ContainsFlags()
    {
        var options = new FFmpegCodecOptions("h264_cuvid", "d3d11va", 1);

        var args = FFmpegArgsBuilder.BuildDecodeArgs(VideoTypes.H264, options, 1920, 1080);

        Assert.Contains("-hwaccel d3d11va", args);
        Assert.Contains("-hwaccel_device 1", args);
        Assert.Contains("-f h264", args);
        Assert.Contains("-c:v h264_cuvid", args);
        Assert.Contains("-pix_fmt yuv420p", args);
        Assert.Contains("-s 1920x1080", args);
    }

    [Fact(DisplayName = "解码参数默认不包含硬件加速器")]
    public void BuildDecodeArgs_Default_NoHwAccel()
    {
        var args = FFmpegArgsBuilder.BuildDecodeArgs(VideoTypes.H265);

        Assert.DoesNotContain("-hwaccel", args);
        Assert.Contains("-f hevc", args);
        Assert.DoesNotContain("-s ", args);
    }

    [Fact(DisplayName = "解码参数支持 10bit 输出像素格式")]
    public void BuildDecodeArgs_HighBitDepth_OutputPixelFormat()
    {
        var options = new FFmpegCodecOptions { OutputPixelFormat = VideoTypes.YUV420P10LE };

        var args = FFmpegArgsBuilder.BuildDecodeArgs(VideoTypes.H265, options, 3840, 2160);

        Assert.Contains("-pix_fmt yuv420p10le", args);
    }

    [Fact(DisplayName = "编码参数包含编码器、码率与封装格式")]
    public void BuildEncodeArgs_WithEncoder_ContainsFlags()
    {
        var options = new FFmpegCodecOptions { EncoderName = "h264_nvenc", ExtraArgs = "-preset p1 -g 30", BitRate = 4000 };

        var args = FFmpegArgsBuilder.BuildEncodeArgs(VideoTypes.H264, options, 1280, 720);

        Assert.Contains("-c:v h264_nvenc", args);
        Assert.Contains("-preset p1 -g 30", args);
        Assert.Contains("-b:v 4000k", args);
        Assert.Contains("-s 1280x720", args);
        Assert.Contains("-f h264", args);
    }

    [Fact(DisplayName = "通用编解码器按长尾编码推断 FFmpeg 名称")]
    public void GenericCodec_LongTailType_MapsToFFmpegName()
    {
        var codec = new FFmpegGenericCodec(VideoTypes.ProRes);

        Assert.Contains(VideoTypes.ProRes, codec.SupportedTypes);
        Assert.True(codec.IsStateful);
        Assert.Contains("ProRes", codec.Name);
    }

    [Fact(DisplayName = "通用编解码器解码空数据返回空数组")]
    public void GenericCodec_DecodeEmpty_ReturnsEmpty()
    {
        var codec = new FFmpegGenericCodec(VideoTypes.MPEG2, "mpeg2video");

        Assert.Empty(codec.Decode(null));
        Assert.Empty(codec.Decode(new VPacket()));
    }

    [Fact(DisplayName = "通用编解码器编码空帧抛异常")]
    public void GenericCodec_EncodeEmpty_Throws()
    {
        var codec = new FFmpegGenericCodec(VideoTypes.MPEG4, "mpeg4", 64, 48);

        Assert.Throws<ArgumentNullException>(() => codec.Encode(null));
        Assert.Throws<ArgumentNullException>(() => codec.Encode([]));
    }

    [Fact(DisplayName = "通用编解码器编码尺寸不一致抛异常")]
    public void GenericCodec_EncodeMismatchedSize_Throws()
    {
        var codec = new FFmpegGenericCodec(VideoTypes.H263, "h263", 64, 48);
        var a = VideoFrame.Create(64, 48, VideoTypes.YUV420P);
        var b = VideoFrame.Create(32, 24, VideoTypes.YUV420P);

        Assert.Throws<NotSupportedException>(() => codec.Encode([a, b]));
    }

    [Fact(DisplayName = "通用编解码器编码尺寸与实例不一致抛异常")]
    public void GenericCodec_EncodeWrongInstanceSize_Throws()
    {
        var codec = new FFmpegGenericCodec(VideoTypes.H263, "h263", 64, 48);
        var frame = VideoFrame.Create(128, 96, VideoTypes.YUV420P);

        Assert.Throws<NotSupportedException>(() => codec.Encode([frame]));
    }

    [Fact(DisplayName = "编解码工厂已注册长尾编码类型")]
    public void Factory_RegistersLongTailTypes()
    {
        var factory = new VideoCodecFactory();

        Assert.True(factory.Registry.IsSupported(VideoTypes.MPEG2));
        Assert.True(factory.Registry.IsSupported(VideoTypes.ProRes));
        Assert.True(factory.Registry.IsSupported(VideoTypes.VVC));
        Assert.True(factory.Registry.IsSupported(VideoTypes.Custom) == false);
    }

    [Fact(DisplayName = "解码器透传选项对象")]
    public void Decoders_ExposeOptions()
    {
        var options = new FFmpegCodecOptions("hevc_qsv", "qsv", 0);

        var h264 = new FFmpegH264Decoder(width: 640, height: 480, options: options);
        var h265 = new FFmpegH265Decoder(width: 1280, height: 720, options: options);
        var vp8 = new FFmpegVP8Decoder(320, 240, options);
        var vp9 = new FFmpegVP9Decoder(320, 240, options);
        var av1 = new FFmpegAV1Decoder(width: 640, height: 360, options: options);

        Assert.Equal("hevc_qsv", h264.Options.DecoderName);
        Assert.Equal("hevc_qsv", h265.Options.DecoderName);
        Assert.Equal("hevc_qsv", vp8.Options.DecoderName);
        Assert.Equal("hevc_qsv", vp9.Options.DecoderName);
        Assert.Equal("hevc_qsv", av1.Options.DecoderName);
        Assert.Equal(640, h264.Width);
        Assert.Equal(360, av1.Height);
    }
}

public class Codec16ParamPassthroughTests
{
    [Fact(DisplayName = "H.264/H.265 编码器透传编码器名称与额外参数")]
    public void Encoders_ExposePassthroughOptions()
    {
        var h264 = new FFmpegH264Encoder(640, 480, encoderName: "h264_nvenc", extraArgs: "-preset p1 -g 30");
        var h265 = new FFmpegH265Encoder(1280, 720, encoderName: "hevc_qsv", extraArgs: "-preset fast");

        Assert.Equal("h264_nvenc", h264.EncoderName);
        Assert.Equal("-preset p1 -g 30", h264.ExtraArgs);
        Assert.Equal("hevc_qsv", h265.EncoderName);
        Assert.Equal("-preset fast", h265.ExtraArgs);
    }

    [Fact(DisplayName = "编码器默认使用软件编码器")]
    public void Encoders_DefaultSoftware()
    {
        Assert.Equal("libx264", new FFmpegH264Encoder(320, 240).EncoderName);
        Assert.Equal("libx265", new FFmpegH265Encoder(320, 240).EncoderName);
        Assert.Equal("-preset ultrafast", new FFmpegH264Encoder(320, 240).ExtraArgs);
    }

    [Fact(DisplayName = "编码器参数与 FFmpeg 参数构建器一致")]
    public void EncoderOptions_MatchArgsBuilder()
    {
        var encoder = new FFmpegH264Encoder(640, 360, bitrate: 3000, frameRate: 30, encoderName: "h264_amf", extraArgs: "-quality balanced");
        var options = new FFmpegCodecOptions
        {
            EncoderName = encoder.EncoderName,
            ExtraArgs = encoder.ExtraArgs,
            BitRate = 3000,
            FrameRate = 30,
        };

        var args = FFmpegArgsBuilder.BuildEncodeArgs(VideoTypes.H264, options, 640, 360);

        Assert.Contains("-c:v h264_amf", args);
        Assert.Contains("-quality balanced", args);
        Assert.Contains("-b:v 3000k", args);
        Assert.Contains("-r 30", args);
    }
}

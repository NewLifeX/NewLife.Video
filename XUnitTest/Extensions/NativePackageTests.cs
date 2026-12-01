using NewLife.Video;
using NewLife.Video.Codec.AVS;
using NewLife.Video.Codec.VVC;
using NewLife.Video.Codec.X265;
using NewLife.Video.Codecs;
using NewLife.Video.Native;
using Xunit;

namespace XUnitTest.Extensions;

public class SystemBackendTests
{
    [Fact(DisplayName = "系统后端注册表包含三平台后端")]
    public void Backends_Registered()
    {
        var names = SystemCodecBackends.Backends.Select(e => e.Name).ToList();

        Assert.Contains("Windows Media Foundation", names);
        Assert.Contains("Apple VideoToolbox", names);
        Assert.Contains("Linux VAAPI", names);
    }

    [Fact(DisplayName = "非目标平台后端不可用且给出原因")]
    public void Backends_PlatformProbe()
    {
        var status = SystemCodecBackends.GetStatus();
        Assert.Equal(3, status.Count);

        // 在 Windows 上 MF 可用，VAAPI/VideoToolbox 不可用并给出原因
        if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows))
        {
            var mf = status.First(e => e.Name == "Windows Media Foundation");
            Assert.True(mf.Available);
            Assert.Null(mf.Reason);

            var vaapi = status.First(e => e.Name == "Linux VAAPI");
            Assert.False(vaapi.Available);
            Assert.False(String.IsNullOrEmpty(vaapi.Reason));
        }
    }

    [Fact(DisplayName = "系统后端创建解码器，不可用时回退 FFmpeg")]
    public void CreateDecoder_Fallback()
    {
        var decoder = SystemCodecBackends.CreateDecoder(VideoTypes.H264, 320, 240);

        Assert.NotNull(decoder);
        Assert.Contains(VideoTypes.H264, ((ICodecInfo)decoder).SupportedTypes);
    }

    [Fact(DisplayName = "后端按编码类型创建解码器")]
    public void Backend_CreateDecoderByType()
    {
        var mf = new MediaFoundationBackend();
        if (mf.IsAvailable)
        {
            Assert.Null(mf.CreateDecoder(VideoTypes.VP9, 320, 240));
            var h265 = mf.CreateDecoder(VideoTypes.H265, 320, 240);
            Assert.IsType<FFmpegH265Decoder>(h265);
        }

        // 非目标平台后端不可用，任何类型都返回 null
        Assert.Null(new VaapiBackend().CreateDecoder(VideoTypes.H264, 320, 240));
        Assert.Null(new VideoToolboxBackend().CreateDecoder(VideoTypes.H264, 320, 240));
    }
    [Fact(DisplayName = "后端支持类型集合正确")]
    public void Backend_SupportedTypes()
    {
        Assert.Contains(VideoTypes.H264, new MediaFoundationBackend().SupportedTypes);
        Assert.Contains(VideoTypes.ProRes, new VideoToolboxBackend().SupportedTypes);
        Assert.Contains(VideoTypes.AV1, new VaapiBackend().SupportedTypes);
    }
}

public class NativePackageTests
{
    [Fact(DisplayName = "原生库注册表返回可用性与原因")]
    public void Registry_Status()
    {
        var status = NativeLibraryRegistry.GetStatus();

        Assert.NotEmpty(status);
        Assert.Contains(status, e => e.Name == "libyuv");
        Assert.Contains(status, e => e.Name == "dav1d");
        Assert.All(status, e =>
        {
            if (!e.Available) Assert.False(String.IsNullOrEmpty(e.Reason));
        });
    }

    [Fact(DisplayName = "未注册库判定为不可用")]
    public void Registry_UnknownLibrary()
    {
        Assert.False(NativeLibraryRegistry.IsAvailable("no-such-native-lib"));
        Assert.False(NativeLibraryRegistry.IsAvailable(null));
        Assert.Null(NativeLibraryRegistry.GetVersion("no-such-native-lib"));
        Assert.Null(NativeLibraryRegistry.GetUnavailableReason(null));
    }

    [Fact(DisplayName = "缺库回退校验通过")]
    public void Conformance_Fallback()
    {
        Assert.True(NativeCodecConformance.VerifyFallback("no-such-native-lib"));
    }

    [Fact(DisplayName = "原生注册按可用性注册工厂并返回库名")]
    public void Registration_RegistersAvailable()
    {
        var factory = new VideoCodecFactory();
        var registered = NativeCodecRegistration.Register(factory);

        // 注册结果与实际可用性一致
        Assert.All(registered, name => Assert.True(NativeLibraryRegistry.IsAvailable(name)));
    }

    [Fact(DisplayName = "一致性对拍对不支持类型返回跳过")]
    public void Conformance_UnsupportedType_Skipped()
    {
        var codec = new FFmpegH264Decoder();
        var result = NativeCodecConformance.Verify(codec, VideoTypes.H265, 32, 32);

        Assert.True(result.Skipped);
        Assert.False(result.Passed);
        Assert.Contains("H265", result.Message);
    }

    [Fact(DisplayName = "一致性对拍对空编码器返回未通过")]
    public void Conformance_EmptyEncoder_Fails()
    {
        var codec = new EmptyCodec();
        var result = NativeCodecConformance.Verify(codec, VideoTypes.H264, 16, 16);

        Assert.False(result.Passed);
        Assert.Contains("no data", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class EmptyCodec : IVideoCodec, ICodecInfo
    {
        public String Name => "Empty";
        public String Version => "1.0";
        public IReadOnlyCollection<VideoTypes> SupportedTypes => [VideoTypes.H264];
        public Boolean IsStateful => true;
        public VideoFrame[] Decode(VPacket packet) => [];
        public VPacket Encode(VideoFrame[] frames) => new();
    }
}

public class X265PackageTests
{
    [Fact(DisplayName = "x265 注册入口在缺失库时返回 false 并给出原因")]
    public void Register_MissingLibrary_ReturnsFalse()
    {
        var factory = new VideoCodecFactory();
        var ok = X265Codec.Register(factory);

        if (!X265Codec.IsAvailable)
        {
            Assert.False(ok);
            Assert.False(String.IsNullOrEmpty(X265Codec.UnavailableReason));
        }
    }

    [Fact(DisplayName = "x265 创建编码器在缺失库时抛异常")]
    public void CreateEncoder_MissingLibrary_Throws()
    {
        if (X265Codec.IsAvailable) return;

        var ex = Assert.Throws<InvalidOperationException>(() => X265Codec.CreateEncoder(320, 240));
        Assert.False(String.IsNullOrEmpty(ex.Message));
    }

    [Fact(DisplayName = "x265 注册空工厂抛异常")]
    public void Register_NullFactory_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => X265Codec.Register(null));
    }
}

public class VvcPackageTests
{
    [Fact(DisplayName = "VVC 注册空工厂抛异常")]
    public void Register_NullFactory_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => VvcCodec.Register(null));
    }

    [Fact(DisplayName = "VVC 注册结果与编解码能力一致")]
    public void Register_MatchesCapabilities()
    {
        var factory = new VideoCodecFactory();
        var ok = VvcCodec.Register(factory);

        if (ok)
        {
            Assert.True(factory.Registry.IsSupported(VideoTypes.VVC));
        }
        else
        {
            Assert.False(String.IsNullOrEmpty(VvcCodec.UnavailableReason));
        }
    }

    [Fact(DisplayName = "VVC 缺少libvvenc时创建编码器抛异常")]
    public void CreateEncoder_MissingEncoder_Throws()
    {
        if (VvcCodec.CanEncode()) return;

        var ex = Assert.Throws<InvalidOperationException>(() => VvcCodec.CreateEncoder(320, 240));
        Assert.False(String.IsNullOrEmpty(ex.Message));
    }

    [Fact(DisplayName = "VVC 缺少解码器时创建解码器抛异常")]
    public void CreateDecoder_MissingDecoder_Throws()
    {
        if (VvcCodec.CanDecode()) return;

        var ex = Assert.Throws<InvalidOperationException>(() => VvcCodec.CreateDecoder());
        Assert.False(String.IsNullOrEmpty(ex.Message));
    }

    [Fact(DisplayName = "VVC 能力探测不抛异常")]
    public void Capabilities_DoNotThrow()
    {
        _ = VvcCodec.CanEncode();
        _ = VvcCodec.CanDecode();
        _ = VvcCodec.IsAvailable;
    }
}

public class AvsPackageTests
{
    [Fact(DisplayName = "AVS 注册空工厂抛异常")]
    public void Register_NullFactory_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => AvsCodec.Register(null));
    }

    [Fact(DisplayName = "AVS 注册结果与编解码能力一致")]
    public void Register_MatchesCapabilities()
    {
        var factory = new VideoCodecFactory();
        var ok = AvsCodec.Register(factory);

        if (ok)
        {
            var supported = factory.Registry.IsSupported(VideoTypes.AVS2) || factory.Registry.IsSupported(VideoTypes.AVS3);
            Assert.True(supported);
        }
        else
        {
            Assert.False(String.IsNullOrEmpty(AvsCodec.UnavailableReason));
        }
    }

    [Fact(DisplayName = "AVS 非AVS编码类型不具备能力")]
    public void Capabilities_NonAvsType_False()
    {
        Assert.False(AvsCodec.CanEncode(VideoTypes.H264));
        Assert.False(AvsCodec.CanDecode(VideoTypes.H264));
    }

    [Fact(DisplayName = "AVS 创建编码器在缺能力时抛异常")]
    public void CreateEncoder_MissingEncoder_Throws()
    {
        if (AvsCodec.CanEncode(VideoTypes.AVS2)) return;

        var ex = Assert.Throws<InvalidOperationException>(() => AvsCodec.CreateEncoder(VideoTypes.AVS2, 320, 240));
        Assert.False(String.IsNullOrEmpty(ex.Message));
    }

    [Fact(DisplayName = "AVS 创建不支持类型的编码器抛异常")]
    public void CreateEncoder_UnsupportedType_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => AvsCodec.CreateEncoder(VideoTypes.H264, 320, 240));
        Assert.False(String.IsNullOrEmpty(ex.Message));
    }
}

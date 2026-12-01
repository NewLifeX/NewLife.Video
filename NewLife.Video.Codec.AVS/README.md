# NewLife.Video.Codec.AVS

NewLife.Video 的 AVS2/AVS3（国标）可选编解码包。

- AVS2：编码 `libxavs2`，解码 `libdavs2`；AVS3：编码 `libxavs3`，解码 `libuavs3d`/`libdavs3`（取决于 FFmpeg 构建）。
- 同时探测系统原生库并给出 `IsAvailable`/`UnavailableReason`；缺失时**明确报错**，不静默降级。
- 反向依赖主包 `NewLife.Video` 与 `NewLife.Video.Native`。

```csharp
using NewLife.Video;
using NewLife.Video.Codecs;
using NewLife.Video.Codec.AVS;

var factory = new VideoCodecFactory();
if (!AvsCodec.Register(factory))
    Console.WriteLine(AvsCodec.UnavailableReason);

if (AvsCodec.CanEncode(VideoTypes.AVS2))
{
    using var encoder = AvsCodec.CreateEncoder(VideoTypes.AVS2, 1920, 1080, 4000, 25);
}
```

> 需要 FFmpeg 构建包含 `--enable-libxavs2 --enable-libdavs2 --enable-libxavs3 --enable-libuavs3d`。
> 原始 AVS 输出还需要对应封装器，缺失时请通过 `FFmpegCodecOptions.OutputFormat` 指定容器。
> xavs2/davs2 来自北京大学 AVS 参考实现，按其开源许可使用，见 `THIRD-PARTY-NOTICES.md`。

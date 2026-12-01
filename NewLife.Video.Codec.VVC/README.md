# NewLife.Video.Codec.VVC

NewLife.Video 的 VVC（H.266）可选编解码包。

- 编码走 FFmpeg 的 `libvvenc`，解码走 `libvvdec` 或 FFmpeg 原生 `vvc` 解码器。
- 同时探测系统 `vvenc`/`vvdec` 原生库并给出 `IsAvailable`/`UnavailableReason`；缺失时**明确报错**，不静默降级到其它编码格式。
- 反向依赖主包 `NewLife.Video` 与 `NewLife.Video.Native`。

```csharp
using NewLife.Video.Codecs;
using NewLife.Video.Codec.VVC;

var factory = new VideoCodecFactory();
if (!VvcCodec.Register(factory))
    Console.WriteLine(VvcCodec.UnavailableReason);

// 或直接创建编解码器
if (VvcCodec.CanEncode())
{
    using var encoder = VvcCodec.CreateEncoder(1920, 1080, 4000, 25);
}
```

> VVC 编码需要 FFmpeg 构建包含 `--enable-libvvenc`；原始 VVC 输出还需要 `vvc` 封装器。缺失时请通过 `FFmpegCodecOptions.OutputFormat` 指定容器，或改用 MP4/TS 转封装。
>
> vvenc/vvdec 采用 BSD-3-Clause 许可；VVC 专利授权需使用方自行评估，见 `THIRD-PARTY-NOTICES.md`。

# NewLife.Video.Codec.X265

NewLife.Video 的 x265（H.265/HEVC）可选编解码包。

- 检测系统 `libx265` 是否可用；可用时注册 H.265 编码器（`libx265` / `hevc_nvenc` 回退）/解码器。
- 缺失时**明确报错**并给出 `UnavailableReason`，绝不静默降级到错误编码格式。
- 反向依赖主包 `NewLife.Video` 与 `NewLife.Video.Native`。

```csharp
using NewLife.Video.Codecs;
using NewLife.Video.Codec.X265;

var factory = new VideoCodecFactory();
if (!X265Codec.Register(factory))
    Console.WriteLine(X265Codec.UnavailableReason);
```

> x265 采用 GPL-2.0 或商业许可，分发前请自行评估许可义务，见 `THIRD-PARTY-NOTICES.md`。

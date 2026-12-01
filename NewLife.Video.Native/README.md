# NewLife.Video.Native

NewLife.Video 的可选原生编解码包。主包 `NewLife.Video` 保持零第三方原生二进制；本包负责：

- **系统库探测**：运行时查找 `libyuv`、`dav1d`、`libde265`、`libvpx`、`openh264` 等系统库，给出可用性与版本。
- **统一注册**：把原生编解码后端按优先级注册到 `VideoCodecFactory`，缺失时回退主包 FFmpeg/纯托管路径。
- **一致性对拍**：`NativeCodecConformance` 提供往返（编码→解码）与缺库回退校验。

## 用法

```csharp
using NewLife.Video.Codecs;
using NewLife.Video.Native;

// 1. 探测系统原生库
foreach (var item in NativeLibraryRegistry.GetStatus())
    Console.WriteLine($"{item.Name}: {item.Available} {item.Version}");

// 2. 注册到编解码工厂（按需，缺失自动跳过）
var factory = new VideoCodecFactory();
NativeCodecRegistration.Register(factory);

// 3. 对拍验证
var result = NativeCodecConformance.Verify(codec, VideoTypes.H264, 64, 48);
```

## 依赖边界

- 反向依赖主包 `NewLife.Video`，主包不引用本包。
- 默认**不随包携带原生二进制**，只探测系统库；确有离线部署需求时再评估 RID 资产与许可。
- 第三方库许可见 `THIRD-PARTY-NOTICES.md`。

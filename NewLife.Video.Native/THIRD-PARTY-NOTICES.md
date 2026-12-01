# THIRD-PARTY-NOTICES — NewLife.Video.Native

本包**不内置**第三方原生二进制，仅在运行时探测并加载系统已安装的库。若在部署环境中随应用分发下列库，请遵守各自许可：

| 库 | 用途 | 常见许可 |
|---|---|---|
| libyuv | YUV 像素格式转换与缩放 | BSD-3-Clause（Google） |
| dav1d | AV1 解码 | BSD-2-Clause（VideoLAN） |
| libde265 | H.265 解码 | LGPL-3.0 |
| libvpx | VP8/VP9 编解码 | BSD-3-Clause（Google） |
| openh264 | H.264 编解码 | BSD-2-Clause（Cisco，含专利授权条款） |

> LGPL 组件以动态链接方式使用；如需静态链接或修改源码，请自行评估开源义务。
> 编码器专利许可由使用方评估，本包不提供任何专利授权。

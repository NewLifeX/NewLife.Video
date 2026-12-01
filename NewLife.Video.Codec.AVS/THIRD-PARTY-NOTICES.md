# THIRD-PARTY-NOTICES — NewLife.Video.Codec.AVS

| 组件 | 用途 | 许可 |
|---|---|---|
| xavs2 | AVS2 编码（libxavs2） | GPL-2.0（北京大学 AVS2 参考实现） |
| davs2 | AVS2 解码（libdavs2） | GPL-2.0（北京大学 AVS2 参考实现） |
| xavs3 | AVS3 编码（libxavs3） | 见上游项目许可 |
| uavs3d | AVS3 解码（libuavs3d） | 见上游项目许可 |
| AVS 专利池 | AVS2/AVS3 专利 | 需使用方自行评估 |

本包不内置任何 AVS 二进制，仅在运行时使用系统/应用已部署的原生库或 FFmpeg 构建中的对应编解码器。
以 GPL-2.0 方式分发 xavs2/davs2 时，整条链接链需满足 GPL 义务。

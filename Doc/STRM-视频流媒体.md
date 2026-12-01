# STRM-视频流媒体

> 版本：v1.1 | 日期：2026-11-28
> 需求对应：[需求文档](需求文档.md) 第 7 章 | 功能清单：[功能模块清单](模块清单.md)

---

## 1. 模块职责

| 职责 | 说明 |
|---|---|
| RTSP 拉流 | 通过 RTSP 协议从摄像头/服务器拉取视频流，支持 SDP、Basic/Digest、UDP/TCP interleaved |
| RTP 封包解包 | H.264/H.265 的 RTP 载荷封装与解析 |
| RTP 完整帧重组 | 解析 RTP 头，重组单 NAL/FU-A/STAP-A/FU/AP，处理丢包/乱序/时间戳 |
| MPEG-PS | PS 解封装/封装，服务 GB/T 28181、JT/T 1078 |
| RTMP 推流 | 将视频流推送到 RTMP 服务器 |
| HLS 输出 | 生成 m3u8 播放列表和 TS 分段 |
| 轻量分发 | 多订阅、有界队列、关键帧恢复、HTTP-FLV/WebSocket-FLV 输出 |
| WebSocket 传输 | 基于 WebSocket 的双向视频帧传输 |
| 抖动缓冲 | 平滑网络抖动，保证播放流畅 |

---

## 2. 核心组件

| 组件 | 说明 |
|---|---|
| `RtspClient` | RTSP 客户端：信令、SDP、鉴权、UDP/TCP 接收、完整帧输出 |
| `RtspSdp` / `RtspAuth` | SDP 解析与 Basic/Digest 鉴权 |
| `RtpPacket` / `RtpHeader` | RTP 数据包结构与固定头解析 |
| `RtpFrameAssembler` | RTP 完整帧重组：单 NAL/FU-A/STAP-A/H.265 FU/AP |
| `RtpH264Packetizer` | H.264 RTP 封包/解包（RFC 6184，单NAL/FU-A/STAP-A） |
| `RtpH265Packetizer` | H.265 RTP 封包/解包（RFC 7798） |
| `PsDemuxer` / `PsMuxer` | MPEG-PS 解封装/封装：Pack/System/PSM/PES/PTS |
| `RtmpClient` | RTMP 推流客户端：握手 + 信令 + FLV 流推送 |
| `HlsSegmenter` | HLS 分段器：TS 分段生成 + m3u8 播放列表 |
| `WebSocketVideoPipe` | WebSocket 视频帧双向通道 |
| `JitterBuffer` | 抖动缓冲：可配置延迟，重排序，丢包补偿 |
| `StreamHub` / `StreamSubscription` | 多订阅分发、有界队列、关键帧恢复、参数集缓存 |
| `FlvMuxer` | Annex B→AVCC、FLV 头/元数据/序列头/Tag |
| `HttpFlvServer` / `WebSocketFlvServer` | HTTP-FLV / WebSocket-FLV 轻量服务端 |

---

## 3. 关键流程

### 3.1 RTSP 拉流

```mermaid
sequenceDiagram
    participant App as 调用方
    participant Rtsp as RtspClient
    participant Camera as 摄像头

    App->>Rtsp: ConnectAsync("rtsp://192.168.1.64/stream")
    Rtsp->>Camera: OPTIONS
    Camera-->>Rtsp: 200 OK (支持的方法)
    Rtsp->>Camera: DESCRIBE
    Camera-->>Rtsp: 200 OK (SDP：视频轨+音频轨信息)
    Rtsp->>Camera: SETUP (视频轨)
    Camera-->>Rtsp: 200 OK (传输参数+端口)
    Rtsp->>Camera: SETUP (音频轨，如有)
    Camera-->>Rtsp: 200 OK
    Rtsp->>Camera: PLAY
    Camera-->>Rtsp: 200 OK
    loop RTP 流
        Camera-->>Rtsp: RTP 包 (UDP/TCP)
        Rtsp->>Rtsp: RTP 解包 → VPacket
        App->>Rtsp: ReadFrame()
        Rtsp-->>App: VPacket
    end
```

### 3.2 RTP H.264 封包/解包 (RFC 6184)

```mermaid
flowchart TD
    subgraph 解包
        A[RTP 包] --> B{判断 NAL 类型}
        B -->|单 NAL 单元| C[直接提取 NAL]
        B -->|FU-A 起始| D[缓存 FU 片段]
        B -->|FU-A 中间| D
        B -->|FU-A 结束| E[拼接 FU 片段→完整 NAL]
        B -->|STAP-A| F[拆解聚合包→多个 NAL]
    end
    subgraph 封包
        G[NAL 单元] --> H{NAL 长度 > MTU?}
        H -->|否| I[单 NAL 单元模式]
        H -->|是| J[FU-A 分片模式: 拆为多个 RTP 包]
    end
```

### 3.3 MPEG-PS 解封装

```mermaid
flowchart TD
    A[RTP 包] --> B[去 RTP 头]
    B --> C[PsDemuxer 增量缓冲]
    C --> D{Pack/System/PSM/PES}
    D -->|PSM| E[记录 stream_type]
    D -->|视频 PES 带 PTS| F[输出上一帧, 缓存当前帧]
    D -->|视频 PES 无 PTS| G[合并到当前帧]
    D -->|音频 PES| H[输出音频帧]
    F --> I[完整 Annex B 视频帧]
    G --> I
```

### 3.4 多订阅分发

```mermaid
flowchart LR
    A[RTSP/GB28181 接入] --> B[StreamHub.Publish]
    B --> C[StreamInfo 缓存参数集]
    B --> D[OwnerPacket.Slice]
    D --> E1[订阅1 有界队列]
    D --> E2[订阅2 有界队列]
    E1 --> F1[HTTP-FLV]
    E2 --> F2[WebSocket-FLV]
    F1 --> G1[FlvMuxer → chunked]
    F2 --> G2[FlvMuxer → WS 二进制帧]
```

- 队列溢出：清空积压，进入等关键帧状态；下一个关键帧到达后恢复。
- 迟到订阅：先从 `StreamInfo` 取 SPS/PPS/VPS 写序列头，再从下一个关键帧开始发送。

### 3.5 FLV 输出

```mermaid
flowchart TD
    A[VPacket Annex B] --> B{有起始码?}
    B -->|是| C[SplitNalUnits]
    C --> D[每个 NAL 写 4 字节长度 + NAL]
    B -->|否| E[视为 AVCC 原样使用]
    D --> F[AVCPacketType=1 + CompositionTime(3) + Payload]
    E --> F
    F --> G[FLV VideoTag + PreviousTagSize]
```

---

## 4. 设计决策

| 决策 | 理由 |
|---|---|
| RTSP 基于 BCL Socket | 直接使用 TcpClient/UdpClient，避免额外依赖；与纯托管策略一致 |
| RTP 独立于传输层 | RTP 可在 UDP/TCP/HTTP 隧道上传输，独立设计复用性高 |
| RTMP 仅实现推流客户端 | IoT 场景以推送视频到服务器为主 |
| JitterBuffer 可配置 | 不同场景对延迟/流畅的平衡不同（监控 200ms vs 直播 2s） |
| 实施优先级：RTP > RTSP > RTMP > HLS > WebSocket | 按 IoT 场景需求优先级排序 |
| 不自建 RTSP 服务端 | 服务端属于媒体服务器职责；当前需求以拉流与浏览器预览为主，继续暂缓 |
| 分发层采用有界队列 + 关键帧恢复 | 慢订阅者不阻塞发布者；溢出后清空等关键帧，避免花屏 |
| 帧所有权用 OwnerPacket 引用计数切片 | 多订阅零拷贝；每个订阅者独立释放，避免复制编码帧 |
| FLV 载荷转 AVCC | 符合 FLV/AVC 规范，播放器兼容；修正原实现直接写 Annex B 的问题 |
| PS 使用“带 PTS 的新 PES”作为视频帧边界 | GB28181/JT1078 常见每帧一个 PES；无 PTS 的后续 PES 合并，兼容分片 |
| 音频首期不进入 Hub | 控制 A/V 同步复杂度；PS 音频帧可输出，FLV 提供音频写入 API |

---

（完）

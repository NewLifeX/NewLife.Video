# CONT-视频容器格式

> 版本：v1.1 | 日期：2026-12-01
> 需求对应：[需求文档](需求文档.md) 第 3 章 | 功能清单：[功能模块清单](模块清单.md) | 格式覆盖：[格式支持矩阵](格式支持矩阵.md)

---

## 1. 模块职责

| 职责 | 说明 |
|---|---|
| 视频文件读取 | 解析容器结构，提取编码数据流（VPacket 序列）和元数据 |
| 视频文件写入 | 将编码数据流封装为容器格式文件 |
| 格式自动识别 | 根据文件扩展名和魔术字节自动选择读取器/写入器 |
| 元数据管理 | 读取/写入视频宽度、高度、帧率、编码类型、时长等信息 |
| 原始帧读写 | 无容器格式的原始 YUV/RGB 像素数据逐帧读写 |
| MP4 变体兼容 | MOV/3GP/3G2/M4V 复用 ISO BMFF Box 模型，补 ftyp 品牌与扩展名路由 |
| 长尾容器回退 | WMV/ASF、MPEG-1/2 PS、Ogg、MXF 经 FFmpeg 转码到常用容器，不做原生解析 |

---

## 2. 核心组件

| 组件 | 说明 | 目录 |
|---|---|---|
| `IVideoContainerReader` | 容器读取器接口：`ReadFrame()` / `SeekFrame()` | `Containers/` |
| `IVideoContainerWriter` | 容器写入器接口：`WriteMetadata()` / `WriteFrame()` / `Flush()` | `Containers/` |
| `VideoContainerFactory` | 容器工厂：`CreateReader(filePath)` / `CreateWriter(filePath)`，按扩展名+魔术字节路由 | 项目根目录 |
| `Mp4Reader` / `Mp4Writer` | 纯托管 MP4 读写器，解析 ISO BMFF 盒结构 | `FMp4/` |
| `FlvReader` / `FlvWriter` | 纯托管 FLV 读写器，解析 FLV Header + Tag | `Flv/` |
| `AviReader` / `AviWriter` | 纯托管 AVI 读写器，RIFF 容器扩展 | `Avi/` |
| `MkvReader` / `MkvWriter` | 纯托管 MKV/WebM 读写器，EBML 基础解析 | `Mkv/` |
| `TsReader` / `TsWriter` | 纯托管 MPEG-2 TS 读写器，PAT/PMT/PES 解析 | `Ts/` |
| `RawVideoReader` / `RawVideoWriter` | 原始视频帧读写器 | `Raw/` |

> 每种容器格式自包含于独立的顶级目录（`Flv/`/`FMp4/`/`Avi/`/`Mkv/`/`Ts/`/`Raw/`），Reader/Writer 与基础设施代码同目录，未来可独立演进。

**扩展组件（已实现）**：

| 组件 | 说明 | 对应 |
|---|---|---|
| MOV/3GP/M4V 品牌兼容 | `Mp4Writer.GetBrands` 按扩展名生成 ftyp 品牌，工厂路由复用 MP4 读写器 | CONT-23 |
| `FFmpegContainerConverter` | WMV/ASF、MPEG-1/2 PS、Ogg、MXF 转码到 MP4/FLV/TS/MKV | CONT-24 |
| `Fmp4SegmentReader` | 解析 moov + moof/traf/trun/tfdt，输出 Annex-B 样本 | CONT-20 |
| MP4/TS 音频轨 | `Mp4Writer.WriteAudioMetadata/WriteAudioFrame`、`Mp4AudioReader`、`TsAudioReader` | CONT-18/19 |
| MP4 流式写入 | `Mp4Writer(path, true)` 增量写 mdat，尾部补 moov | CONT-21 |

---

## 3. 关键流程

### 3.1 文件读取流程

```mermaid
sequenceDiagram
    participant App as 调用方
    participant Fac as VideoContainerFactory
    participant Reader as IVideoContainerReader
    participant CodecFac as VideoCodecFactory

    App->>Fac: CreateReader("video.mp4")
    Fac->>Fac: 扩展名 .mp4 → Mp4Reader
    Fac->>Fac: 读取魔术字节验证
    Fac-->>App: Mp4Reader
    loop 逐帧读取
        App->>Reader: ReadFrame()
        Reader-->>App: VPacket
        opt 需要解码
            App->>CodecFac: Decode(vPacket)
            CodecFac-->>App: VideoFrame[]
        end
    end
```

### 3.2 格式自动识别

```mermaid
flowchart TD
    A[CreateReader filePath] --> B{扩展名?}
    B -->|.mp4| C[尝试 Mp4Reader]
    B -->|.flv| D[尝试 FlvReader]
    B -->|.avi| E[尝试 AviReader]
    B -->|.ts/.mts| F[尝试 TsReader]
    B -->|.mkv/.webm| G[尝试 MkvReader]
    B -->|其他| H[按魔术字节检测]
    C --> I{验证魔术字节}
    D --> I
    E --> I
    F --> I
    G --> I
    H --> I
    I -->|匹配| J[返回对应 Reader]
    I -->|不匹配| K[回退 RawVideoReader 或抛异常]
```

---

## 4. 接口 / 数据结构

### 4.1 IVideoContainerReader

```csharp
/// <summary>视频容器读取器接口</summary>
public interface IVideoContainerReader : IDisposable
{
    /// <summary>视频编码类型</summary>
    VideoTypes VideoCodecType { get; }

    /// <summary>视频宽度</summary>
    Int32 VideoWidth { get; }

    /// <summary>视频高度</summary>
    Int32 VideoHeight { get; }

    /// <summary>帧率</summary>
    Double FrameRate { get; }

    /// <summary>总帧数（-1 表示未知）</summary>
    Int64 TotalFrames { get; }

    /// <summary>时长（毫秒，-1 表示未知）</summary>
    Int64 Duration { get; }

    /// <summary>读取下一帧编码数据</summary>
    /// <returns>编码数据包，流末尾返回 null</returns>
    VPacket ReadFrame();

    /// <summary>跳转到指定帧</summary>
    /// <param name="frameIndex">帧索引</param>
    /// <returns>是否成功</returns>
    Boolean SeekFrame(Int64 frameIndex);
}
```

### 4.2 IVideoContainerWriter

```csharp
/// <summary>视频容器写入器接口</summary>
public interface IVideoContainerWriter : IDisposable
{
    /// <summary>写入元数据头</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <param name="codecType">编码类型</param>
    /// <param name="frameRate">帧率</param>
    void WriteMetadata(Int32 width, Int32 height, VideoTypes codecType, Double frameRate);

    /// <summary>写入一帧编码数据</summary>
    /// <param name="packet">编码数据包</param>
    void WriteFrame(VPacket packet);

    /// <summary>刷新缓冲区并完成文件写入</summary>
    void Flush();
}
```

---

## 5. 设计决策

| 决策 | 理由 |
|---|---|
| 容器与编解码分离 | 读取器不自动解码，让调用方决定何时解码；与 NewLife.Audio 的容器设计一致 |
| 纯托管骨架 + FFmpeg 回退 | 常见容器格式（MP4/FLV）的解析逻辑相对简单可纯托管实现；复杂情况回退 FFmpeg |
| 原始帧读写器作为独立格式 | 无容器的 YUV/RGB 原始帧数据在 IoT 场景常见（摄像头直接输出 YUV），需要支持 |
| `ReadFrame()` 返回 `VPacket` | 容器层不关心编码细节，返回统一数据包结构，与编解码引擎通过 VPacket 衔接 |
| 工厂优先扩展名再魔术字节 | 扩展名命中最快；魔术字节兜底覆盖扩展名错误的情况 |
| 容器读取器实现 `IDisposable` | 需要释放文件句柄和 Stream 资源 |
| MOV/3GP 复用 MP4 而非重写 | ISO BMFF 主干一致，差异集中在 ftyp 品牌、轨道与少数 Box；复用可降低维护成本 |
| 长尾容器不原生解析 | WMV/ASF/Ogg/MXF 场景少、维护成本高；经 FFmpeg 转码到常用容器，能力边界清晰 |

---

（完）

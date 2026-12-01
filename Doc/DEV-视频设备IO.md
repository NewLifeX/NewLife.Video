# DEV-视频设备I/O

> 版本：v1.1 | 日期：2026-12-01
> 需求对应：[需求文档](需求文档.md) 第 6 章 | 功能清单：[功能模块清单](模块清单.md)

---

## 1. 模块职责

| 职责 | 说明 |
|---|---|
| 设备发现 | 枚举系统视频捕获设备（摄像头） |
| 视频采集 | 从摄像头/屏幕获取视频帧 |
| 后端适配 | 跨平台抽象，Windows DirectShow / Linux V4L2 |
| 生命周期管理 | 设备打开→启动采集→停止→释放 |

---

## 2. 核心组件

| 组件 | 说明 |
|---|---|
| `IVideoCaptureDevice` | 捕获设备接口：`Name` / `SupportedFormats` / `StartCapture()` / `StopCapture()` / `FrameCaptured` 事件 |
| `VideoDeviceInfo` | 设备信息：名称、ID、支持的分辨率和帧率列表 |
| `VideoDeviceManager` | 设备管理：枚举设备、获取设备详细信息和格式；`CreateDefault()` 装配默认后端 |
| `IVideoBackend` | 后端适配器接口：枚举设备、创建采集器 |
| `VideoBackendFactory` | 后端工厂：根据平台创建对应后端 |
| `FFmpegCaptureDevice` | 采集实现：FFmpeg dshow/v4l2/avfoundation 输入 → rawvideo 整帧读取 |
| `DirectShowBackend` | Windows DirectShow 后端（ffmpeg dshow 枚举与采集） |
| `V4L2Backend` | Linux V4L2 后端（/dev/video* 与 sysfs 名称枚举，ffmpeg v4l2 采集） |
| `AVFoundationBackend` | macOS AVFoundation 后端（ffmpeg avfoundation 枚举与采集） |

---

## 3. 关键流程

### 3.1 摄像头采集流程

```mermaid
sequenceDiagram
    participant App as 调用方
    participant Mgr as VideoDeviceManager
    participant Backend as IVideoBackend
    participant Device as IVideoCaptureDevice

    App->>Mgr: GetDevices()
    Mgr->>Backend: EnumerateDevices()
    Backend-->>Mgr: VideoDeviceInfo[]
    Mgr-->>App: VideoDeviceInfo[]

    App->>Mgr: OpenDevice("摄像头1", 1920x1080, 30fps)
    Mgr->>Backend: CreateCaptureDevice(deviceId, format)
    Backend-->>Mgr: IVideoCaptureDevice
    Mgr-->>App: IVideoCaptureDevice

    App->>Device: FrameCaptured += OnFrame
    App->>Device: StartCapture()
    loop 每帧
        Device-->>App: FrameCaptured(VideoFrame)
        App->>App: 编码/存储/推流
    end
    App->>Device: StopCapture()
```

---

## 4. 设计决策

| 决策 | 理由 |
|---|---|
| 后端适配器模式 | 与 NewLife.Audio 的 `IAudioBackend` 模式一致；平台差异封装在具体后端 |
| FFmpeg 采集线 | DirectShow/V4L2 后端只做设备枚举与设备创建，采集统一走 ffmpeg 管道（`FFmpegCaptureDevice`），避免 COM/ioctl 绑定与原生依赖 |
| 事件驱动帧采集 | 摄像头帧到达是被动的，事件模型最自然；高频场景可加帧缓冲避免丢帧 |
| 先 Win 后 Linux | Windows IoT 设备占多数；Linux V4L2 与 macOS AVFoundation 已按同一 FFmpeg 采集线实现 |
| 格式协商 | 设备支持的分辨率和帧率有限，需提供匹配/回退逻辑 |

---

（完）

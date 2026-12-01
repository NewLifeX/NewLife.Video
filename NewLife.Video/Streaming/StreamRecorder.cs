using NewLife;
using NewLife.Data;
using NewLife.Video.Containers;
using NewLife.Video.Flv;
using NewLife.Video.Ts;

namespace NewLife.Video.Streaming;

/// <summary>录像文件信息</summary>
public class RecordingFileInfo
{
    /// <summary>文件路径</summary>
    public String FilePath { get; set; }

    /// <summary>开始时间（UTC）</summary>
    public DateTime StartTime { get; set; }

    /// <summary>结束时间（UTC）</summary>
    public DateTime EndTime { get; set; }

    /// <summary>时长（毫秒）</summary>
    public Int64 Duration { get; set; }

    /// <summary>文件大小（字节）</summary>
    public Int64 Size { get; set; }

    /// <summary>帧数量</summary>
    public Int32 FrameCount { get; set; }
}

/// <summary>录像切片规则</summary>
public class StreamRecorderOptions
{
    /// <summary>输出目录</summary>
    public String Directory { get; set; }

    /// <summary>容器扩展名（.flv/.ts/.mp4）</summary>
    public String Extension { get; set; } = ".flv";

    /// <summary>单文件最长时长（秒，默认 300；0 表示不限制）</summary>
    public Int32 MaxDurationSeconds { get; set; } = 300;

    /// <summary>单文件最大字节数（默认 0 不限制）</summary>
    public Int64 MaxFileSize { get; set; }

    /// <summary>单文件最多帧数（默认 0 不限制）</summary>
    public Int32 MaxFrames { get; set; }

    /// <summary>目录内保留的最大文件数（默认 0 不清理）</summary>
    public Int32 MaxFiles { get; set; }

    /// <summary>目录内保留的最大总字节数（默认 0 不清理）</summary>
    public Int64 MaxTotalSize { get; set; }
}

/// <summary>持续录像器。按 GOP/时长/大小自动切片输出 FLV/TS/MP4，并维护回放列表与磁盘清理</summary>
/// <remarks>
/// 使用方式：构造时指定目录与切片规则，逐帧调用 <see cref="Write"/>，切片满时自动滚动到新文件。
/// 关键帧到来时才切片，保证每个文件都能独立起播；<see cref="GetRecordings"/> 返回按时间排序的录像清单。
/// </remarks>
public class StreamRecorder : IDisposable
{
    private readonly StreamRecorderOptions _options;
    private readonly List<RecordingFileInfo> _recordings = [];
    private readonly Object _sync = new();

    private IVideoContainerWriter _writer;
    private RecordingFileInfo _current;
    private Int32 _width;
    private Int32 _height;
    private VideoTypes _codecType;
    private Double _frameRate;
    private Boolean _metadataWritten;
    private Boolean _disposed;

    /// <summary>创建持续录像器</summary>
    /// <param name="options">切片规则</param>
    /// <exception cref="ArgumentNullException">选项为空</exception>
    /// <exception cref="ArgumentException">目录为空</exception>
    public StreamRecorder(StreamRecorderOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        if (options.Directory.IsNullOrEmpty()) throw new ArgumentException("Recording directory is required.", nameof(options));

        System.IO.Directory.CreateDirectory(options.Directory);
    }

    /// <summary>已完成的录像列表（按开始时间升序）</summary>
    public IReadOnlyList<RecordingFileInfo> Recordings
    {
        get
        {
            lock (_sync) return _recordings.OrderBy(e => e.StartTime).ToList();
        }
    }

    /// <summary>获取录像清单</summary>
    /// <param name="start">开始时间（UTC，可选）</param>
    /// <param name="end">结束时间（UTC，可选）</param>
    /// <returns>录像列表</returns>
    public IReadOnlyList<RecordingFileInfo> GetRecordings(DateTime? start = null, DateTime? end = null)
    {
        var list = Recordings;
        if (start == null && end == null) return list;

        return list.Where(e =>
            (start == null || e.EndTime >= start.Value) &&
            (end == null || e.StartTime <= end.Value)).ToList();
    }

    /// <summary>写入视频元数据（首次写入帧前必须调用）</summary>
    /// <param name="width">视频宽度</param>
    /// <param name="height">视频高度</param>
    /// <param name="codecType">编码类型</param>
    /// <param name="frameRate">帧率</param>
    public void WriteMetadata(Int32 width, Int32 height, VideoTypes codecType, Double frameRate)
    {
        lock (_sync)
        {
            _width = width;
            _height = height;
            _codecType = codecType;
            _frameRate = frameRate > 0 ? frameRate : 25.0;
            _metadataWritten = true;
        }
    }

    /// <summary>写入一帧并按时长/大小/帧数自动切片</summary>
    /// <param name="packet">视频帧</param>
    /// <exception cref="InvalidOperationException">未先调用 <see cref="WriteMetadata"/></exception>
    public void Write(VPacket packet)
    {
        if (packet?.Data == null) return;

        lock (_sync)
        {
            if (!_metadataWritten) throw new InvalidOperationException(L.T("StreamRecorder.WriteMetadata must be called before writing frames."));

            _lastPts = packet.PTS;

            // 达到切片阈值时，在关键帧处关闭旧文件，保证新文件可独立起播
            if (_writer != null && packet.IsKeyFrame && ShouldRotate(packet.PTS))
            {
                CloseSegment(packet.PTS);
            }

            // 无关键帧时不新建文件，避免产生无法起播的碎片
            if (_writer == null)
            {
                if (!packet.IsKeyFrame) return;
                StartSegment(packet.PTS);
            }

            _writer.WriteFrame(packet);
            _current.FrameCount++;

            // 每 25 帧采样一次文件大小，避免逐帧 stat 带来的 IO 开销
            if (_current.FrameCount <= 4 || _current.FrameCount % 25 == 0)
                _current.Size = File.Exists(_current.FilePath) ? new FileInfo(_current.FilePath).Length : 0;
        }
    }

    /// <summary>结束当前切片并释放写入器</summary>
    public void Stop()
    {
        lock (_sync)
        {
            if (_writer != null) CloseSegment(_lastPts);
        }
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }

    private Int64 _lastPts;

    #region 切片管理

    private Boolean ShouldRotate(Int64 pts)
    {
        if (_current == null) return false;

        if (_options.MaxFrames > 0 && _current.FrameCount >= _options.MaxFrames) return true;
        if (_options.MaxDurationSeconds > 0 && pts - _segmentStartPts >= _options.MaxDurationSeconds * 1000L) return true;
        if (_options.MaxFileSize > 0 && _current.Size >= _options.MaxFileSize) return true;

        return false;
    }

    private void StartSegment(Int64 pts)
    {
        var now = DateTime.UtcNow;
        var name = now.ToString("yyyyMMdd_HHmmss_fff") + _options.Extension;
        var path = Path.Combine(_options.Directory, name);

        _current = new RecordingFileInfo
        {
            FilePath = path,
            StartTime = now,
            EndTime = now,
            FrameCount = 0,
        };
        _segmentStartPts = pts;

        _writer = CreateWriter(path);
        _writer.WriteMetadata(_width, _height, _codecType, _frameRate);
    }

    private Int64 _segmentStartPts;

    private void CloseSegment(Int64 pts)
    {
        if (_writer == null || _current == null) return;

        try
        {
            _writer.Dispose();
        }
        catch
        {
            // 关闭失败不应阻断后续录制
        }

        _writer = null;
        _current.EndTime = DateTime.UtcNow;
        _current.Duration = Math.Max(0, pts - _segmentStartPts);
        _current.Size = File.Exists(_current.FilePath) ? new FileInfo(_current.FilePath).Length : 0;

        _recordings.Add(_current);
        _current = null;

        Cleanup();
    }

    private IVideoContainerWriter CreateWriter(String path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".ts" => new TsWriter(path),
            ".mp4" or ".m4v" => new NewLife.Video.FMp4.Mp4Writer(path, true),
            _ => new FlvWriter(path),
        };
    }

    /// <summary>按 MaxFiles/MaxTotalSize 清理最旧录像</summary>
    private void Cleanup()
    {
        if (_options.MaxFiles <= 0 && _options.MaxTotalSize <= 0) return;

        var ordered = _recordings.OrderBy(e => e.StartTime).ToList();
        while (ordered.Count > 0)
        {
            var overCount = _options.MaxFiles > 0 && ordered.Count > _options.MaxFiles;
            var totalSize = ordered.Sum(e => e.Size);
            var overSize = _options.MaxTotalSize > 0 && totalSize > _options.MaxTotalSize;
            if (!overCount && !overSize) break;

            var oldest = ordered[0];
            ordered.RemoveAt(0);
            _recordings.Remove(oldest);
            try
            {
                if (File.Exists(oldest.FilePath)) File.Delete(oldest.FilePath);
            }
            catch
            {
                // 文件占用时跳过，等待下次清理
            }
        }
    }

    #endregion
}

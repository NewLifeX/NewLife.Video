using NewLife;

namespace NewLife.Video.Streaming;

/// <summary>音频输出目标。接收 PCM s16le 数据并交给具体设备/文件</summary>
public interface IAudioSink : IDisposable
{
    /// <summary>采样率（Hz）</summary>
    Int32 SampleRate { get; }

    /// <summary>声道数</summary>
    Int32 Channels { get; }

    /// <summary>写入 PCM 数据（s16le）</summary>
    /// <param name="pcm">PCM 字节</param>
    void Write(ReadOnlySpan<Byte> pcm);
}

/// <summary>空音频输出。仅按采样率消耗数据（模拟实时节奏），用于无音频设备的环境</summary>
public class NullAudioSink : IAudioSink
{
    private readonly Int64 _startTicks;
    private Int64 _samplesWritten;

    /// <summary>采样率</summary>
    public Int32 SampleRate { get; }

    /// <summary>声道数</summary>
    public Int32 Channels { get; }

    /// <summary>是否按实时节奏阻塞</summary>
    public Boolean Pacing { get; set; } = true;

    /// <summary>已写入样本帧数（每帧含多个声道采样）</summary>
    public Int64 SamplesWritten => _samplesWritten;

    /// <summary>创建空音频输出</summary>
    /// <param name="sampleRate">采样率</param>
    /// <param name="channels">声道数</param>
    public NullAudioSink(Int32 sampleRate = 48000, Int32 channels = 2)
    {
        SampleRate = sampleRate > 0 ? sampleRate : 48000;
        Channels = channels > 0 ? channels : 2;
        _startTicks = Runtime.TickCount64;
    }

    /// <summary>写入 PCM 数据</summary>
    /// <param name="pcm">PCM 字节</param>
    public void Write(ReadOnlySpan<Byte> pcm)
    {
        if (pcm.Length == 0) return;

        _samplesWritten += pcm.Length / (2 * Channels);
        if (!Pacing) return;

        // 按已写样本应消耗的时间对齐，避免音频管道空转
        var expectedMs = _samplesWritten * 1000 / SampleRate;
        var actualMs = Runtime.TickCount64 - _startTicks;
        var delay = expectedMs - actualMs;
        if (delay > 0) Thread.Sleep((Int32)Math.Min(delay, 100));
    }

    /// <summary>释放资源</summary>
    public void Dispose() { }
}

/// <summary>WAV 文件音频输出。把 PCM 流写成可播放的 RIFF/WAVE 文件</summary>
public class WaveFileAudioSink : IAudioSink
{
    private readonly FileStream _stream;
    private readonly Int32 _dataLengthPos;
    private Int64 _dataLength;
    private Boolean _disposed;

    /// <summary>采样率</summary>
    public Int32 SampleRate { get; }

    /// <summary>声道数</summary>
    public Int32 Channels { get; }

    /// <summary>创建 WAV 文件输出</summary>
    /// <param name="filePath">输出文件路径</param>
    /// <param name="sampleRate">采样率</param>
    /// <param name="channels">声道数</param>
    public WaveFileAudioSink(String filePath, Int32 sampleRate = 48000, Int32 channels = 2)
    {
        if (filePath == null) throw new ArgumentNullException(nameof(filePath));

        SampleRate = sampleRate > 0 ? sampleRate : 48000;
        Channels = channels > 0 ? channels : 2;

        _stream = new FileStream(filePath, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
        WriteHeader();

        _dataLengthPos = (Int32)_stream.Position - 4;
    }

    /// <summary>写入 PCM 数据</summary>
    /// <param name="pcm">PCM 字节</param>
    public void Write(ReadOnlySpan<Byte> pcm)
    {
        if (pcm.Length == 0 || _disposed) return;

#if NETSTANDARD2_0 || NETFRAMEWORK
        var buffer = pcm.ToArray();
        _stream.Write(buffer, 0, buffer.Length);
#else
        _stream.Write(pcm);
#endif
        _dataLength += pcm.Length;
    }

    /// <summary>关闭文件并回填长度</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_stream.CanSeek)
        {
            _stream.Seek(_dataLengthPos, SeekOrigin.Begin);
            WriteU4(_stream, (UInt32)_dataLength);
            _stream.Seek(0, SeekOrigin.End);
        }

        _stream.Dispose();
    }

    private void WriteHeader()
    {
        WriteAscii(_stream, "RIFF");
        WriteU4(_stream, 0); // RIFF 大小占位
        WriteAscii(_stream, "WAVE");
        WriteAscii(_stream, "fmt ");
        WriteU4(_stream, 16);
        WriteU2(_stream, 1); // PCM
        WriteU2(_stream, (UInt16)Channels);
        WriteU4(_stream, (UInt32)SampleRate);
        WriteU4(_stream, (UInt32)(SampleRate * Channels * 2)); // byte rate
        WriteU2(_stream, (UInt16)(Channels * 2));              // block align
        WriteU2(_stream, 16);                                  // bits per sample
        WriteAscii(_stream, "data");
        WriteU4(_stream, 0); // data 大小占位
    }

    private static void WriteAscii(Stream stream, String text)
    {
        for (var i = 0; i < text.Length; i++) stream.WriteByte((Byte)text[i]);
    }

    private static void WriteU4(Stream stream, UInt32 value)
    {
        stream.WriteByte((Byte)value);
        stream.WriteByte((Byte)(value >> 8));
        stream.WriteByte((Byte)(value >> 16));
        stream.WriteByte((Byte)(value >> 24));
    }

    private static void WriteU2(Stream stream, UInt16 value)
    {
        stream.WriteByte((Byte)value);
        stream.WriteByte((Byte)(value >> 8));
    }
}

/// <summary>PCM 音频参数与音量处理</summary>
public class PcmAudioSettings
{
    /// <summary>采样率（默认 48000）</summary>
    public Int32 SampleRate { get; set; } = 48000;

    /// <summary>声道数（默认 2）</summary>
    public Int32 Channels { get; set; } = 2;

    /// <summary>音量（0.0~1.0）</summary>
    public Double Volume { get; set; } = 1.0;

    /// <summary>是否静音</summary>
    public Boolean Muted { get; set; }

    /// <summary>音轨序号（FFmpeg -map 选择用，-1 表示首个音轨）</summary>
    public Int32 AudioTrackIndex { get; set; } = -1;
}

/// <summary>PCM s16le 音量与静音处理。原地缩放样本</summary>
public static class PcmAudioProcessor
{
    /// <summary>应用音量与静音</summary>
    /// <param name="pcm">PCM s16le 数据（原地修改）</param>
    /// <param name="settings">音频设置</param>
    public static void ApplyVolume(Span<Byte> pcm, PcmAudioSettings settings)
    {
        if (settings == null) return;

        if (settings.Muted)
        {
            pcm.Clear();
            return;
        }

        var volume = settings.Volume;
        if (Math.Abs(volume - 1.0) < 0.001) return;

        var factor = (Int32)Math.Round(volume * 65536);
        for (var i = 0; i + 1 < pcm.Length; i += 2)
        {
            var sample = (Int16)(pcm[i] | (pcm[i + 1] << 8));
            var scaled = sample * factor / 65536;
            if (scaled > Int16.MaxValue) scaled = Int16.MaxValue;
            if (scaled < Int16.MinValue) scaled = Int16.MinValue;
            pcm[i] = (Byte)scaled;
            pcm[i + 1] = (Byte)(scaled >> 8);
        }
    }
}

/// <summary>音视频同步控制器。以音频时钟为基准决定视频帧的等待/丢帧</summary>
/// <remarks>
/// 音频不可用时回退到系统时钟。视频 PTS 落后音频超过阈值时建议丢帧，超前时给出等待时长，
/// 由播放器按返回的延迟执行 Thread.Sleep，实现音视频同步。
/// </remarks>
public class AvSyncController
{
    private readonly Object _sync = new();
    private Int64 _audioSamples;
    private Int64 _audioStartTicks = -1;
    private DateTime _streamStart = DateTime.MinValue;

    /// <summary>音频采样率</summary>
    public Int32 AudioSampleRate { get; set; } = 48000;

    /// <summary>音频声道数</summary>
    public Int32 AudioChannels { get; set; } = 2;

    /// <summary>是否已收到音频数据</summary>
    public Boolean HasAudio
    {
        get { lock (_sync) return _audioSamples > 0; }
    }

    /// <summary>丢帧阈值（毫秒，视频落后音频超过该值时丢帧）</summary>
    public Int32 DropThresholdMs { get; set; } = 120;

    /// <summary>标记媒体开始</summary>
    /// <param name="streamStart">媒体起始时间（UTC）</param>
    public void Start(DateTime streamStart)
    {
        lock (_sync)
        {
            _streamStart = streamStart;
            _audioSamples = 0;
            _audioStartTicks = Runtime.TickCount64;
        }
    }

    /// <summary>上报已输出的音频样本帧数</summary>
    /// <param name="frames">样本帧数（每帧含全部声道）</param>
    public void ReportAudioFrames(Int64 frames)
    {
        lock (_sync) _audioSamples += frames;
    }

    /// <summary>获取当前音频时钟（毫秒）</summary>
    /// <returns>自播放开始的毫秒数</returns>
    public Int64 GetAudioClockMs()
    {
        lock (_sync)
        {
            if (_audioSamples > 0 && AudioSampleRate > 0)
                return _audioSamples * 1000 / AudioSampleRate;

            return _audioStartTicks >= 0 ? Runtime.TickCount64 - _audioStartTicks : 0;
        }
    }

    /// <summary>根据视频 PTS 计算同步结果</summary>
    /// <param name="videoPtsMs">视频帧 PTS（毫秒）</param>
    /// <returns>同步动作</returns>
    public AvSyncResult SyncVideo(Int64 videoPtsMs)
    {
        var audioMs = GetAudioClockMs();
        var delta = videoPtsMs - audioMs;

        if (delta < -DropThresholdMs)
            return new AvSyncResult { Action = AvSyncAction.Drop, DelayMs = 0, DeltaMs = delta };

        return delta > 5
            ? new AvSyncResult { Action = AvSyncAction.Wait, DelayMs = delta, DeltaMs = delta }
            : new AvSyncResult { Action = AvSyncAction.Render, DelayMs = 0, DeltaMs = delta };
    }
}

/// <summary>音视频同步动作</summary>
public enum AvSyncAction
{
    /// <summary>立即渲染</summary>
    Render,

    /// <summary>等待后渲染</summary>
    Wait,

    /// <summary>丢弃该视频帧</summary>
    Drop,
}

/// <summary>音视频同步结果</summary>
public class AvSyncResult
{
    /// <summary>建议动作</summary>
    public AvSyncAction Action { get; set; }

    /// <summary>建议等待时长（毫秒）</summary>
    public Int64 DelayMs { get; set; }

    /// <summary>视频相对音频的时间差（毫秒，正数表示视频超前）</summary>
    public Int64 DeltaMs { get; set; }
}

/// <summary>FFmpeg 音频播放管道。通过管道把音轨解码为 PCM s16le，交给 <see cref="IAudioSink"/> 输出</summary>
/// <remarks>
/// 使用 ffmpeg `-vn -f s16le` 输出音频；支持静音/音量与音轨选择，
/// 输出样本数上报给 <see cref="AvSyncController"/> 作为音视频同步基准时钟。
/// </remarks>
public class FfmpegAudioPlayer : IDisposable
{
    private readonly String _ffmpegPath;
    private System.Diagnostics.Process _process;
    private Thread _readThread;
    private volatile Boolean _running;
    private Boolean _disposed;

    /// <summary>音频输出目标</summary>
    public IAudioSink Sink { get; }

    /// <summary>音频设置（音量/静音/音轨）</summary>
    public PcmAudioSettings Settings { get; }

    /// <summary>同步控制器（样本数自动上报）</summary>
    public AvSyncController Sync { get; }

    /// <summary>是否正在输出</summary>
    public Boolean IsPlaying => _running;

    /// <summary>已输出字节数</summary>
    public Int64 BytesWritten { get; private set; }

    /// <summary>创建 FFmpeg 音频播放器</summary>
    /// <param name="sink">音频输出目标</param>
    /// <param name="settings">音频设置</param>
    /// <param name="sync">同步控制器</param>
    /// <param name="ffmpegPath">ffmpeg 路径，可为空</param>
    /// <exception cref="ArgumentNullException">sink 为空</exception>
    public FfmpegAudioPlayer(IAudioSink sink, PcmAudioSettings settings = null, AvSyncController sync = null, String ffmpegPath = null)
    {
        Sink = sink ?? throw new ArgumentNullException(nameof(sink));
        Settings = settings ?? new PcmAudioSettings { SampleRate = sink.SampleRate, Channels = sink.Channels };
        Sync = sync ?? new AvSyncController { AudioSampleRate = sink.SampleRate, AudioChannels = sink.Channels };
        _ffmpegPath = ffmpegPath;
    }

    /// <summary>启动音频管道</summary>
    /// <param name="url">媒体源地址</param>
    /// <exception cref="ArgumentNullException">地址为空</exception>
    /// <exception cref="InvalidOperationException">FFmpeg 启动失败</exception>
    public void Start(String url)
    {
        if (url == null) throw new ArgumentNullException(nameof(url));
        if (_running) return;

        var map = Settings.AudioTrackIndex >= 0 ? $"-map 0:a:{Settings.AudioTrackIndex} " : "";
        var args = $"-i \"{url}\" {map}-vn -acodec pcm_s16le -ar {Settings.SampleRate} -ac {Settings.Channels} -f s16le pipe:1";

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = _ffmpegPath ?? "ffmpeg",
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            UseShellExecute = false,
        };

        _process = System.Diagnostics.Process.Start(psi);
        if (_process == null) throw new InvalidOperationException(L.T("Failed to start ffmpeg for audio playback."));

        _running = true;
        Sync.Start(DateTime.UtcNow);

        _readThread = new Thread(ReadLoop) { IsBackground = true, Name = "FFmpegAudio" };
        _readThread.Start();
    }

    /// <summary>停止音频管道</summary>
    public void Stop()
    {
        _running = false;
        try
        {
            if (_process != null && !_process.HasExited) _process.Kill();
        }
        catch
        {
            // 进程已退出时忽略
        }
    }

    /// <summary>释放资源</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        try { _process?.Dispose(); } catch { }
    }

    private void ReadLoop()
    {
        var buffer = new Byte[4096];
        var blockSize = Math.Max(2, Settings.Channels * 2);

        try
        {
            var stream = _process?.StandardOutput.BaseStream;
            if (stream == null) return;

            while (_running)
            {
                var read = stream.Read(buffer, 0, buffer.Length);
                if (read <= 0) break;

                var span = new Span<Byte>(buffer, 0, read - read % blockSize);
                PcmAudioProcessor.ApplyVolume(span, Settings);
                Sink.Write(span);

                BytesWritten += span.Length;
                Sync.ReportAudioFrames(span.Length / blockSize);
            }
        }
        catch
        {
            // 管道中断时静默退出，状态由 IsPlaying 反映
        }
        finally
        {
            _running = false;
        }
    }
}

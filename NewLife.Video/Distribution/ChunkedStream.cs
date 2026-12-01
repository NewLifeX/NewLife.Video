using System.Text;

namespace NewLife.Video.Distribution;

/// <summary>HTTP/1.1 chunked 编码流。每次 Flush 把已写数据作为一个 chunk 发送</summary>
internal sealed class ChunkedStream : Stream
{
    private static readonly Byte[] _crlf = [0x0D, 0x0A];
    private static readonly Byte[] _end = [0x30, 0x0D, 0x0A, 0x0D, 0x0A]; // 0\r\n\r\n

    private readonly Stream _inner;
    private readonly Boolean _leaveOpen;
    private readonly MemoryStream _buffer = new();
    private Boolean _completed;

    public ChunkedStream(Stream inner, Boolean leaveOpen = true)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _leaveOpen = leaveOpen;
    }

    public override Boolean CanRead => false;

    public override Boolean CanSeek => false;

    public override Boolean CanWrite => true;

    public override Int64 Length => throw new NotSupportedException();

    public override Int64 Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
        if (_buffer.Length > 0)
        {
            var length = (Int32)_buffer.Length;
            var header = Encoding.ASCII.GetBytes($"{length:X}\r\n");
            _inner.Write(header, 0, header.Length);
            _buffer.Position = 0;
            _buffer.CopyTo(_inner);
            _inner.Write(_crlf, 0, _crlf.Length);
            _buffer.SetLength(0);
        }

        _inner.Flush();
    }

    public override Int32 Read(Byte[] buffer, Int32 offset, Int32 count) => throw new NotSupportedException();

    public override Int64 Seek(Int64 offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(Int64 value) => throw new NotSupportedException();

    public override void Write(Byte[] buffer, Int32 offset, Int32 count)
    {
        if (_completed || count <= 0) return;
        _buffer.Write(buffer, offset, count);
    }

    public void Complete()
    {
        if (_completed) return;

        Flush();
        _completed = true;
        _inner.Write(_end, 0, _end.Length);
        _inner.Flush();
    }

    protected override void Dispose(Boolean disposing)
    {
        if (disposing)
        {
            try { Complete(); } catch { }
            if (!_leaveOpen) _inner.Dispose();
        }
        base.Dispose(disposing);
    }
}

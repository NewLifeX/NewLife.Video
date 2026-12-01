namespace NewLife.Video.FMp4.Buffers;

/// <summary>fMP4 缓冲区写入器。基于 Span&lt;Byte&gt; 的大端写入，零分配</summary>
internal ref partial struct Fmp4BufferWriter
{
    private readonly Span<Byte> _buffer;
    public Fmp4BufferWriter(Span<Byte> buffer)
    {
        _buffer = buffer;
        WrittenCount = 0;
    }

    public Span<Byte> Free => _buffer[WrittenCount..];

    public Span<Byte> Written => _buffer[..WrittenCount];

    public Int32 WrittenCount { get; private set; }

    public void Advance(Int32 count) => WrittenCount += count;
}

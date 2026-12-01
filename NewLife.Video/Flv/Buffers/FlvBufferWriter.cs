using System;

namespace NewLife.Video.Flv;
    /// <summary>FLV 缓冲区写入器。基于 Span&lt;Byte&gt; 的大端写入，零分配</summary>
    internal ref partial struct FlvBufferWriter
    {
        private readonly Span<Byte> _buffer;
        public FlvBufferWriter(Span<Byte> buffer)
        {
            _buffer = buffer;
            WrittenCount = 0;
        }

        public Span<Byte> Free => _buffer.Slice(WrittenCount);

        public Span<Byte> Written => _buffer.Slice(0, WrittenCount);

        public Int32 WrittenCount { get; private set; }

        public void Advance(Int32 count) => WrittenCount += count;
    }

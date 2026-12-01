using System.Buffers.Binary;
using System.Text;

namespace NewLife.Video.FMp4.MessagePack;
    /// <summary>fMP4 消息解析读取器</summary>
    public ref struct Fmp4MessagePackReader
    {
        /// <summary>获取或设置读取器</summary>
        public ReadOnlySpan<Byte> Reader { get; private set; }

        /// <summary>获取源数据缓冲区</summary>
        public ReadOnlySpan<Byte> SrcBuffer { get; }

        /// <summary>获取或设置读取器数量</summary>
        public Int32 ReaderCount { get; private set; }

        /// <summary>初始化 Fmp4MessagePackReader 实例</summary>
        /// <param name="srcBuffer">参数 srcBuffer</param>
        public Fmp4MessagePackReader(ReadOnlySpan<Byte> srcBuffer)
        {
            SrcBuffer = srcBuffer;
            ReaderCount = 0;
            Reader = srcBuffer;
        }

        /// <summary>读取 16 位无符号整数</summary>
        /// <returns>读取到的值</returns>
        public UInt16 ReadUInt16() => BinaryPrimitives.ReadUInt16BigEndian(GetReadOnlySpan(2));

        /// <summary>读取 ISO 639-2 三字母语言代码</summary>
        /// <returns>语言代码字符串</returns>
        public String ReadIso639()
        {
            Int32 bits = ReadUInt16();
            var sb = new StringBuilder();
            for (var i = 0; i < 3; i++)
            {
                var c = (bits >> (2 - i) * 5) & 0x1f;
                sb.Append((Char)(c + 0x60));
            }
            return sb.ToString();
        }

        private ReadOnlySpan<Byte> GetReadOnlySpan(Int32 count)
        {
            ReaderCount += count;
            return Reader.Slice(ReaderCount - count);
        }
    }
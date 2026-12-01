using NewLife.Video.FMp4.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace NewLife.Video.FMp4.MessagePack;
    /// <summary>fMP4 消息打包写入器</summary>
    public ref struct Fmp4MessagePackWriter
    {
        private Fmp4BufferWriter writer;

        private Int32 TrunDataOffsetPosition;

        private Int32 MfraSizePosition;
        private Int32 MoofOffsetPosition;

        /// <summary>初始化 Fmp4MessagePackWriter 实例</summary>
        /// <param name="buffer">目标缓冲区</param>
        public Fmp4MessagePackWriter(Span<Byte> buffer)
        {
            this.writer = new Fmp4BufferWriter(buffer);
            TrunDataOffsetPosition = 0;
            MfraSizePosition = 0;
            MoofOffsetPosition = 0;
        }
        /// <summary>刷新并返回已写入的字节数组</summary>
        /// <returns>已写入的字节数组</returns>
        public Byte[] FlushAndGetArray() => writer.Written.ToArray();
        /// <summary>写入字节</summary>
        /// <param name="value">要写入的值</param>
        public void WriteByte(Byte value)
        {
            var span = writer.Free;
            span[0] = value;
            writer.Advance(1);
        }

        /// <summary>写入 16 位无符号整数</summary>
        /// <param name="value">要写入的值</param>
        public void WriteUInt16(UInt16 value)
        {
            BinaryPrimitives.WriteUInt16BigEndian(writer.Free, value);
            writer.Advance(2);
        }

        /// <summary>写入 16 位有符号整数</summary>
        /// <param name="value">要写入的值</param>
        public void WriteInt16(Int16 value)
        {
            BinaryPrimitives.WriteInt16BigEndian(writer.Free, value);
            writer.Advance(2);
        }

        /// <summary>写入 32 位有符号整数</summary>
        /// <param name="value">要写入的值</param>
        public void WriteInt32(Int32 value)
        {
            BinaryPrimitives.WriteInt32BigEndian(writer.Free, value);
            writer.Advance(4);
        }

        /// <summary>写入 64 位无符号整数</summary>
        /// <param name="value">要写入的值</param>
        public void WriteUInt64(UInt64 value)
        {
            BinaryPrimitives.WriteUInt64BigEndian(writer.Free, value);
            writer.Advance(8);
        }

        /// <summary>写入 32 位无符号整数</summary>
        /// <param name="value">要写入的值</param>
        public void WriteUInt32(UInt32 value)
        {
            BinaryPrimitives.WriteUInt32BigEndian(writer.Free, value);
            writer.Advance(4);
        }

        /// <summary>写入小端 32 位无符号整数</summary>
        /// <param name="value">要写入的值</param>
        public void WriteUInt32Little(UInt32 value)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(writer.Free, value);
            writer.Advance(4);
        }

        /// <summary>写入 24 位无符号整数</summary>
        /// <param name="value">要写入的值</param>
        public void WriteUInt24(UInt32 value)
        {
            var span = writer.Free;
            span[0] = (Byte)(value >> 16);
            span[1] = (Byte)(value >> 8);
            span[2] = (Byte)value;
            writer.Advance(3);
        }

        /// <summary>写入 ASCII 字符串</summary>
        /// <param name="value">要写入的值</param>
        public void WriteASCII(String value)
        {
            var data = Encoding.ASCII.GetBytes(value);
            data.CopyTo(writer.Free);
            writer.Advance(data.Length);
        }

        /// <summary>写入 UTF-8 字符串</summary>
        /// <param name="value">要写入的值</param>
        public void WriteUTF8(String value)
        {
            var data = Encoding.UTF8.GetBytes(value);
            data.CopyTo(writer.Free);
            writer.Advance(data.Length);
        }

        /// <summary>写入字节数组</summary>
        /// <param name="src">源数据</param>
        public void WriteArray(ReadOnlySpan<Byte> src)
        {
            src.CopyTo(writer.Free);
            writer.Advance(src.Length);
        }
        /// <summary>跳过指定数量的字节</summary>
        /// <param name="count">数量</param>
        /// <param name="position">回填位置</param>
        public void Skip(Int32 count, out Int32 position)
        {
            position = writer.WrittenCount;
            var tmp = new Byte[count];
            tmp.CopyTo(writer.Free);
            writer.Advance(count);
        }
        /// <summary>在指定位置回填 16 位无符号整数</summary>
        /// <param name="value">要写入的值</param>
        /// <param name="position">回填位置</param>
        public void WriteUInt16Return(UInt16 value, Int32 position) => BinaryPrimitives.WriteUInt16BigEndian(writer.Written.Slice(position, 2), value);

        /// <summary>在指定位置回填 32 位有符号整数</summary>
        /// <param name="value">要写入的值</param>
        /// <param name="position">回填位置</param>
        public void WriteInt32Return(Int32 value, Int32 position) => BinaryPrimitives.WriteInt32BigEndian(writer.Written.Slice(position, 4), value);

        /// <summary>在指定位置回填 32 位无符号整数</summary>
        /// <param name="value">要写入的值</param>
        /// <param name="position">回填位置</param>
        public void WriteUInt32Return(UInt32 value, Int32 position) => BinaryPrimitives.WriteUInt32BigEndian(writer.Written.Slice(position, 4), value);

        /// <summary>在指定位置回填 64 位无符号整数</summary>
        /// <param name="value">要写入的值</param>
        /// <param name="position">回填位置</param>
        public void WriteUInt64Return(UInt64 value, Int32 position) => BinaryPrimitives.WriteUInt64BigEndian(writer.Written.Slice(position, 8), value);

        /// <summary>在指定位置回填字节</summary>
        /// <param name="value">要写入的值</param>
        /// <param name="position">回填位置</param>
        public void WriteByteReturn(Byte value, Int32 position) => writer.Written[position] = value;

        /// <summary>获取当前写入位置</summary>
        /// <returns>当前写入位置</returns>
        public Int32 GetCurrentPosition() => writer.WrittenCount;

        /// <summary>记录 TRUN 数据偏移回填位置</summary>
        public void CreateTrunOffsetPosition() => TrunDataOffsetPosition = writer.WrittenCount;

        /// <summary>获取 TRUN 数据偏移回填位置</summary>
        /// <returns>回填位置</returns>
        public Int32 GetTrunOffsetPosition() => TrunDataOffsetPosition;

        /// <summary>清除 TRUN 数据偏移回填位置</summary>
        public void ClearTrunOffsetPosition() => TrunDataOffsetPosition = 0;

        /// <summary>记录 MFRA 大小回填位置</summary>
        public void CreateMfraSizePosition() => MfraSizePosition = writer.WrittenCount;

        /// <summary>获取 MFRA 大小回填位置</summary>
        /// <returns>回填位置</returns>
        public Int32 GetMfraSizePosition() => MfraSizePosition;

        /// <summary>清除 MFRA 大小回填位置</summary>
        public void ClearMfraSizePosition() => MfraSizePosition = 0;

        /// <summary>记录 MOOF 偏移回填位置</summary>
        public void CreateMoofOffsetPosition() => MoofOffsetPosition = writer.WrittenCount;

        /// <summary>获取 MOOF 偏移回填位置</summary>
        /// <returns>回填位置</returns>
        public Int32 GetMoofOffsetPosition() => MoofOffsetPosition;

        /// <summary>清除 MOOF 偏移回填位置</summary>
        public void ClearMoofOffsetPosition() => MoofOffsetPosition = 0;

        /// <summary>ref</summary>
        /// <param name="language"></param>
        public void WriteIso639(String language)
        {
            var bytes = Encoding.UTF8.GetBytes(language);
            var bits = 0;
            for (var i = 0; i < 3; i++)
            {
                bits += (bytes[i] - 0x60) << (2 - i) * 5;
            }
            WriteUInt16((UInt16)bits);
        }
    }

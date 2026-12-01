using NewLife.Video.Flv.Extensions;
using System.Buffers.Binary;
using System.Text;

namespace NewLife.Video.Flv.Metadata;
    /// <summary>音频采样率元数据项</summary>
    public class Amf3Metadata_AudioSampleRate : IAmf3Metadata
    {
        /// <summary>获取或设置字段名长度</summary>
        public UInt16 FieldNameLength { get; set; }
        /// <summary>获取或设置字段名</summary>
        public String FieldName { get; set; } = "audiosamplerate";
        /// <summary>获取或设置数据类型</summary>
        public Byte DataType { get; set; } = 0x00;
        /// <summary>获取或设置值</summary>
        public Object Value { get; set; } = 8000d;

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <returns>序列化后的字节数组</returns>
        public ReadOnlySpan<Byte> ToBuffer()
        {
            var b1 = Encoding.ASCII.GetBytes(FieldName);
            Span<Byte> tmp = new Byte[2 + b1.Length + 1 + 8];
            BinaryPrimitives.WriteUInt16BigEndian(tmp, (UInt16)b1.Length);
            b1.CopyTo(tmp.Slice(2));
            tmp[FieldName.Length + 2] = DataType;
            this.WriteDouble(tmp.Slice(b1.Length + 3));
            return tmp;
        }
    }

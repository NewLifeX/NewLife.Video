using NewLife.Video.Flv.Extensions;
using System.Buffers.Binary;
using System.Text;

namespace NewLife.Video.Flv.Metadata;
    /// <summary>高度元数据项</summary>
    public class Amf3Metadata_Height : IAmf3Metadata
    {
        /// <summary>获取或设置字段名长度</summary>
        public UInt16 FieldNameLength { get; set; }
        /// <summary>获取或设置字段名</summary>
        public String FieldName { get; set; } = "height";
        /// <summary>获取或设置数据类型</summary>
        public Byte DataType { get; set; } = 0x00;
        /// <summary>获取或设置值</summary>
        public Object Value { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <returns>序列化后的字节数组</returns>
        public ReadOnlySpan<Byte> ToBuffer()
        {
            Span<Byte> tmp = new Byte[2 + 6 + 1 + 8];
            var b1 = Encoding.ASCII.GetBytes(FieldName);
            BinaryPrimitives.WriteUInt16BigEndian(tmp, (UInt16)b1.Length);
            b1.CopyTo(tmp.Slice(2));
            tmp[8] = DataType;
            this.WriteDouble(tmp.Slice(9));
            return tmp;
        }
    }

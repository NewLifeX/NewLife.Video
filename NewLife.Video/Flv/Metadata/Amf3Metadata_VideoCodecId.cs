using NewLife.Video.Flv.Extensions;
using System.Buffers.Binary;
using System.Text;

namespace NewLife.Video.Flv.Metadata;
    /// <summary>视频编码 ID 元数据项</summary>
    public class Amf3Metadata_VideoCodecId : IAmf3Metadata
    {
        /// <summary>字段名长度</summary>
        public UInt16 FieldNameLength { get; set; }
        /// <summary>字段名，固定为 videocodecid</summary>
        public String FieldName { get; set; } = "videocodecid";
        /// <summary>AMF3 数据类型，0x00 表示数值</summary>
        public Byte DataType { get; set; } = 0x00;
        /// <summary>视频编码标识值，通常为 <see cref="Enums.CodecId"/> 的数值</summary>
        public Object Value { get; set; }

        /// <summary>序列化为 AMF3 元数据字节</summary>
        /// <returns>编码后的字节序列</returns>
        public ReadOnlySpan<Byte> ToBuffer()
        {
            Span<Byte> tmp = new Byte[2 + 12 + 1 + 8];
            var b1 = Encoding.ASCII.GetBytes(FieldName);
            BinaryPrimitives.WriteUInt16BigEndian(tmp, (UInt16)b1.Length);
            b1.CopyTo(tmp.Slice(2));
            tmp[14] = DataType;
            this.WriteDouble(tmp.Slice(15));
            return tmp;
        }
    }

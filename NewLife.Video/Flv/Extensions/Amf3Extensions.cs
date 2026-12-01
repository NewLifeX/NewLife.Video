using NewLife.Video.Flv.Metadata;

namespace NewLife.Video.Flv.Extensions;
    /// <summary>AMF3 元数据写入扩展</summary>
    public static class Amf3Extensions
    {
        /// <summary>写入双精度浮点数</summary>
        /// <param name="metadata">AMF3 元数据</param>
        /// <param name="value">要写入的值</param>
        public static void WriteDouble(this IAmf3Metadata metadata, Span<Byte> value)
        {
            var flvBuffer = BitConverter.GetBytes(Convert.ToDouble(metadata.Value)).AsSpan();
            flvBuffer.Reverse();
            flvBuffer.CopyTo(value);
        }

        /// <summary>写入布尔值</summary>
        /// <param name="metadata">AMF3 元数据</param>
        /// <param name="value">要写入的值</param>
        public static void WriteBool(this IAmf3Metadata metadata, Span<Byte> value)
        {
            var flvBuffer = BitConverter.GetBytes(Convert.ToBoolean(metadata.Value)).AsSpan();
            flvBuffer.CopyTo(value);
        }
    }

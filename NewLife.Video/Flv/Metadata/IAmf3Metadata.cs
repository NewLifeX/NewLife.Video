namespace NewLife.Video.Flv.Metadata
{
    /// <summary>AMF3 元数据接口</summary>
    public interface IAmf3Metadata
    {
        /// <summary>字段长度</summary>
        UInt16 FieldNameLength { get; set; }

        /// <summary>字段名称</summary>
        String FieldName { get; set; }

        /// <summary>
        /// Amf3数据类型
        /// ref:video_file_format_spec_v10.pdf scriptdatavalue  type
        /// </summary>
        Byte DataType { get; set; }

        /// <summary>对应的值</summary>
        Object Value { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <returns>序列化后的字节数组</returns>
        ReadOnlySpan<Byte> ToBuffer();
    }
}

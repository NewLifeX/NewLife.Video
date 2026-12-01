using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4.Samples;
    /// <summary>SampleEntry</summary>
    public abstract class SampleEntry : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>SampleEntry</summary>
        /// <param name="boxType"></param>
        public SampleEntry(String boxType) : base(boxType) { }

        /// <summary>获取或设置保留字段</summary>
        public Byte[] Reserved { get; set; } = new Byte[6];

        /// <summary>获取或设置数据引用索引</summary>
        public UInt16 DataReferenceIndex { get; set; }

        /// <summary>条目数</summary>
        /// <param name="writer"></param>
        protected void WriterSampleEntryToBuffer(ref Fmp4MessagePackWriter writer)
        {
            foreach (var item in Reserved)
            {
                writer.WriteByte(item);
            }
            writer.WriteUInt16(DataReferenceIndex);
        }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public abstract void ToBuffer(ref Fmp4MessagePackWriter writer);
    }
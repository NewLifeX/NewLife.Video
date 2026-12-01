using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4.Samples;
    /// <summary>mett</summary>
    public class TextMetaDataSampleEntry : SampleEntry
    {
        /// <summary>mett</summary>
        public TextMetaDataSampleEntry() : base("mett") { }

        /// <summary>optional</summary>
        public String ContentEncoding { get; set; }

        /// <summary>条目数</summary>
        public String MimeFormat { get; set; }

        /// <summary>
        /// btrt
        /// optional
        /// </summary>
        public MPEG4BitRateBox BitRateBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public override void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            if (!String.IsNullOrEmpty(ContentEncoding))
            {
                writer.WriteUTF8(ContentEncoding);
            }
            writer.WriteUTF8(MimeFormat ?? "\0");
            BitRateBox?.ToBuffer(ref writer);
        }
    }
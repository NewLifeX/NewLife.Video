using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4.Samples;
    /// <summary>metx</summary>
    public class XMLMetaDataSampleEntry : SampleEntry
    {
        /// <summary>metx</summary>
        public XMLMetaDataSampleEntry() : base("metx") { }

        /// <summary>optional</summary>
        public String ContentEncoding { get; set; }

        /// <summary>Namespace</summary>
        public String Namespace { get; set; }

        /// <summary>optional</summary>
        public String SchemaLocation { get; set; }

        /// <summary>optional</summary>
        public MPEG4BitRateBox BitRateBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public override void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterSampleEntryToBuffer(ref writer);
            if (!String.IsNullOrEmpty(ContentEncoding))
            {
                writer.WriteUTF8(ContentEncoding);
            }
            writer.WriteUTF8(Namespace ?? "\0");
            if (!String.IsNullOrEmpty(SchemaLocation))
            {
                writer.WriteUTF8(SchemaLocation);
            }
            BitRateBox?.ToBuffer(ref writer);

            End(ref writer);
        }
    }
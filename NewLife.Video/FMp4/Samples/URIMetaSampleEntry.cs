using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4.Samples;
    /// <summary>urim</summary>
    public class URIMetaSampleEntry : SampleEntry
    {
        /// <summary>urim</summary>
        public URIMetaSampleEntry() : base("urim") { }

        /// <summary>uri</summary>
        public URIBox TheLabel { get; set; }

        /// <summary>
        /// uriI
        /// optional
        /// </summary>
        public URIInitBox Init { get; set; }

        /// <summary>
        /// btrt
        /// optional
        /// </summary>
        public MPEG4BitRateBox BitRateBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public override void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);

            WriterSampleEntryToBuffer(ref writer);

            TheLabel?.ToBuffer(ref writer);
            Init?.ToBuffer(ref writer);
            BitRateBox?.ToBuffer(ref writer);

            End(ref writer);
        }
    }

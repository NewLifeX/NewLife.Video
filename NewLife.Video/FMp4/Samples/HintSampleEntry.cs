using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4.Samples;
    /// <summary>HintSampleEntry</summary>
    public class HintSampleEntry : SampleEntry
    {
        /// <summary>HintSampleEntry</summary>
        /// <param name="protocol"></param>
        public HintSampleEntry(String protocol) : base(protocol) { }

        /// <summary>获取或设置数据</summary>
        public List<Byte> Data { get; set; } = new List<Byte>();

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public override void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterSampleEntryToBuffer(ref writer);
            if (Data != null && Data.Count > 0)
            {
                foreach (var item in Data)
                {
                    writer.WriteByte(item);
                }
            }
            End(ref writer);
        }
    }
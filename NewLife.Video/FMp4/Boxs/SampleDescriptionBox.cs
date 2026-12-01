using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;
using NewLife.Video.FMp4.Samples;

namespace NewLife.Video.FMp4;
    /// <summary>stsd</summary>
    public class SampleDescriptionBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>stsd</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public SampleDescriptionBox(Byte version = 0, UInt32 flags = 0) : base("stsd", version, flags) { }

        private UInt32 EntryCount { get; set; }

        /// <summary>获取或设置样本描述集合</summary>
        public List<SampleEntry> SampleEntries { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (SampleEntries != null && SampleEntries.Count > 0)
            {
                writer.WriteUInt32((UInt32)SampleEntries.Count);
                foreach (var item in SampleEntries)
                {
                    item.ToBuffer(ref writer);
                }
            }
            else
            {
                writer.WriteUInt32(0);
            }
            End(ref writer);
        }
    }

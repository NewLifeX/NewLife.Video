using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>stsz</summary>
    public class SampleSizeBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>stsz</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public SampleSizeBox(Byte version = 0, UInt32 flags = 0) : base("stsz", version, flags) { }

        /// <summary>获取或设置样本大小</summary>
        public UInt32 SampleSize { get; set; }

        /// <summary>获取或设置样本数量</summary>
        public UInt32 SampleCount { get; set; }

        /// <summary>
        ///  if (sample_size==0)
        ///  length:sample_count
        /// </summary>
        public List<UInt32> EntrySize { get; set; } = new List<UInt32>();

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);

            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt32(SampleSize);

            if (EntrySize.Count <= 0)
            {
                writer.WriteUInt32(0);
                End(ref writer);
                return;
            }

            writer.WriteUInt32((UInt32)EntrySize.Count);
            foreach (var item in EntrySize)
            {
                writer.WriteUInt32(item);
            }

            End(ref writer);
        }
    }
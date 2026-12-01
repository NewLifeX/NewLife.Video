using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>stss</summary>
    public class SyncSampleBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>stss</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public SyncSampleBox(Byte version = 0, UInt32 flags = 0) : base("stss", version, flags) { }

        /// <summary>获取或设置样本编号集合</summary>
        public List<UInt32> SampleNumbers { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);

            WriterFullBoxToBuffer(ref writer);
            if (SampleNumbers != null && SampleNumbers.Count > 0)
            {
                writer.WriteUInt32((UInt32)SampleNumbers.Count);
                foreach (var item in SampleNumbers)
                {
                    writer.WriteUInt32(item);
                }
            }
            else
            {
                writer.WriteUInt32(0);
            }

            End(ref writer);
        }
    }
using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>分区条目 Box。文件分区表中的分区条目容器</summary>
    public class PartitionEntryBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 PartitionEntryBox 实例</summary>
        public PartitionEntryBox() : base("paen") { }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            End(ref writer);
        }
    }

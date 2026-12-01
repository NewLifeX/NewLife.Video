using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>主条目 Box。标识元数据中的主要条目</summary>
    public class PrimaryItemBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 PrimaryItemBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public PrimaryItemBox(Byte version = 0, UInt32 flags = 0) : base("pitm", version, flags) { }

        /// <summary>获取或设置条目 ID</summary>
        public UInt16 ItemID { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt16(ItemID);
            End(ref writer);
        }
    }
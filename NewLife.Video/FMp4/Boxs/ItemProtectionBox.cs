using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>条目保护 Box。包含项目保护信息的容器</summary>
    public class ItemProtectionBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 ItemProtectionBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public ItemProtectionBox(Byte version = 0, UInt32 flags = 0) : base("ipro", version, flags) { }

        /// <summary>获取或设置保护条目数量</summary>
        public UInt16 ProtectionCount { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt16(ProtectionCount);
            End(ref writer);
        }
    }

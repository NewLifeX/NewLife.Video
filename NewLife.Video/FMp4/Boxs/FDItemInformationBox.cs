using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>FD 条目信息 Box。包含文件分发会话信息</summary>
    public class FDItemInformationBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 FDItemInformationBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public FDItemInformationBox(Byte version, UInt32 flags) : base("fiin", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt16 EntryCount { get; set; }
        /// <summary>length:EntryCount</summary>
        public List<PartitionEntryBox> PartitionEntries { get; set; }
        /// <summary>获取或设置会话信息</summary>
        public FDSessionGroupBox SessionInfo { get; set; }
        /// <summary>获取或设置分组 ID 到名称映射</summary>
        public GroupIdToNameBox GroupIdToName { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (PartitionEntries != null)
            {
                EntryCount = (UInt16)PartitionEntries.Count;
                writer.WriteUInt16(EntryCount);
            }
            else writer.WriteUInt16(0);
            End(ref writer);
        }
    }

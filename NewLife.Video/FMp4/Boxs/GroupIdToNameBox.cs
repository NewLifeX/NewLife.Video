using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>组 ID 到名称映射 Box。将组 ID 映射为可读名称</summary>
    public class GroupIdToNameBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 GroupIdToNameBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public GroupIdToNameBox(Byte version = 0, UInt32 flags = 0) : base("gitn", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt16 EntryCount { get; set; }
        /// <summary>获取或设置分组 ID 到名称的映射信息集合</summary>
        public List<GroupIdToNameInfo> GroupIdToNameInfos { get; set; }

        /// <summary>分组 ID 到名称的映射信息</summary>
        public class GroupIdToNameInfo
        {
            /// <summary>获取或设置分组 ID</summary>
            public UInt32 GroupID { get; set; }
            /// <summary>获取或设置分组名称</summary>
            public String GroupName { get; set; }
        }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (GroupIdToNameInfos != null && GroupIdToNameInfos.Count > 0)
            {
                EntryCount = (UInt16)GroupIdToNameInfos.Count;
                writer.WriteUInt16(EntryCount);
                foreach (var info in GroupIdToNameInfos)
                {
                    writer.WriteUInt32(info.GroupID);
                    if (!String.IsNullOrEmpty(info.GroupName)) writer.WriteUTF8(info.GroupName);
                    writer.WriteByte(0);
                }
            }
            else writer.WriteUInt16(0);
            End(ref writer);
        }
    }
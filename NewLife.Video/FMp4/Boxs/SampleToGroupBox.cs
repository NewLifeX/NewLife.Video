using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>
    /// sbgp
    /// </summary>
    public class SampleToGroupBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>
        /// sbgp
        /// </summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public SampleToGroupBox(Byte version, UInt32 flags) : base("sbgp", version, flags) { }

        /// <summary>获取或设置分组类型</summary>
        public UInt32 GroupingType { get; set; }

        /// <summary>
        /// version == 1
        /// </summary>
        public UInt32 GroupingTypeParameter { get; set; }

        /// <summary>获取或设置条目数量</summary>
        public UInt32 EntryCount { get; set; }

        /// <summary>获取或设置样本到分组映射信息集合</summary>
        public List<SampleToGroupInfo> SampleToGroupInfos { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            writer.WriteUInt32(GroupingType);
            if (Version == 1)
            {
                writer.WriteUInt32(GroupingTypeParameter);
            }
            if (SampleToGroupInfos != null && SampleToGroupInfos.Count > 0)
            {
                writer.WriteUInt32((UInt32)SampleToGroupInfos.Count);
                foreach (var item in SampleToGroupInfos)
                {
                    writer.WriteUInt32(item.SampleCount);
                    writer.WriteUInt32(item.GroupDescriptionIndex);
                }
            }
            else
            {
                writer.WriteUInt32(0);
            }
        }

        /// <summary>样本到分组映射信息</summary>
        public class SampleToGroupInfo
        {
            /// <summary>获取或设置样本数量</summary>
            public UInt32 SampleCount { get; set; }
            /// <summary>获取或设置分组描述索引</summary>
            public UInt32 GroupDescriptionIndex { get; set; }
        }
    }
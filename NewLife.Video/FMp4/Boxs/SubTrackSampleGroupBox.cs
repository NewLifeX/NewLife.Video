using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>子轨道样本组 Box。将子轨道关联到样本组描述</summary>
    public class SubTrackSampleGroupBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 SubTrackSampleGroupBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public SubTrackSampleGroupBox(Byte version = 0, UInt32 flags = 0) : base("stsg", version, flags) { }

        /// <summary>获取或设置分组类型</summary>
        public UInt32 GroupingType { get; set; }
        /// <summary>获取或设置条目数量</summary>
        public UInt16 ItemCount { get; set; }
        /// <summary>获取或设置分组描述索引</summary>
        public List<UInt32> GroupDescriptionIndex { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt32(GroupingType);
            if (GroupDescriptionIndex != null && GroupDescriptionIndex.Count > 0)
            {
                ItemCount = (UInt16)GroupDescriptionIndex.Count;
                writer.WriteUInt16(ItemCount);
                foreach (var idx in GroupDescriptionIndex) writer.WriteUInt32(idx);
            }
            else writer.WriteUInt16(0);
            End(ref writer);
        }
    }
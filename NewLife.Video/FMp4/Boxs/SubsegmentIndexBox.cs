using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>子分段索引 Box。定义子分段的范围信息</summary>
    public class SubsegmentIndexBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 SubsegmentIndexBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public SubsegmentIndexBox(Byte version = 0, UInt32 flags = 0) : base("ssix", version, flags) { }

        /// <summary>获取或设置子分段数量</summary>
        public UInt32 SubSegmentCount { get; set; }

        /// <summary>length:SubSegmentCount</summary>
        public List<SubsegmentIndexInfo> SubsegmentIndexInfos { get; set; }

        /// <summary>子分段索引信息</summary>
        public class SubsegmentIndexInfo
        {
            /// <summary>条目数</summary>
            public UInt32 RangesCount { get; set; }

            /// <summary>length:RangesCount</summary>
            public List<SubsegmentRangeInfo> SubsegmentRangeInfos { get; set; } = new List<SubsegmentRangeInfo>();

            /// <summary>子分段范围信息</summary>
            public class SubsegmentRangeInfo
            {
                /// <summary>32 - 8</summary>
                public Byte Level { get; set; }

                /// <summary>32 - 4</summary>
                public UInt32 RangeSize { get; set; }
            }
        }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (SubsegmentIndexInfos != null && SubsegmentIndexInfos.Count > 0)
            {
                SubSegmentCount = (UInt32)SubsegmentIndexInfos.Count;
                writer.WriteUInt32(SubSegmentCount);
                foreach (var info in SubsegmentIndexInfos)
                {
                    if (info.SubsegmentRangeInfos != null)
                    {
                        info.RangesCount = (UInt32)info.SubsegmentRangeInfos.Count;
                        writer.WriteUInt32(info.RangesCount);
                        foreach (var range in info.SubsegmentRangeInfos)
                        {
                            writer.WriteUInt24(range.Level);
                            writer.WriteUInt32(range.RangeSize);
                        }
                    }
                }
            }
            else writer.WriteUInt32(0);
            End(ref writer);
        }
    }
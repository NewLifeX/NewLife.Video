using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>stts</summary>
    public class TimeToSampleBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>stts</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public TimeToSampleBox(Byte version = 0, UInt32 flags = 0) : base("stts", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt32 EntryCount { get; set; }

        /// <summary>获取或设置时间到样本映射信息集合</summary>
        public List<TimeToSampleInfo> TimeToSampleInfos { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);

            WriterFullBoxToBuffer(ref writer);

            if (TimeToSampleInfos != null && TimeToSampleInfos.Count > 0)
            {
                writer.WriteUInt32((UInt32)TimeToSampleInfos.Count);

                foreach (var item in TimeToSampleInfos)
                {
                    writer.WriteUInt32(item.SampleCount);
                    writer.WriteUInt32(item.SampleDelta);
                }
            }
            else
            {
                writer.WriteUInt32(0);
            }

            End(ref writer);
        }

        /// <summary>时间到样本映射信息</summary>
        public class TimeToSampleInfo
        {
            /// <summary>获取或设置样本数量</summary>
            public UInt32 SampleCount { get; set; }

            /// <summary>获取或设置样本时间增量</summary>
            public UInt32 SampleDelta { get; set; }
        }
    }
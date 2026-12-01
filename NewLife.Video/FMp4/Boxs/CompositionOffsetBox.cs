using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>ctts</summary>
    public class CompositionOffsetBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>ctts</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public CompositionOffsetBox(Byte version = 0, UInt32 flags = 0) : base("ctts", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt32 EntryCount { get; set; }

        /// <summary>获取或设置合成偏移信息集合</summary>
        public List<CompositionOffsetInfo> CompositionOffsetInfos { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (CompositionOffsetInfos != null && CompositionOffsetInfos.Count > 0)
            {
                writer.WriteUInt32((UInt32)CompositionOffsetInfos.Count);
                foreach (var item in CompositionOffsetInfos)
                {
                    if (Version == 0)
                    {
                        writer.WriteUInt32(item.SampleCount);
                        writer.WriteUInt32(item.SampleOffset);
                    }
                    else
                    {
                        writer.WriteUInt32(item.SampleCount);
                        writer.WriteInt32(item.SignedSampleOffset);
                    }
                }
            }
            else
            {
                writer.WriteUInt32(0);
            }
            End(ref writer);
        }

        /// <summary>合成偏移信息</summary>
        public class CompositionOffsetInfo
        {
            /// <summary>获取或设置样本数量</summary>
            public UInt32 SampleCount { get; set; }

            /// <summary>获取或设置样本偏移</summary>
            public UInt32 SampleOffset { get; set; }

            /// <summary>
            /// version == 1
            /// </summary>
            public Int32 SignedSampleOffset { get; set; }
        }
    }
using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>stsc</summary>
    public class SampleToChunkBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>stsc</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public SampleToChunkBox(Byte version = 0, UInt32 flags = 0) : base("stsc", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt32 EntryCount { get; set; }

        /// <summary>获取或设置样本到块映射信息集合</summary>
        public List<SampleToChunkInfo> SampleToChunkInfos { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);

            if (SampleToChunkInfos != null && SampleToChunkInfos.Count > 0)
            {
                writer.WriteUInt32((UInt32)SampleToChunkInfos.Count);
                foreach (var item in SampleToChunkInfos)
                {
                    writer.WriteUInt32(item.FirstChunk);
                    writer.WriteUInt32(item.SamplesPerChunk);
                    writer.WriteUInt32(item.SampleDescriptionIindex);
                }
            }
            else
            {
                writer.WriteUInt32(0);
            }

            End(ref writer);
        }

        /// <summary>样本到块映射信息</summary>
        public class SampleToChunkInfo
        {
            /// <summary>获取或设置首个块序号</summary>
            public UInt32 FirstChunk { get; set; }

            /// <summary>获取或设置每块样本数</summary>
            public UInt32 SamplesPerChunk { get; set; }

            /// <summary>获取或设置样本描述索引</summary>
            public UInt32 SampleDescriptionIindex { get; set; }
        }
    }
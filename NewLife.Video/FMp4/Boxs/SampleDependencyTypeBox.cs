using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>
    /// sdtp
    /// </summary>
    public class SampleDependencyTypeBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>
        /// sdtp
        /// </summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public SampleDependencyTypeBox(Byte version = 0, UInt32 flags = 0) : base("sdtp", version, flags)
        {
        }

        /// <summary>
        /// is taken from the sample_count in the Sample Size Box ('stsz') or Compact Sample Size Box(‘stz2’).
        /// </summary>
        public List<SampleDependencyType> SampleDependencyTypes { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (SampleDependencyTypes != null && SampleDependencyTypes.Count > 0)
            {
                foreach (var item in SampleDependencyTypes)
                {
                    writer.WriteByte((Byte)(item.IsLeading << 2 |
                        item.SampleDependsOn |
                        item.SampleIsDependedOn << 6 |
                        item.SampleHasRedundancy << 4 |
                        item.IsNonSync));
                }
            }
            End(ref writer);
        }

        /// <summary>样本依赖类型</summary>
        public class SampleDependencyType
        {
            /// <summary>是否前置样本</summary>
            public Byte IsLeading { get; set; }
            /// <summary>获取或设置样本依赖关系</summary>
            public Byte SampleDependsOn { get; set; }
            /// <summary>获取或设置样本被依赖关系</summary>
            public Byte SampleIsDependedOn { get; set; }
            /// <summary>获取或设置样本是否冗余</summary>
            public Byte SampleHasRedundancy { get; set; }
            //public byte DegradPrio { get; set; }
            /// <summary>是否非同步样本</summary>
            public Byte IsNonSync { get; set; }
            //public byte PaddingValue { get; set; }
        }
    }
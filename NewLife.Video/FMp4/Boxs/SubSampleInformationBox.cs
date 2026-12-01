using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>
    /// subs
    /// </summary>
    public class SubSampleInformationBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>
        /// subs
        /// </summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public SubSampleInformationBox(Byte version, UInt32 flags = 0) : base("subs", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt32 EntryCount { get; set; }

        /// <summary>获取或设置子样本信息集合</summary>
        public List<SubSampleInformation> SubSampleInformations { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            if (SubSampleInformations != null && SubSampleInformations.Count > 0)
            {
                foreach (var item in SubSampleInformations)
                {
                    writer.WriteUInt32(item.SampleDelta);
                    if (item.InnerSubSampleInformations != null && item.InnerSubSampleInformations.Count > 0)
                    {
                        writer.WriteUInt16((UInt16)item.InnerSubSampleInformations.Count);
                        foreach (var subItem in item.InnerSubSampleInformations)
                        {
                            if (Version == 1)
                            {
                                writer.WriteUInt32(subItem.SubsampleSize);
                            }
                            else
                            {
                                writer.WriteUInt16((UInt16)subItem.SubsampleSize);
                            }
                            writer.WriteByte(subItem.SubsamplePriority);
                            writer.WriteByte(subItem.Discardable);
                            writer.WriteUInt32(subItem.Reserved);
                        }
                    }
                    else
                    {
                        writer.WriteUInt16(0);
                    }
                }
            }
            else
            {
                writer.WriteUInt32((UInt32)SubSampleInformations.Count);
            }
        }

        /// <summary>子样本信息</summary>
        public class SubSampleInformation
        {
            /// <summary>获取或设置样本时间增量</summary>
            public UInt32 SampleDelta { get; set; }
            /// <summary>获取或设置子样本数量</summary>
            public UInt16 SubsampleCount { get; set; }

            /// <summary>获取或设置内部子样本信息集合</summary>
            public List<InnerSubSampleInformation> InnerSubSampleInformations { get; set; }

            /// <summary>内部子样本信息</summary>
            public class InnerSubSampleInformation
            {
                /// <summary>
                /// version == 1 uint32
                /// version != 1 uint16
                /// </summary>
                public UInt32 SubsampleSize { get; set; }

                /// <summary>获取或设置子样本优先级</summary>
                public Byte SubsamplePriority { get; set; }

                /// <summary>获取或设置是否可丢弃</summary>
                public Byte Discardable { get; set; }

                /// <summary>获取或设置保留字段</summary>
                public UInt32 Reserved { get; set; }
            }
        }
    }
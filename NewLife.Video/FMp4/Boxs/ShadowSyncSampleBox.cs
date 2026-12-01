using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>阴影同步样本 Box。定义非关键样本到同步样本的映射</summary>
    public class ShadowSyncSampleBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 ShadowSyncSampleBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public ShadowSyncSampleBox(Byte version, UInt32 flags) : base("stsh", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt32 EntryCount { get; set; }

        /// <summary>获取或设置影子同步样本信息集合</summary>
        public List<ShadowSyncSampleInfo> ShadowSyncSampleInfos { get; set; }

        /// <summary>影子同步样本信息</summary>
        public class ShadowSyncSampleInfo
        {
            /// <summary>获取或设置被遮蔽的样本编号</summary>
            public UInt32 ShadowedSampleNumber { get; set; }
            /// <summary>获取或设置同步样本编号</summary>
            public UInt32 SyncSampleNumber { get; set; }
        }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (ShadowSyncSampleInfos != null && ShadowSyncSampleInfos.Count > 0)
            {
                EntryCount = (UInt32)ShadowSyncSampleInfos.Count;
                writer.WriteUInt32(EntryCount);
                foreach (var info in ShadowSyncSampleInfos)
                {
                    writer.WriteUInt32(info.ShadowedSampleNumber);
                    writer.WriteUInt32(info.SyncSampleNumber);
                }
            }
            else writer.WriteUInt32(0);
            End(ref writer);
        }
    }
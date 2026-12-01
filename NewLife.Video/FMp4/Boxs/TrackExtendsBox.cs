using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>
    /// trex
    /// </summary>
    public class TrackExtendsBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>
        /// trex
        /// </summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public TrackExtendsBox(Byte version = 0, UInt32 flags = 0) : base("trex", version, flags)
        {
        }

        /// <summary>获取或设置轨道 ID</summary>
        public UInt32 TrackID { get; set; }
        /// <summary>获取或设置默认样本描述索引</summary>
        public UInt32 DefaultSampleDescriptionIndex { get; set; }
        /// <summary>获取或设置默认样本时长</summary>
        public UInt32 DefaultSampleDuration { get; set; }
        /// <summary>获取或设置默认样本大小</summary>
        public UInt32 DefaultSampleSize { get; set; }
        /// <summary>获取或设置默认样本标志</summary>
        public UInt32 DefaultSampleFlags { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt32(TrackID);
            writer.WriteUInt32(DefaultSampleDescriptionIndex);
            writer.WriteUInt32(DefaultSampleDuration);
            writer.WriteUInt32(DefaultSampleSize);
            writer.WriteUInt32(DefaultSampleFlags);
            End(ref writer);
        }
    }
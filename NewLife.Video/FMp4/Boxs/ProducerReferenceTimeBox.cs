using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>生产者参考时间 Box。记录媒体生产时间戳</summary>
    public class ProducerReferenceTimeBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 ProducerReferenceTimeBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public ProducerReferenceTimeBox(Byte version, UInt32 flags) : base("prft", version, flags) { }

        /// <summary>获取或设置引用轨道 ID</summary>
        public UInt16 ReferenceTrackID { get; set; }
        /// <summary>获取或设置 NTP 时间戳</summary>
        public UInt32 NtpTimestamp { get; set; }
        /// <summary>if (version==0)</summary>
        public UInt32 MediaTime { get; set; }
        /// <summary>获取或设置媒体时间（64 位）</summary>
        public UInt64 MediaTimeLagre { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt16(ReferenceTrackID);
            writer.WriteUInt32(NtpTimestamp);
            if (Version == 0)
                writer.WriteUInt32(MediaTime);
            else
                writer.WriteUInt64(MediaTimeLagre);
            End(ref writer);
        }
    }
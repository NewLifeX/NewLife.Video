using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>提示媒体头 Box。包含提示轨道的 PDU 大小和比特率信息</summary>
    public class HintMediaHeaderBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 HintMediaHeaderBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public HintMediaHeaderBox(Byte version = 0, UInt32 flags = 0) : base("hmhd", version, flags) { }

        /// <summary>获取或设置最大 PDU 大小</summary>
        public UInt16 MaxPDUSize { get; set; }
        /// <summary>获取或设置平均 PDU 大小</summary>
        public UInt16 AvgPDUSize { get; set; }
        /// <summary>获取或设置最大码率</summary>
        public UInt16 MaxBitRate { get; set; }
        /// <summary>获取或设置平均码率</summary>
        public UInt16 AvgBitRate { get; set; }
        /// <summary>获取或设置保留字段</summary>
        public UInt16 Reserved { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt16(MaxPDUSize);
            writer.WriteUInt16(AvgPDUSize);
            writer.WriteUInt16(MaxBitRate);
            writer.WriteUInt16(AvgBitRate);
            writer.WriteUInt16(Reserved);
            End(ref writer);
        }
    }
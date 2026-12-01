using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>音频媒体头 Box。包含音频轨道的平衡设置</summary>
    public class SoundMediaHeaderBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 SoundMediaHeaderBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public SoundMediaHeaderBox(Byte version = 0, UInt32 flags = 0) : base("smhd", version, flags) { }

        /// <summary>获取或设置声道平衡</summary>
        public UInt16 Balance { get; set; }

        /// <summary>获取或设置保留字段</summary>
        public UInt16 Reserved { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt16(Balance);
            writer.WriteUInt16(Reserved);
            End(ref writer);
        }
    }
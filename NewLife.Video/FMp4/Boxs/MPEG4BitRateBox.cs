using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>btrt</summary>
    public class MPEG4BitRateBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>btrt</summary>
        public MPEG4BitRateBox() : base("btrt") { }

        /// <summary>获取或设置缓冲区大小（DB）</summary>
        public UInt32 BufferSizeDB { get; set; }

        /// <summary>获取或设置最大码率</summary>
        public UInt32 MaxBitRate { get; set; }

        /// <summary>获取或设置平均码率</summary>
        public UInt32 AvgBitRate { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            writer.WriteUInt32(BufferSizeDB);
            writer.WriteUInt32(MaxBitRate);
            writer.WriteUInt32(AvgBitRate);
            End(ref writer);
        }
    }
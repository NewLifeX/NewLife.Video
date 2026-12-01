using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>pasp</summary>
    public class PixelAspectRatioBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>pasp</summary>
        public PixelAspectRatioBox() : base("pasp") { }

        /// <summary>获取或设置水平间距</summary>
        public UInt32 HSpacing { get; set; }

        /// <summary>获取或设置垂直间距</summary>
        public UInt32 VSpacing { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            writer.WriteUInt32(HSpacing);
            writer.WriteUInt32(VSpacing);
            End(ref writer);
        }
    }

using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>clap</summary>
    public class CleanApertureBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>
        /// clap
        /// </summary>
        public CleanApertureBox() : base("clap")
        {
        }

        /// <summary>获取或设置干净光圈宽度分子</summary>
        public UInt32 CleanApertureWidthN { get; set; }
        /// <summary>获取或设置干净光圈宽度分母</summary>
        public UInt32 CleanApertureWidthD { get; set; }
        /// <summary>获取或设置干净光圈高度分子</summary>
        public UInt32 CleanApertureHeightN { get; set; }
        /// <summary>获取或设置干净光圈高度分母</summary>
        public UInt32 CleanApertureHeightD { get; set; }
        /// <summary>获取或设置水平偏移分子</summary>
        public UInt32 HorizOffN { get; set; }
        /// <summary>获取或设置水平偏移分母</summary>
        public UInt32 HorizOffD { get; set; }
        /// <summary>获取或设置垂直偏移分子</summary>
        public UInt32 VertOffN { get; set; }
        /// <summary>获取或设置垂直偏移分母</summary>
        public UInt32 VertOffD { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            writer.WriteUInt32(CleanApertureWidthN);
            writer.WriteUInt32(CleanApertureWidthD);
            writer.WriteUInt32(CleanApertureHeightN);
            writer.WriteUInt32(CleanApertureHeightD);
            writer.WriteUInt32(HorizOffN);
            writer.WriteUInt32(HorizOffD);
            writer.WriteUInt32(VertOffN);
            writer.WriteUInt32(VertOffD);
            End(ref writer);
        }
    }
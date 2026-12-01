using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4.Samples;
    /// <summary>VisualSampleEntry</summary>
    public abstract class VisualSampleEntry : SampleEntry
    {
        /// <summary>VisualSampleEntry</summary>
        /// <param name="boxType"></param>
        public VisualSampleEntry(String boxType) : base(boxType) { }

        /// <summary>获取或设置预定义字段 1</summary>
        public UInt16 PreDefined1 { get; set; }

        /// <summary>获取或设置保留字段 1</summary>
        public UInt16 Reserved1 { get; set; }

        /// <summary>获取或设置预定义字段 2</summary>
        public UInt32[] PreDefined2 { get; set; } = new UInt32[3];

        /// <summary>获取或设置宽度</summary>
        public UInt16 Width { get; set; }

        /// <summary>获取或设置高度</summary>
        public UInt16 Height { get; set; }

        /// <summary>获取或设置水平分辨率</summary>
        public UInt32 HorizreSolution { get; set; } = 0x00480000;

        /// <summary>获取或设置垂直分辨率</summary>
        public UInt32 VertreSolution { get; set; } = 0x00480000;

        /// <summary>获取或设置保留字段 3</summary>
        public UInt32 Reserved3 { get; set; }

        /// <summary>获取或设置已接收帧数</summary>
        public UInt16 FrameCount { get; set; } = 1;
#if DEBUG
        public String CompressorName { get; set; }
#else
    /// <summary>获取或设置压缩器名称</summary>
    public String CompressorName { get; set; } = "NewLife.Video";
#endif
        /// <summary>获取或设置位深</summary>
        public UInt16 Depth { get; set; } = 0x0018;

        /// <summary>获取或设置预定义字段 3</summary>
        public UInt16 PreDefined3 { get; set; } = 0x1111;

        /// <summary>
        /// clap
        /// optional
        /// </summary>
        public CleanApertureBox Clap { get; set; }

        /// <summary>
        /// pasp
        /// optional
        /// </summary>
        public PixelAspectRatioBox Pasp { get; set; }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="writer"></param>
        protected void WriterVisualSampleEntryToBuffer(ref Fmp4MessagePackWriter writer)
        {
            writer.WriteUInt16(PreDefined1);
            writer.WriteUInt16(Reserved1);
            foreach (var item in PreDefined2)
            {
                writer.WriteUInt32(item);
            }
            writer.WriteUInt16(Width);
            writer.WriteUInt16(Height);
            writer.WriteUInt32(HorizreSolution);
            writer.WriteUInt32(VertreSolution);
            writer.WriteUInt32(Reserved3);
            writer.WriteUInt16(FrameCount);
            if (String.IsNullOrEmpty(CompressorName))
            {
                //CompressorNameLength
                writer.WriteByte(0);
                writer.WriteArray(new Byte[31]);
            }
            else
            {
                //CompressorNameLength
                writer.WriteByte((Byte)CompressorName.Length);
                writer.WriteUTF8(CompressorName.PadRight(31, '\0'));
            }
            writer.WriteUInt16(Depth);
            writer.WriteUInt16(PreDefined3);
        }
    }
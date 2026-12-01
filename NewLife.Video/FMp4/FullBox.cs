using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>完整盒（带版本与标志）</summary>
    public abstract class FullBox : Mp4Box
    {
        /// <summary>初始化 FullBox 实例</summary>
        /// <param name="boxType">参数 boxType</param>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public FullBox(String boxType, Byte version, UInt32 flags) : base(boxType)
        {
            Version = version;
            Flags = flags;
        }

        /// <summary>unsigned int(8)</summary>
        public Byte Version { get; set; }

        /// <summary>bit(24)</summary>
        public UInt32 Flags { get; set; }

        /// <summary>条目数</summary>
        /// <param name="writer"></param>
        protected void WriterFullBoxToBuffer(ref Fmp4MessagePackWriter writer)
        {
            writer.WriteByte(Version);
            writer.WriteUInt24(Flags);
        }
    }
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>数据入口 URL 盒</summary>
    public class DataEntryUrlBox : DataEntryBox
    {
        /// <summary>初始化 DataEntryUrlBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public DataEntryUrlBox(Byte version, UInt32 flags) : base("url ", version, flags) { }

        /// <summary>初始化 DataEntryUrlBox 实例</summary>
        /// <param name="flags">标志位</param>
        public DataEntryUrlBox(UInt32 flags) : this(0, flags) { }

        /// <summary>获取或设置位置</summary>
        public String Location { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public override void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (!String.IsNullOrEmpty(Location))
            {
                writer.WriteUTF8(Location);
            }
            End(ref writer);
        }
    }

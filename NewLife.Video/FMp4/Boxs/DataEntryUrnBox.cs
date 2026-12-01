using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>条目数</summary>
    public class DataEntryUrnBox : DataEntryBox
    {
        /// <summary>初始化 DataEntryUrnBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public DataEntryUrnBox(Byte version, UInt32 flags) : base("urn ", version, flags) { }

        /// <summary>初始化 DataEntryUrnBox 实例</summary>
        /// <param name="flags">标志位</param>
        public DataEntryUrnBox(UInt32 flags) : this(0, flags) { }

        /// <summary>获取或设置名称</summary>
        public String Name { get; set; }

        /// <summary>获取或设置位置</summary>
        public String Location { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public override void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            if (!String.IsNullOrEmpty(Name))
            {
                writer.WriteUTF8(Name);
            }
            if (!String.IsNullOrEmpty(Location))
            {
                writer.WriteUTF8(Location);
            }
            End(ref writer);
        }
    }
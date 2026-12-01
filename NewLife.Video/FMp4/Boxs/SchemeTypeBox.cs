using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>方案类型 Box。标识保护方案的类型和版本</summary>
    public class SchemeTypeBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 SchemeTypeBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public SchemeTypeBox(Byte version, UInt32 flags) : base("schm", version, flags) { }

        /// <summary>初始化 SchemeTypeBox 实例</summary>
        /// <param name="flags">标志位</param>
        public SchemeTypeBox(UInt32 flags) : this(0, flags) { }

        /// <summary>获取或设置方案类型</summary>
        public UInt32 SchemeType { get; set; }

        /// <summary>获取或设置方案版本</summary>
        public UInt32 SchemeVersion { get; set; }

        /// <summary>方案 URI。仅当 flags 的最低位为 1 时存在，UTF-8 编码</summary>
        public String SchemeUri { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt32(SchemeType);
            writer.WriteUInt32(SchemeVersion);
            if ((Flags & 0x000001) != 0 && !String.IsNullOrEmpty(SchemeUri))
                writer.WriteUTF8(SchemeUri);
            End(ref writer);
        }
    }
using NewLife.Video.FMp4.Enums;
using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>hdlr</summary>
    public class HandlerBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>hdlr</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public HandlerBox(Byte version = 0, UInt32 flags = 0) : base("hdlr", version, flags) { }

        /// <summary>获取或设置预定义字段</summary>
        public UInt32 PreDefined { get; set; }

        /// <summary>获取或设置处理器类型</summary>
        public HandlerType HandlerType { get; set; }

        /// <summary>获取或设置保留字段</summary>
        public UInt32[] Reserved { get; set; } = new UInt32[3];

        /// <summary>获取或设置名称</summary>
        public String Name { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt32(PreDefined);
            if (HandlerType == HandlerType.none)
            {
                writer.WriteASCII("null");
            }
            else
            {
                writer.WriteASCII(HandlerType.ToString());
            }
            foreach (var r in Reserved)
            {
                writer.WriteUInt32(r);
            }
            if (!String.IsNullOrEmpty(Name))
            {
                writer.WriteUTF8(Name);
                writer.WriteUTF8("\0");
            }
            else
            {
                writer.WriteUTF8("\0");
            }
            End(ref writer);
        }
    }

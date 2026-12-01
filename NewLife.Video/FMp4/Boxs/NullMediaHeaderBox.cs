using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>空媒体头 Box。用于无明确媒体类型的轨道</summary>
    public class NullMediaHeaderBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 NullMediaHeaderBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public NullMediaHeaderBox(Byte version = 0, UInt32 flags = 0) : base("nmhd", version, flags) { }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            End(ref writer);
        }
    }

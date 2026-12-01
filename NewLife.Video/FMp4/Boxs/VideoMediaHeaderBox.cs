using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>vmhd</summary>
    public class VideoMediaHeaderBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>vmhd</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public VideoMediaHeaderBox(Byte version = 0, UInt32 flags = 1) : base("vmhd", version, flags) { }

        /// <summary>获取或设置图形模式</summary>
        public UInt16 GraphicsMode { get; set; }
        /// <summary>获取或设置红色分量</summary>
        public UInt16 Red { get; set; }
        /// <summary>获取或设置绿色分量</summary>
        public UInt16 Green { get; set; }
        /// <summary>获取或设置蓝色分量</summary>
        public UInt16 Blue { get; set; }
        /// <summary>获取操作颜色</summary>
        public UInt16[] OpColor => new UInt16[] { Red, Green, Blue };

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt16(GraphicsMode);

            foreach (var item in OpColor)
            {
                writer.WriteUInt16(item);
            }

            End(ref writer);
        }
    }
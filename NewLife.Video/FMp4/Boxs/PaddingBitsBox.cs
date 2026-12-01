using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>填充位 Box。记录每个样本的填充位信息</summary>
    public class PaddingBitsBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 PaddingBitsBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public PaddingBitsBox(Byte version = 0, UInt32 flags = 0) : base("padb", version, flags) { }

        /// <summary>获取或设置样本数量</summary>
        public UInt32 SampleCount { get; set; }
        /// <summary>获取或设置填充位信息集合</summary>
        public List<PaddingBitsInfo> PaddingBitsInfos { get; set; }

        /// <summary>填充位信息</summary>
        public class PaddingBitsInfo
        {
            /// <summary>获取或设置保留字段 1</summary>
            public Boolean Reserved1 { get; set; }
            /// <summary>获取或设置填充字节 1</summary>
            public Byte Pad1 { get; set; }
            /// <summary>获取或设置保留字段 2</summary>
            public Boolean Reserved2 { get; set; }
            /// <summary>获取或设置填充字节 2</summary>
            public Byte Pad2 { get; set; }
        }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (PaddingBitsInfos != null && PaddingBitsInfos.Count > 0)
            {
                SampleCount = (UInt32)PaddingBitsInfos.Count;
                writer.WriteUInt32(SampleCount);
                foreach (var info in PaddingBitsInfos)
                {
                    var b1 = (Byte)((info.Reserved1 ? 1 : 0) << 7 | (info.Pad1 & 0x7F));
                    var b2 = (Byte)((info.Reserved2 ? 1 : 0) << 7 | (info.Pad2 & 0x7F));
                    writer.WriteByte(b1);
                    writer.WriteByte(b2);
                }
            }
            else writer.WriteUInt32(0);
            End(ref writer);
        }
    }

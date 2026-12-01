using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>FEC 储备 Box。包含前向纠错编码的储备信息</summary>
    public class FECReservoirBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 FECReservoirBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public FECReservoirBox(Byte version = 0, UInt32 flags = 0) : base("fecr", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt16 EntryCount { get; set; }
        /// <summary>获取或设置 FEC 储池信息集合</summary>
        public List<FECReservoirInfo> FECReservoirInfos { get; set; }

        /// <summary>FEC 储池信息</summary>
        public class FECReservoirInfo
        {
            /// <summary>获取或设置条目 ID</summary>
            public UInt16 ItemID { get; set; }
            /// <summary>获取或设置符号数量</summary>
            public UInt32 SymbolCount { get; set; }
        }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (FECReservoirInfos != null && FECReservoirInfos.Count > 0)
            {
                EntryCount = (UInt16)FECReservoirInfos.Count;
                writer.WriteUInt16(EntryCount);
                foreach (var info in FECReservoirInfos)
                {
                    writer.WriteUInt16(info.ItemID);
                    writer.WriteUInt32(info.SymbolCount);
                }
            }
            else writer.WriteUInt16(0);
            End(ref writer);
        }
    }

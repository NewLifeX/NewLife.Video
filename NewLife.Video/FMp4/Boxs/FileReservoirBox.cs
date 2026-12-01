using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>文件储备 Box。包含文件储备信息</summary>
    public class FileReservoirBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 FileReservoirBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public FileReservoirBox(Byte version = 0, UInt32 flags = 0) : base("fire", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt16 EntryCount { get; set; }
        /// <summary>获取或设置文件储池信息集合</summary>
        public List<FileReservoirInfo> FileReservoirInfos { get; set; }

        /// <summary>文件储池信息</summary>
        public class FileReservoirInfo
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
            if (FileReservoirInfos != null && FileReservoirInfos.Count > 0)
            {
                EntryCount = (UInt16)FileReservoirInfos.Count;
                writer.WriteUInt16(EntryCount);
                foreach (var info in FileReservoirInfos)
                {
                    writer.WriteUInt16(info.ItemID);
                    writer.WriteUInt32(info.SymbolCount);
                }
            }
            else writer.WriteUInt16(0);
            End(ref writer);
        }
    }

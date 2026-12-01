using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>文件分区 Box。描述文件的分区信息</summary>
    public class FilePartitionBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 FilePartitionBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public FilePartitionBox(Byte version = 0, UInt32 flags = 0) : base("fpar", version, flags) { }

        /// <summary>获取或设置条目 ID</summary>
        public UInt16 ItemID { get; set; }
        /// <summary>获取或设置数据包载荷大小</summary>
        public UInt16 PacketPayloadSize { get; set; }
        /// <summary>获取或设置保留字段</summary>
        public Byte Reserved { get; set; }
        /// <summary>获取或设置 FEC 编码 ID</summary>
        public Byte FECEncodingID { get; set; }
        /// <summary>获取或设置 FEC 实例 ID</summary>
        public UInt16 FECInstanceID { get; set; }
        /// <summary>获取或设置最大源块长度</summary>
        public UInt16 MaxSourceBlockLength { get; set; }
        /// <summary>获取或设置编码符号长度</summary>
        public UInt16 EncodingSymbolLength { get; set; }
        /// <summary>获取或设置最大编码符号数量</summary>
        public UInt16 MaxNumberOfEncodingSymbols { get; set; }
        /// <summary>获取或设置方案特定信息</summary>
        public String SchemeSpecificInfo { get; set; }
        /// <summary>获取或设置条目数量</summary>
        public UInt16 EntryCount { get; set; }
        /// <summary>获取或设置文件分区信息集合</summary>
        public List<FilePartitionInfo> FilePartitionInfos { get; set; }

        /// <summary>文件分区信息</summary>
        public class FilePartitionInfo
        {
            /// <summary>获取或设置块数量</summary>
            public UInt16 BlockCount { get; set; }
            /// <summary>获取或设置块大小</summary>
            public UInt16 BlockSize { get; set; }
        }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt16(ItemID);
            writer.WriteUInt16(PacketPayloadSize);
            writer.WriteByte(Reserved);
            writer.WriteByte(FECEncodingID);
            writer.WriteUInt16(FECInstanceID);
            writer.WriteUInt16(MaxSourceBlockLength);
            writer.WriteUInt16(EncodingSymbolLength);
            writer.WriteUInt16(MaxNumberOfEncodingSymbols);
            if (!String.IsNullOrEmpty(SchemeSpecificInfo)) writer.WriteUTF8(SchemeSpecificInfo);
            writer.WriteByte(0);
            if (FilePartitionInfos != null && FilePartitionInfos.Count > 0)
            {
                EntryCount = (UInt16)FilePartitionInfos.Count;
                writer.WriteUInt16(EntryCount);
                foreach (var info in FilePartitionInfos)
                {
                    writer.WriteUInt16(info.BlockCount);
                    writer.WriteUInt16(info.BlockSize);
                }
            }
            else writer.WriteUInt16(0);
            End(ref writer);
        }
    }

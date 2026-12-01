using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>样本辅助信息偏移 Box。定义辅助信息的偏移位置</summary>
    public class SampleAuxiliaryInformationOffsetsBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 SampleAuxiliaryInformationOffsetsBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public SampleAuxiliaryInformationOffsetsBox(Byte version, UInt32 flags) : base("saio", version, flags) { }

        /// <summary>获取或设置辅助信息类型</summary>
        public UInt32 AuxInfoType { get; set; }
        /// <summary>获取或设置辅助信息类型参数</summary>
        public UInt32 AuxInfoTypeParameter { get; set; }
        /// <summary>获取或设置条目数量</summary>
        public UInt32 EntryCount { get; set; }
        /// <summary>获取或设置偏移量</summary>
        public UInt32[] Offset { get; set; }
        /// <summary>获取或设置64 位偏移量</summary>
        public UInt64[] OffsetLarge { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if ((Flags & 1) != 0)
            {
                writer.WriteUInt32(AuxInfoType);
                writer.WriteUInt32(AuxInfoTypeParameter);
            }
            if (Offset != null)
            {
                EntryCount = (UInt32)Offset.Length;
                writer.WriteUInt32(EntryCount);
                if (Version == 0)
                {
                    foreach (var o in Offset) writer.WriteUInt32(o);
                }
                else
                {
                    foreach (var o in OffsetLarge) writer.WriteUInt64(o);
                }
            }
            else writer.WriteUInt32(0);
            End(ref writer);
        }
    }
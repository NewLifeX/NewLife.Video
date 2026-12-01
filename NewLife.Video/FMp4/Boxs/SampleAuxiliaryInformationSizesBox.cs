using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>样本辅助信息大小 Box。定义每个样本的辅助信息大小</summary>
    public class SampleAuxiliaryInformationSizesBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 SampleAuxiliaryInformationSizesBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public SampleAuxiliaryInformationSizesBox(Byte version = 0, UInt32 flags = 0) : base("saiz", version, flags) { }

        /// <summary>获取或设置辅助信息类型</summary>
        public UInt32 AuxInfoType { get; set; }
        /// <summary>获取或设置辅助信息类型参数</summary>
        public UInt32 AuxInfoTypeParameter { get; set; }
        /// <summary>获取或设置默认样本信息大小</summary>
        public Byte DefaultSampleInfoSize { get; set; }
        /// <summary>获取或设置样本数量</summary>
        public UInt32 SampleCount { get; set; }
        /// <summary>获取或设置样本信息大小</summary>
        public Byte[] SampleInfoSize { get; set; }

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
            writer.WriteByte(DefaultSampleInfoSize);
            if (DefaultSampleInfoSize == 0 && SampleInfoSize != null)
            {
                SampleCount = (UInt32)SampleInfoSize.Length;
                writer.WriteUInt32(SampleCount);
                writer.WriteArray(SampleInfoSize);
            }
            else
            {
                writer.WriteUInt32(SampleCount);
            }
            End(ref writer);
        }
    }

using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>原始格式 Box。标识受保护数据的原始编码格式</summary>
    public class OriginalFormatBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 OriginalFormatBox 实例</summary>
        /// <param name="codingname">编码名称</param>
        public OriginalFormatBox(String codingname) : base("frma") => DataFormat = codingname;

        /// <summary>获取或设置数据格式</summary>
        public String DataFormat { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            writer.WriteASCII(DataFormat);
            End(ref writer);
        }
    }
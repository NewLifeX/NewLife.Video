using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>受限方案信息 Box。包含受限方案信息的容器</summary>
    public class RestrictedSchemeInfoBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 RestrictedSchemeInfoBox 实例</summary>
        /// <param name="fmt">参数 fmt</param>
        public RestrictedSchemeInfoBox(String fmt) : base("rinf") => OriginalFormatBox = new OriginalFormatBox(fmt);

        /// <summary>获取或设置原始格式盒</summary>
        public OriginalFormatBox OriginalFormatBox { get; set; }
        /// <summary>获取或设置方案类型盒</summary>
        public SchemeTypeBox SchemeTypeBox { get; set; }
        /// <summary>获取或设置方案信息盒</summary>
        public SchemeInformationBox SchemeInformationBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            OriginalFormatBox?.ToBuffer(ref writer);
            SchemeTypeBox?.ToBuffer(ref writer);
            SchemeInformationBox?.ToBuffer(ref writer);
            End(ref writer);
        }
    }
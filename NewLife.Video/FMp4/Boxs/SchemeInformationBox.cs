using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>方案信息 Box。包含特定方案数据的容器</summary>
    public class SchemeInformationBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 SchemeInformationBox 实例</summary>
        public SchemeInformationBox() : base("schi") { }

        /// <summary>获取或设置方案特定数据</summary>
        public List<Mp4Box> SchemeSpecificData { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            End(ref writer);
        }
    }
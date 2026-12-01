using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>子轨道定义 Box。包含子轨道具体信息的容器</summary>
    public class SubTrackDefinitionBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 SubTrackDefinitionBox 实例</summary>
        public SubTrackDefinitionBox() : base("strd") { }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            End(ref writer);
        }
    }
using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>轨道引用 Box。包含轨道间引用关系的容器</summary>
    public class TrackReferenceBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 TrackReferenceBox 实例</summary>
        public TrackReferenceBox() : base("tref") { }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            End(ref writer);
        }
    }
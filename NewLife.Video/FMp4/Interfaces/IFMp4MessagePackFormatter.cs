using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4.Interfaces;
    /// <summary>fMP4 Box 序列化接口</summary>
    public interface IFmp4MessagePackFormatter
    {
        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        void ToBuffer(ref Fmp4MessagePackWriter writer);
    }

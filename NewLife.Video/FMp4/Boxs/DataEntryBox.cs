using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>数据入口盒</summary>
    public abstract class DataEntryBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 DataEntryBox 实例</summary>
        /// <param name="boxType">参数 boxType</param>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public DataEntryBox(String boxType, Byte version, UInt32 flags) : base(boxType, version, flags) { }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public abstract void ToBuffer(ref Fmp4MessagePackWriter writer);
    }
using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>元数据 Box。包含媒体元数据的容器</summary>
    public class MetaBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 MetaBox 实例</summary>
        /// <param name="handlerType">参数 handlerType</param>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public MetaBox(String handlerType, Byte version = 0, UInt32 flags = 0) : base("meta", version, flags) => HandlerType = handlerType;

        /// <summary>获取或设置处理器类型</summary>
        public String HandlerType { get; set; }
        /// <summary>获取或设置处理器</summary>
        public HandlerBox TheHandler { get; set; }
        /// <summary>获取或设置文件位置集合</summary>
        public DataInformationBox FileLocations { get; set; }
        /// <summary>获取或设置条目位置集合</summary>
        public ItemLocationBox ItemLLocations { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            End(ref writer);
        }
    }
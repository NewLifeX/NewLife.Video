using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>轨道选择 Box。定义轨道切换组和选择属性</summary>
    public class TrackSelectionBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 TrackSelectionBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public TrackSelectionBox(Byte version = 0, UInt32 flags = 0) : base("tsel", version, flags) { }

        /// <summary>获取或设置切换分组</summary>
        public UInt32 SwitchGroup { get; set; }

        /// <summary>获取或设置属性列表</summary>
        public List<UInt32> AttributeList { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt32(SwitchGroup);
            if (AttributeList != null)
                foreach (var attr in AttributeList) writer.WriteUInt32(attr);
            End(ref writer);
        }
    }
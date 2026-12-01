using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>轨道组类型 Box。标识轨道所属的分组</summary>
    public class TrackGroupTypeBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 TrackGroupTypeBox 实例</summary>
        /// <param name="boxType">参数 boxType</param>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public TrackGroupTypeBox(String boxType, Byte version = 0, UInt32 flags = 0) : base(boxType, version, flags) { }

        /// <summary>获取或设置轨道分组 ID</summary>
        public UInt32 TrackGroupId { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt32(TrackGroupId);
            End(ref writer);
        }
    }
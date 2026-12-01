using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>轨道引用类型 Box。包含引用轨道 ID 列表</summary>
    public class TrackReferenceTypeBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 TrackReferenceTypeBox 实例</summary>
        /// <param name="referenceType">参数 referenceType</param>
        public TrackReferenceTypeBox(String referenceType) : base(referenceType) { }

        /// <summary>获取或设置轨道 ID 集合</summary>
        public List<UInt32> TrackIDs { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            if (TrackIDs != null)
            {
                foreach (var id in TrackIDs) writer.WriteUInt32(id);
            }
            End(ref writer);
        }
    }
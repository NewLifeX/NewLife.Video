using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>子轨道信息 Box。描述子轨道的属性和切换组</summary>
    public class SubTrackInformationBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 SubTrackInformationBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public SubTrackInformationBox(Byte version = 0, UInt32 flags = 0) : base("stri", version, flags) { }

        /// <summary>获取或设置切换分组</summary>
        public UInt16 SwitchGroup { get; set; }
        /// <summary>获取或设置备用分组</summary>
        public UInt16 AlternateGroup { get; set; }
        /// <summary>获取或设置子轨道 ID</summary>
        public UInt32 SubTrackID { get; set; }
        /// <summary>获取或设置属性列表</summary>
        public List<UInt32> AttributeList { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt16(SwitchGroup);
            writer.WriteUInt16(AlternateGroup);
            writer.WriteUInt32(SubTrackID);
            if (AttributeList != null)
                foreach (var attr in AttributeList) writer.WriteUInt32(attr);
            End(ref writer);
        }
    }
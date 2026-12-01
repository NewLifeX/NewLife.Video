using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>FD 会话组 Box。描述文件分发会话组</summary>
    public class FDSessionGroupBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 FDSessionGroupBox 实例</summary>
        public FDSessionGroupBox() : base("segr") { }

        /// <summary>获取或设置会话分组数量</summary>
        public UInt16 NumSessionGroups { get; set; }

        /// <summary>FD 会话分组信息</summary>
        public class FDSessionGroupInfo
        {
            /// <summary>获取或设置条目数量</summary>
            public Byte EntryCount { get; set; }
            /// <summary>获取或设置分组 ID 集合</summary>
            public List<UInt32> GroupIDs { get; set; }
            /// <summary>获取或设置会话分组中的通道数量</summary>
            public UInt16 NumChannelsInSessionGroup { get; set; }
            /// <summary>获取或设置提示轨道 ID</summary>
            public List<UInt32> HintTrackId { get; set; }
        }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            End(ref writer);
        }
    }

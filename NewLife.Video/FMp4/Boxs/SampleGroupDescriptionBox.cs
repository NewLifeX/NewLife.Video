using NewLife.Video.FMp4.Samples;

namespace NewLife.Video.FMp4;
    /// <summary>条目数</summary>
    public class SampleGroupDescriptionBox : FullBox
    {
        /// <summary>初始化 SampleGroupDescriptionBox 实例</summary>
        /// <param name="handlerType">参数 handlerType</param>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public SampleGroupDescriptionBox(String handlerType, Byte version, UInt32 flags = 0) : base("sgpd", version, flags) => HandlerType = handlerType;

        /// <summary>获取或设置处理器类型</summary>
        public String HandlerType { get; set; }

        /// <summary>
        /// if (version==1)
        /// </summary>
        public UInt32 DefaultLength { get; set; }

        /// <summary>获取或设置条目数量</summary>
        public UInt32 EntryCount { get; set; }

        /// <summary>获取或设置样本分组描述集合</summary>
        public List<SampleGroupDescription> SampleGroupDescriptions { get; set; }

        /// <summary>样本分组描述</summary>
        public class SampleGroupDescription
        {
            /// <summary>获取或设置描述长度</summary>
            public UInt32 DescriptionLength { get; set; }

            /// <summary>获取或设置样本分组描述条目</summary>
            public SampleGroupDescriptionEntry SampleGroupDescriptionEntry { get; set; }
        }
    }
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4.Samples;
    /// <summary>条目数</summary>
    public abstract class AudioSampleEntry : SampleEntry
    {
        /// <summary>初始化 AudioSampleEntry 实例</summary>
        /// <param name="codingname">编码名称</param>
        public AudioSampleEntry(String codingname) : base(codingname) { }

        /// <summary>获取或设置保留字段 1</summary>
        public UInt32[] Reserved1 { get; set; } = new UInt32[2];

        /// <summary>获取或设置声道数</summary>
        public UInt16 ChannelCount { get; set; } = 2;

        /// <summary>获取或设置样本大小</summary>
        public UInt16 SampleSize { get; set; } = 16;

        /// <summary>获取或设置预定义字段</summary>
        public UInt16 PreDefined { get; set; } = 0;

        /// <summary>获取或设置保留字段 2</summary>
        public UInt16 Reserved2 { get; set; } = 0;

        /// <summary>媒体采样率左移 16 位的值</summary>
        public UInt32 SampleRate { get; set; }

        /// <summary>写入音频样本描述</summary>
        /// <param name="writer">目标写入器</param>
        protected void WriterAudioSampleEntryToBuffer(ref Fmp4MessagePackWriter writer)
        {
            foreach (var item in Reserved1)
            {
                writer.WriteUInt32(item);
            }

            writer.WriteUInt16(ChannelCount);
            writer.WriteUInt16(SampleSize);
            writer.WriteUInt16(PreDefined);
            writer.WriteUInt16(Reserved2);
            writer.WriteUInt32(SampleRate << 16);
        }
    }
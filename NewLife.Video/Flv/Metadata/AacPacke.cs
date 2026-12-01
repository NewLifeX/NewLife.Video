using NewLife.Video.Flv.Enums;

namespace NewLife.Video.Flv.Metadata;
    /// <summary>AAC 音频包</summary>
    public class AacPacke
    {
        /// <summary>初始化 AacPacke 实例</summary>
        /// <param name="packetType">参数 packetType</param>
        /// <param name="data">十六进制字符串</param>
        public AacPacke(AACPacketType packetType, Byte[] data = null)
        {
            AACPacketType = packetType;
            if (packetType == AACPacketType.AudioSpecificConfig)
            {
                Data.Add(0);
                Data.AddRange(new AudioSpecificConfig().ToArray());
            }
            else
            {
                Data.Add(1);
                Data.AddRange(data ?? throw new ArgumentNullException(nameof(data)));
            }
        }
        /// <summary>获取或设置 AAC 包类型</summary>
        public AACPacketType AACPacketType { get; private set; }

        private List<Byte> Data { get; set; } = new List<Byte>();

        /// <summary>元数据</summary>
        public Byte[] RawData => Data.ToArray();
    }

using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>渐进式下载信息 Box。包含下载速率和初始延迟信息</summary>
    public class ProgressiveDownloadInfoBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 ProgressiveDownloadInfoBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public ProgressiveDownloadInfoBox(Byte version = 0, UInt32 flags = 0) : base("pdin", version, flags) { }

        /// <summary>获取或设置渐进式下载信息集合</summary>
        public List<ProgressiveDownloadInfo> ProgressiveDownloadInfos { get; set; }

        /// <summary>渐进式下载信息</summary>
        public class ProgressiveDownloadInfo
        {
            /// <summary>获取或设置速率</summary>
            public UInt16 Rate { get; set; }
            /// <summary>获取或设置初始延迟</summary>
            public UInt16 InitialDelay { get; set; }
        }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (ProgressiveDownloadInfos != null)
            {
                foreach (var info in ProgressiveDownloadInfos)
                {
                    writer.WriteUInt16(info.Rate);
                    writer.WriteUInt16(info.InitialDelay);
                }
            }
            End(ref writer);
        }
    }
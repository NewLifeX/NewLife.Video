using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>uriI</summary>
    public class URIInitBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>uriI</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public URIInitBox(Byte version = 0, UInt32 flags = 0) : base("uriI", version, flags) { }

        /// <summary>获取或设置 URI 初始化数据</summary>
        public Byte[] UriInitializationData { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);

            WriterFullBoxToBuffer(ref writer);
            if (UriInitializationData != null && UriInitializationData.Length > 0)
            {
                foreach (var item in UriInitializationData)
                {
                    writer.WriteByte(item);
                }
            }

            End(ref writer);
        }
    }
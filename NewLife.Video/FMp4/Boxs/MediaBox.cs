using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>
    /// mdia
    /// </summary>
    public class MediaBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>
        /// mdia
        /// </summary>
        public MediaBox() : base("mdia")
        {
        }

        /// <summary>
        /// mdhd
        /// </summary>
        public MediaHeaderBox MediaHeaderBox { get; set; }

        /// <summary>
        /// hdlr
        /// </summary>
        public HandlerBox HandlerBox { get; set; }

        /// <summary>
        /// minf
        /// </summary>
        public MediaInformationBox MediaInformationBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            MediaHeaderBox.ToBuffer(ref writer);
            HandlerBox.ToBuffer(ref writer);
            MediaInformationBox.ToBuffer(ref writer);
            End(ref writer);
        }
    }

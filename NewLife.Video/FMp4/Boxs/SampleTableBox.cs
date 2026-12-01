using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>stbl</summary>
    public class SampleTableBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>stbl</summary>
        public SampleTableBox() : base("stbl") { }

        /// <summary>stsd</summary>
        public SampleDescriptionBox SampleDescriptionBox { get; set; }

        /// <summary>stts</summary>
        public TimeToSampleBox TimeToSampleBox { get; set; }

        /// <summary>stss</summary>
        public SyncSampleBox SyncSampleBox { get; set; }

        /// <summary>ctts</summary>
        public CompositionOffsetBox CompositionOffsetBox { get; set; }

        /// <summary>stsz</summary>
        public SampleSizeBox SampleSizeBox { get; set; }

        /// <summary>stsc</summary>
        public SampleToChunkBox SampleToChunkBox { get; set; }

        /// <summary>stco</summary>
        public ChunkOffsetBox ChunkOffsetBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);

            SampleDescriptionBox.ToBuffer(ref writer);
            TimeToSampleBox.ToBuffer(ref writer);
            SampleToChunkBox.ToBuffer(ref writer);
            ChunkOffsetBox.ToBuffer(ref writer);

            SyncSampleBox?.ToBuffer(ref writer);
            CompositionOffsetBox?.ToBuffer(ref writer);
            SampleSizeBox?.ToBuffer(ref writer);

            End(ref writer);
        }
    }

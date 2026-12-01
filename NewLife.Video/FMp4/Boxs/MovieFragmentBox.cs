using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>moof</summary>
    public class MovieFragmentBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>moof</summary>
        public MovieFragmentBox() : base("moof") { }

        /// <summary>mfhd</summary>
        public MovieFragmentHeaderBox MovieFragmentHeaderBox { get; set; }

        /// <summary>traf</summary>
        public TrackFragmentBox TrackFragmentBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            if (MovieFragmentHeaderBox != null)
            {
                MovieFragmentHeaderBox.ToBuffer(ref writer);
            }
            if (TrackFragmentBox != null)
            {
                TrackFragmentBox.ToBuffer(ref writer);
            }
            End(ref writer);
            var moofOffsetPosition = writer.GetMoofOffsetPosition();
            if (moofOffsetPosition > 0)
            {
                writer.WriteUInt64Return((UInt64)writer.GetCurrentPosition(), moofOffsetPosition);
            }
            writer.ClearMoofOffsetPosition();
            var trunOffsetPosition = writer.GetTrunOffsetPosition();
            if (trunOffsetPosition > 0)
            {
                writer.WriteInt32Return(writer.GetCurrentPosition() - SizePosition + 8, trunOffsetPosition);
                writer.ClearTrunOffsetPosition();
            }
        }
    }

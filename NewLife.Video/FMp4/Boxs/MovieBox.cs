using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>moov</summary>
    public class MovieBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>moov</summary>
        public MovieBox() : base("moov") { }

        /// <summary>mvhd</summary>
        public MovieHeaderBox MovieHeaderBox { get; set; }

        /// <summary>trak</summary>
        public TrackBox TrackBox { get; set; }

        /// <summary>mvex</summary>
        public MovieExtendsBox MovieExtendsBox { get; set; }

        /// <summary>udta</summary>
        public UserDataBox UserDataBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            MovieHeaderBox.ToBuffer(ref writer);
            TrackBox.ToBuffer(ref writer);
            if (MovieExtendsBox != null)
            {
                MovieExtendsBox.ToBuffer(ref writer);
            }
            if (UserDataBox != null)
            {
                UserDataBox.ToBuffer(ref writer);
            }
            End(ref writer);
        }
    }
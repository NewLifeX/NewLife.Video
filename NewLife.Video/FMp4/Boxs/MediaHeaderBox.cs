using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>
    /// mdhd
    /// </summary>
    public class MediaHeaderBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>
        /// mdhd
        /// </summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public MediaHeaderBox(Byte version = 0, UInt32 flags = 0) : base("mdhd", version, flags)        {        }

        /// <summary>获取或设置创建时间</summary>
        public UInt64 CreationTime { get; set; }
        /// <summary>获取或设置修改时间</summary>
        public UInt64 ModificationTime { get; set; }
        /// <summary>获取或设置时间刻度</summary>
        public UInt32 Timescale { get; set; }
        /// <summary>获取或设置时长</summary>
        public UInt64 Duration { get; set; } = 1;
        //public bool Pad { get; set; }

        /// <summary>
        /// ISO-639-2/T language code
        /// ref:doc\Fmp4\ISO Language Codes.txt
        /// und-undetermined
        /// </summary>
        public String Language { get; set; } = "und";
        /// <summary>获取或设置预定义字段</summary>
        public UInt16 PreDefined { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            if (Version == 1)
            {
                writer.WriteUInt64(CreationTime);
                writer.WriteUInt64(ModificationTime);
                writer.WriteUInt32(Timescale);
                writer.WriteUInt64(Duration);
            }
            else
            {
                writer.WriteUInt32((UInt32)CreationTime);
                writer.WriteUInt32((UInt32)ModificationTime);
                writer.WriteUInt32(Timescale);
                writer.WriteUInt32((UInt32)Duration);
            }
            writer.WriteIso639(Language);
            writer.WriteUInt16(PreDefined);
            End(ref writer);
        }
    }

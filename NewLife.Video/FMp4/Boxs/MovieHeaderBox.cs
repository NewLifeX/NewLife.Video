using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>mvhd</summary>
    public class MovieHeaderBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>mvhd</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public MovieHeaderBox(Byte version, UInt32 flags = 0) : base("mvhd", version, flags) { }

        /// <summary>获取或设置创建时间</summary>
        public UInt64 CreationTime { get; set; }

        /// <summary>获取或设置修改时间</summary>
        public UInt64 ModificationTime { get; set; }

        /// <summary>获取或设置时间刻度</summary>
        public UInt32 Timescale { get; set; }

        /// <summary>获取或设置时长</summary>
        public UInt64 Duration { get; set; }

        /// <summary>获取或设置速率</summary>
        public Int32 Rate { get; set; } = 0x00010000;

        /// <summary>获取或设置音量</summary>
        public Int16 Volume { get; set; } = 0x0100;

        /// <summary>获取或设置保留字段 1</summary>
        public Byte[] Reserved1 { get; set; } = new Byte[2];

        /// <summary>获取或设置保留字段 2</summary>
        public UInt32[] Reserved2 { get; set; } = new UInt32[2];

        /// <summary>获取或设置变换矩阵</summary>
        public Int32[] Matrix { get; set; } = new Int32[9] { 0x00010000, 0, 0, 0, 0x00010000, 0, 0, 0, 0x40000000 };

        /// <summary>获取或设置预定义字段</summary>
        public Byte[] PreDefined { get; set; } = new Byte[24];

        /// <summary>获取或设置下一个轨道 ID</summary>
        public UInt32 NextTrackID { get; set; } = UInt32.MaxValue;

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
            writer.WriteInt32(Rate);
            writer.WriteInt16(Volume);
            foreach (var r in Reserved1)
            {
                writer.WriteByte(r);
            }
            foreach (var r in Reserved2)
            {
                writer.WriteUInt32(r);
            }
            foreach (var m in Matrix)
            {
                writer.WriteInt32(m);
            }
            foreach (var pd in PreDefined)
            {
                writer.WriteByte(pd);
            }
            writer.WriteUInt32(NextTrackID);
            End(ref writer);
        }
    }
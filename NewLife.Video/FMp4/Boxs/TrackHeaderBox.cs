using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>tkhd</summary>
    public class TrackHeaderBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>tkhd</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public TrackHeaderBox(Byte version, UInt32 flags) : base("tkhd", version, flags) { }

        /// <summary>tkhd</summary>
        /// <param name="version"></param>
        public TrackHeaderBox(Byte version) : base("tkhd", version, (Fmp4Constants.TKHD_FLAG_ENABLED | Fmp4Constants.TKHD_FLAG_IN_MOVIE | Fmp4Constants.TKHD_FLAG_IN_PREVIEW)) { }

        /// <summary>获取或设置创建时间</summary>
        public UInt64 CreationTime { get; set; }
        /// <summary>获取或设置修改时间</summary>
        public UInt64 ModificationTime { get; set; }
        /// <summary>获取或设置轨道 ID</summary>
        public UInt32 TrackID { get; set; }
        /// <summary>获取或设置保留字段 1</summary>
        public UInt32 Reserved1 { get; set; }
        /// <summary>获取或设置时长</summary>
        public UInt64 Duration { get; set; }
        /// <summary>获取或设置保留字段 2</summary>
        public UInt32[] Reserved2 { get; set; } = new UInt32[2];
        /// <summary>获取或设置层号</summary>
        public Int16 Layer { get; set; }
        /// <summary>获取或设置备用分组</summary>
        public Int16 AlternateGroup { get; set; }
        /// <summary>获取或设置轨道是否为音频</summary>
        public Boolean TrackIsAudio { get; set; } = false;
        /// <summary>获取或设置保留字段 3</summary>
        public UInt16 Reserved3 { get; set; }
        /// <summary>获取或设置变换矩阵</summary>
        public Int32[] Matrix { get; set; } = new Int32[9] { 0x00010000, 0, 0, 0, 0x00010000, 0, 0, 0, 0x40000000 };
        /// <summary>获取或设置宽度</summary>
        public UInt32 Width { get; set; }
        /// <summary>获取或设置高度</summary>
        public UInt32 Height { get; set; }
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
                writer.WriteUInt32(TrackID);
                writer.WriteUInt32(Reserved1);
                writer.WriteUInt64(Duration);
            }
            else
            {
                writer.WriteUInt32((UInt32)CreationTime);
                writer.WriteUInt32((UInt32)ModificationTime);
                writer.WriteUInt32(TrackID);
                writer.WriteUInt32(Reserved1);
                writer.WriteUInt32((UInt32)Duration);
            }
            foreach (var r in Reserved2)
            {
                writer.WriteUInt32(r);
            }
            writer.WriteInt16(Layer);
            writer.WriteInt16(AlternateGroup);
            if (TrackIsAudio)
            {
                writer.WriteInt16(0x0100);
            }
            else
            {
                writer.WriteInt16(0);
            }
            writer.WriteUInt16(Reserved3);
            foreach (var m in Matrix)
            {
                writer.WriteInt32(m);
            }
            //好奇葩的解析方式
            //实际
            //01 60 00 00
            //01 20 00 00
            //32位大端
            //00 00 01 60 
            //00 00 01 20
            //32位小端
            //60 01 00 00
            //20 01 00 00
            //直接用32位去解析是解析不出来的。
            writer.WriteUInt16((UInt16)Width);
            writer.WriteUInt16(0);
            writer.WriteUInt16((UInt16)Height);
            writer.WriteUInt16(0);
            End(ref writer);
        }
    }
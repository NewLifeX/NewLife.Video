using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>立体视频 Box。描述立体视频配置和指示类型</summary>
    public class StereoVideoBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 StereoVideoBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public StereoVideoBox(Byte version = 0, UInt32 flags = 0) : base("stvi", version, flags) { }

        /// <summary>获取或设置保留字段</summary>
        public UInt32 Reserved { get; set; }
        /// <summary>获取或设置是否允许单视图</summary>
        public Byte SingleViewAllowed { get; set; }
        /// <summary>获取或设置立体声方案</summary>
        public UInt32 StereoScheme { get; set; }
        /// <summary>获取或设置长度</summary>
        public UInt32 Length { get; set; }
        /// <summary>length:Length</summary>
        public Byte[] StereoIndicationType { get; set; }
        /// <summary>获取或设置任意类型盒</summary>
        public List<Mp4Box> AnyBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteUInt24(Reserved);
            writer.WriteByte(SingleViewAllowed);
            writer.WriteUInt32(StereoScheme);
            writer.WriteUInt32(Length);
            if (StereoIndicationType != null) writer.WriteArray(StereoIndicationType);
            End(ref writer);
        }
    }
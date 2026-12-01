using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>用户数据盒</summary>
    public class UserDataBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 UserDataBox 实例</summary>
        public UserDataBox() : base("udta") { }

        /// <summary>获取或设置数据</summary>
        public Byte[] Data { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);

            if (Data != null && Data.Length > 0) writer.WriteArray(Data);

            End(ref writer);
        }
    }
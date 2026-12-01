using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>空闲空间盒</summary>
    public abstract class FreeSpaceBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 FreeSpaceBox 实例</summary>
        /// <param name="boxType">参数 boxType</param>
        public FreeSpaceBox(String boxType) : base(boxType) { }

        /// <summary>填充值</summary>
        public Byte FillValue { get; set; }

        /// <summary>填充数量</summary>
        public Int32 FillCount { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            for (var i = 0; i < FillCount; i++) writer.WriteByte(FillValue);
            End(ref writer);
        }
    }

using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>合成解码时间偏移 Box。记录合成时间与解码时间之间的偏移关系</summary>
    public class CompositionToDecodeBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 CompositionToDecodeBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public CompositionToDecodeBox(Byte version = 0, UInt32 flags = 0) : base("cslg", version, flags) { }

        /// <summary>获取或设置合成时间到解码时间偏移</summary>
        public Int32 CompositionToDTSShift { get; set; }
        /// <summary>获取或设置最小解码到显示时间差</summary>
        public Int32 LeastDecodeToDisplayDelta { get; set; }
        /// <summary>获取或设置最大解码到显示时间差</summary>
        public Int32 GreatestDecodeToDisplayDelta { get; set; }
        /// <summary>获取或设置合成开始时间</summary>
        public Int32 CompositionStartTime { get; set; }
        /// <summary>获取或设置合成结束时间</summary>
        public Int32 CompositionEndTime { get; set; }

        /// <summary>写入序列化数据</summary>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            writer.WriteInt32(CompositionToDTSShift);
            writer.WriteInt32(LeastDecodeToDisplayDelta);
            writer.WriteInt32(GreatestDecodeToDisplayDelta);
            writer.WriteInt32(CompositionStartTime);
            writer.WriteInt32(CompositionEndTime);
            End(ref writer);
        }
    }
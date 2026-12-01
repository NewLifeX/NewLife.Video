using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>编辑列表 Box。定义轨道的编辑分段列表</summary>
    public class EditListBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 EditListBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public EditListBox(Byte version, UInt32 flags = 0) : base("elst", version, flags) { }

        /// <summary>获取或设置条目数量</summary>
        public UInt32 EntryCount { get; set; }
        /// <summary>获取或设置分段时长（64 位）</summary>
        public UInt64 SegmentDurationLarge { get; set; }
        /// <summary>获取或设置媒体时间（64 位）</summary>
        public Int64 MediaTimeLarge { get; set; }
        /// <summary>获取或设置分段时长</summary>
        public UInt32 SegmentDuration { get; set; }
        /// <summary>获取或设置媒体时间</summary>
        public Int32 MediaTime { get; set; }
        /// <summary>获取或设置媒体速率整数部分</summary>
        public Int16 MediaRateInteger { get; set; }
        /// <summary>获取或设置媒体速率小数部分</summary>
        public Int16 MediaRateFraction { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            WriterFullBoxToBuffer(ref writer);
            EntryCount = 1;
            writer.WriteUInt32(EntryCount);
            if (Version == 1)
            {
                writer.WriteUInt64(SegmentDurationLarge);
                writer.WriteUInt64((UInt64)MediaTimeLarge);
            }
            else
            {
                writer.WriteUInt32(SegmentDuration);
                writer.WriteUInt32((UInt32)MediaTime);
            }
            writer.WriteInt16(MediaRateInteger);
            writer.WriteInt16(MediaRateFraction);
            End(ref writer);
        }
    }
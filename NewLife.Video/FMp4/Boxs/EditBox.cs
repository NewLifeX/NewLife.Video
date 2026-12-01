using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>编辑 Box。包含编辑列表的容器</summary>
    public class EditBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>初始化 EditBox 实例</summary>
        public EditBox() : base("edts") { }

        /// <summary>获取或设置编辑列表盒</summary>
        public List<EditListBox> EditListBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            End(ref writer);
        }
    }

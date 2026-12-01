using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>颜色信息 Box。描述媒体的颜色属性</summary>
    public class ColourInformationBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>创建颜色信息 Box</summary>
        public ColourInformationBox() : base("colr") { }

        /// <summary>颜色类型。nclx 为标准 CIE 颜色信息，nclc 为 QuickTime 颜色信息，rICC/prof 为 ICC 配置文件</summary>
        public String ColourType { get; set; }
        /// <summary>颜色原色（CIE 1931）</summary>
        public UInt16 ColourPrimaries { get; set; }
        /// <summary>传输特性曲线</summary>
        public UInt16 TransferCharacteristics { get; set; }
        /// <summary>矩阵系数</summary>
        public UInt16 MatrixCoefficients { get; set; }
        /// <summary>是否全范围视频。true 表示 0-255 全范围，false 表示 16-235 有限范围</summary>
        public Boolean FullRangeFlag { get; set; }
        /// <summary>保留位。写入 nclx 时占用低 7 位</summary>
        public Byte Reserved { get; set; }
        /// <summary>ICC 配置文件数据。仅当颜色类型为 rICC 或 prof 时写入</summary>
        public Byte[] ICCProfile { get; set; }

        /// <summary>序列化颜色信息 Box</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            var colourType = ColourType.IsNullOrEmpty() ? "nclx" : ColourType;
            writer.WriteASCII(colourType);
            if (colourType == "nclx")
            {
                writer.WriteUInt16(ColourPrimaries);
                writer.WriteUInt16(TransferCharacteristics);
                writer.WriteUInt16(MatrixCoefficients);
                writer.WriteByte((Byte)((FullRangeFlag ? 1 : 0) << 7 | (Reserved & 0x7F)));
            }
            else if (colourType == "nclc")
            {
                writer.WriteUInt16(ColourPrimaries);
                writer.WriteUInt16(TransferCharacteristics);
                writer.WriteUInt16(MatrixCoefficients);
            }
            else if (ICCProfile != null)
            {
                writer.WriteArray(ICCProfile);
            }
            End(ref writer);
        }
    }
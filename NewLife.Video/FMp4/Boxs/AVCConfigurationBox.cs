using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>avcC</summary>
    public class AVCConfigurationBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>
        /// avcC
        /// </summary>
        public AVCConfigurationBox() : base("avcC")
        {
        }

        #region 
        //public const int LengthSizeMinusOnePaddingBits = 63;
        //public const int NumberOfSequenceParameterSetsPaddingBits = 7;
        //public const int ChromaFormatPaddingBits = 31;
        //public const int BitDepthLumaMinus8PaddingBits = 31;
        //public const int BitDepthChromaMinus8PaddingBits = 31;
        #endregion

        //AVCDecoderConfigurationRecord 结构的定义：
        //aligned(8) class AVCDecoderConfigurationRecord
        //{
        //unsigned int (8) configurationVersion = 1;
        //unsigned int (8) AVCProfileIndication;
        //unsigned int (8) profile_compatibility;
        //unsigned int (8) AVCLevelIndication;
        //bit(6) reserved = ‘111111’b;
        //unsigned int (2) lengthSizeMinusOne;
        //bit(3) reserved = ‘111’b;
        //unsigned int (5) numOfSequenceParameterSets;
        //for (i=0; i<numOfSequenceParameterSets; i++) {
        //unsigned int (16) sequenceParameterSetLength ;
        //bit(8*sequenceParameterSetLength) sequenceParameterSetNALUnit;
        //}
        //unsigned int (8) numOfPictureParameterSets;
        //for (i=0; i<numOfPictureParameterSets; i++) {
        //unsigned int (16) pictureParameterSetLength;
        //bit(8*pictureParameterSetLength) pictureParameterSetNALUnit;
        //}
        //}
        private Byte ConfigurationVersion { get; set; } = 1;
        /// <summary>获取或设置 AVC 档次指示</summary>
        public Byte AVCProfileIndication { get; set; }
        /// <summary>获取或设置档次兼容标志</summary>
        public Byte ProfileCompatibility { get; set; }
        /// <summary>获取或设置 AVC 级别指示</summary>
        public Byte AVCLevelIndication { get; set; }
        /// <summary>获取或设置 NAL 长度字段字节数减一</summary>
        public Int32 LengthSizeMinusOne { get; set; }
        //private byte NumOfSequenceParameterSets { get; set; }
        /// <summary>获取或设置序列参数集集合</summary>
        public List<Byte[]> SPSs { get; set; }
        //private byte NumOfPictureParameterSets { get; set; } = 1;
        /// <summary>获取或设置图像参数集集合</summary>
        public List<Byte[]> PPSs { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            writer.WriteByte(ConfigurationVersion);
            writer.WriteByte(AVCProfileIndication);
            writer.WriteByte(ProfileCompatibility);
            writer.WriteByte(AVCLevelIndication);
            //writer.WriteByte((byte)(0xfc | LengthSizeMinusOne));
            writer.WriteByte(0xff);
            if (SPSs != null && SPSs.Count > 0)
            {
                //NumOfSequenceParameterSets
                writer.WriteByte((Byte)(0xE0 | SPSs.Count));
                foreach (var sps in SPSs)
                {
                    //SequenceParameterSetLength
                    writer.WriteUInt16((UInt16)sps.Length);
                    writer.WriteArray(sps);
                }
            }
            else
            {
                //NumOfSequenceParameterSets
                writer.WriteByte(0xE0);
            }
            if (PPSs != null && PPSs.Count > 0)
            {
                //NumOfPictureParameterSets
                writer.WriteByte((Byte)PPSs.Count);
                foreach (var pps in PPSs)
                {
                    //PictureParameterSetLength
                    writer.WriteUInt16((UInt16)pps.Length);
                    writer.WriteArray(pps);
                }
            }
            else
            {
                //NumOfPictureParameterSets
                writer.WriteByte(0);
            }
            End(ref writer);
        }
    }
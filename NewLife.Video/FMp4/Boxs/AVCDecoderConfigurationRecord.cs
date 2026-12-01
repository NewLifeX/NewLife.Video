namespace NewLife.Video.FMp4
{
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

    /// <summary>条目数</summary>
    public class AVCDecoderConfigurationRecord
    {
        /// <summary>获取或设置配置版本</summary>
        public Byte ConfigurationVersion { get; set; } = 1;
        /// <summary>获取或设置 AVC 档次指示</summary>
        public Byte AVCProfileIndication { get; set; }
        /// <summary>获取或设置档次兼容标志</summary>
        public Byte ProfileCompatibility { get; set; }
        /// <summary>获取或设置 AVC 级别指示</summary>
        public Byte AVCLevelIndication { get; set; }
        /// <summary>获取或设置 NAL 长度字段字节数减一</summary>
        public Int32 LengthSizeMinusOne { get; set; }
        /// <summary>获取或设置序列参数集数量</summary>
        public Int32 NumOfSequenceParameterSets { get; set; }
        /// <summary>获取或设置序列参数集</summary>
        public List<SPSInfo> SPS { get; set; }
        /// <summary>获取或设置序列参数集缓冲区</summary>
        public Byte[] SPSBuffer { get; set; }
        /// <summary>获取或设置图像参数集数量</summary>
        public Byte NumOfPictureParameterSets { get; set; } = 1;
        /// <summary>获取或设置图像参数集</summary>
        public List<PPSInfo> PPS { get; set; }
        /// <summary>获取或设置图像参数集缓冲区</summary>
        public Byte[] PPSBuffer { get; set; }

        #region Just for non-spec-conform encoders ref:org.mp4parser.boxes.iso14496.part15.AvcDecoderConfigurationRecord
        /// <summary>获取 NAL 长度字段字节数减一的填充位</summary>
        public const Int32 LengthSizeMinusOnePaddingBits = 63;
        /// <summary>获取序列参数集数量字段的填充位</summary>
        public const Int32 NumberOfSequenceParameterSetsPaddingBits = 7;
        /// <summary>获取色度格式填充位</summary>
        public const Int32 ChromaFormatPaddingBits = 31;
        /// <summary>获取亮度位深减八的填充位</summary>
        public const Int32 BitDepthLumaMinus8PaddingBits = 31;
        /// <summary>获取色度位深减八的填充位</summary>
        public const Int32 BitDepthChromaMinus8PaddingBits = 31;
        #endregion

        /// <summary>序列参数集信息</summary>
        public struct SPSInfo
        {
            /// <summary>获取或设置序列参数集长度</summary>
            public UInt16 SequenceParameterSetLength { get; set; }
            /// <summary>获取或设置序列参数集 NAL 单元</summary>
            public Byte[] SequenceParameterSetNALUnit { get; set; }
        }

        /// <summary>图像参数集信息</summary>
        public struct PPSInfo
        {
            /// <summary>获取或设置图像参数集长度</summary>
            public UInt16 PictureParameterSetLength { get; set; }
            /// <summary>获取或设置图像参数集 NAL 单元</summary>
            public Byte[] PictureParameterSetNALUnit { get; set; }
        }
    }
}
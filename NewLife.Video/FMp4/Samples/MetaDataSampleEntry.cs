namespace NewLife.Video.FMp4.Samples
{
    /// <summary>条目数</summary>
    public abstract class MetaDataSampleEntry : SampleEntry
    {
        /// <summary>初始化 MetaDataSampleEntry 实例</summary>
        /// <param name="codingname">编码名称</param>
        public MetaDataSampleEntry(String codingname) : base(codingname) { }
    }
}
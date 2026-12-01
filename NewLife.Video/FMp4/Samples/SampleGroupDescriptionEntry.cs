namespace NewLife.Video.FMp4.Samples
{
    /// <summary>样本分组描述条目</summary>
    public abstract class SampleGroupDescriptionEntry
    {
        /// <summary>获取或设置分组类型</summary>
        public UInt32 GroupingType { get; set; }

        /// <summary>初始化 SampleGroupDescriptionEntry 实例</summary>
        /// <param name="groupingType">参数 groupingType</param>
        public SampleGroupDescriptionEntry(UInt32 groupingType) => GroupingType = groupingType;
    }
}
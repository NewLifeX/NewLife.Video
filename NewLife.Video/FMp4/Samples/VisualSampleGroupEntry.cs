namespace NewLife.Video.FMp4.Samples
{
    /// <summary>条目数</summary>
    public abstract class VisualSampleGroupEntry : SampleGroupDescriptionEntry
    {
        /// <summary>初始化 VisualSampleGroupEntry 实例</summary>
        /// <param name="groupingType">参数 groupingType</param>
        public VisualSampleGroupEntry(UInt32 groupingType) : base(groupingType) { }
    }
}
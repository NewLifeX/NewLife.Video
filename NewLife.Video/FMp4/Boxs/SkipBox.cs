namespace NewLife.Video.FMp4
{
    /// <summary>跳过 Box。与 FreeBox 类似，用于文件填充</summary>
    public class SkipBox : FreeSpaceBox
    {
        /// <summary>初始化 SkipBox 实例</summary>
        public SkipBox() : base("skip") { }
    }
}
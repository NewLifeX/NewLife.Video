namespace NewLife.Video.FMp4
{
    /// <summary>空闲 Box。用于文件填充或占位</summary>
    public class FreeBox : FreeSpaceBox
    {
        /// <summary>初始化 FreeBox 实例</summary>
        public FreeBox() : base("free") { }
    }
}

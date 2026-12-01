namespace NewLife.Video.FMp4
{
    /// <summary>层级分配盒</summary>
    public class LevelAssignmentBox : FullBox
    {
        /// <summary>初始化 LevelAssignmentBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public LevelAssignmentBox(Byte version = 0, UInt32 flags = 0) : base("leva", version, flags) { }

        /// <summary>获取或设置层级数量</summary>
        public Byte LevelCount { get; set; }

        /// <summary>级别分配信息 类型</summary>
        public class LevelAssignmentInfo
        {
            /// <summary>获取或设置轨道 ID</summary>
            public UInt32 TrackId { get; set; }
           
            /// <summary>
            /// 1byte 8-1
            /// </summary>
            public Boolean PaddingFlag { get; set; }
            
            /// <summary>
            /// 1byte 8-7
            /// </summary>
            public Byte AssignmentType { get; set; }
            
            /// <summary>
            /// AssignmentType == 0 || assignment_type == 1
            /// </summary>
            public UInt32 GroupingType { get; set; }
            
            /// <summary>
            /// assignment_type == 1
            /// </summary>
            public UInt32 GroupingTypeParameter { get; set; }
            
            /// <summary>
            /// assignment_type == 4
            /// </summary>
            public UInt32 SubTrackId { get; set; }
        }
    }
}

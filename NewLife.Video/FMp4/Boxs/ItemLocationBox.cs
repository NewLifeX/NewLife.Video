namespace NewLife.Video.FMp4
{
    /// <summary>条目位置盒</summary>
    public class ItemLocationBox : FullBox
    {
        /// <summary>初始化 ItemLocationBox 实例</summary>
        /// <param name="version">版本号</param>
        /// <param name="flags">标志位</param>
        public ItemLocationBox(Byte version, UInt32 flags = 0) : base("iloc", version, flags) { }

        /// <summary>
        /// 0, 4, 8
        /// </summary>
        public Byte OffsetSize { get; set; }

        /// <summary>
        /// 0, 4, 8
        /// </summary>
        public Byte LengthSize { get; set; }

        /// <summary>
        /// 0, 4, 8
        /// </summary>
        public Byte BaseOffsetSize { get; set; }

        /// <summary>
        /// version == 1
        /// </summary>
        public Byte IndexSize { get; set; }

        /// <summary>获取或设置保留字段</summary>
        public Byte Reserved { get; set; }

        /// <summary>获取或设置条目数量</summary>
        public UInt16 ItemCount { get; set; }

        /// <summary>获取或设置条目位置集合</summary>
        public List<ItemLocation> ItemLocations { get; set; }

        /// <summary>条目位置</summary>
        public class ItemLocation
        {
            /// <summary>获取或设置条目 ID</summary>
            public UInt16 ItemID { get; set; }

            /// <summary>
            /// if (version == 1) 16-12
            /// </summary>
            public Byte Reserved { get; set; } = 12;
            
            /// <summary>
            /// if (version == 1) 16-4
            /// </summary>
            public Byte ConstructionMethod { get; set; }
            
            /// <summary>获取或设置数据引用索引</summary>
            public UInt16 DataReferenceIndex { get; set; }
            
            /// <summary>获取或设置基准偏移</summary>
            public UInt64 BaseOffset { get; set; }
            
            /// <summary>获取或设置扩展数量</summary>
            public UInt16 ExtentCount { get; set; }
            
            /// <summary>获取或设置条目位置扩展信息集合</summary>
            public List<ItemLocationExtentInfo> ItemLocationExtentInfos { get; set; }
            
            /// <summary>条目位置扩展信息</summary>
            public class ItemLocationExtentInfo
            {
                /// <summary>扩展索引。仅当 version 为 1 且 index_size 大于 0 时存在</summary>
                public UInt64 ExtentIndex { get; set; }
                /// <summary>获取或设置扩展偏移</summary>
                public UInt64 ExtentOffset { get; set; }
                /// <summary>获取或设置扩展长度</summary>
                public UInt64 ExtentLength { get; set; }
            }
        }
    }
}

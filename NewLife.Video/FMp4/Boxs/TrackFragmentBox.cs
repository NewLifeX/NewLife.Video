using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;

    /// <summary>
    /// traf
    /// </summary>
    public class TrackFragmentBox : Mp4Box, IFmp4MessagePackFormatter
    {
        /// <summary>
        /// traf
        /// </summary>
        public TrackFragmentBox() : base("traf")
        {
        }
        /// <summary>
        /// tfhd
        /// </summary>
        public TrackFragmentHeaderBox TrackFragmentHeaderBox { get; set; }
        /// <summary>
        /// sdtp
        /// </summary>
        public SampleDependencyTypeBox SampleDependencyTypeBox { get; set; }
        /// <summary>
        /// trun
        /// </summary>
        public TrackRunBox TrackRunBox { get; set; }
        /// <summary>
        /// tfdt
        /// </summary>
        public TrackFragmentBaseMediaDecodeTimeBox TrackFragmentBaseMediaDecodeTimeBox { get; set; }
        /// <summary>
        /// sbgp
        /// </summary>
        public SampleToGroupBox SampleToGroupBox { get; set; }
        /// <summary>
        /// subs
        /// </summary>
        public SubSampleInformationBox SubSampleInformationBox { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);
            if (TrackFragmentHeaderBox != null)
            {
                TrackFragmentHeaderBox.ToBuffer(ref writer);
            }
            if (SampleDependencyTypeBox != null)
            {
                SampleDependencyTypeBox.ToBuffer(ref writer);
            }
            if (TrackFragmentBaseMediaDecodeTimeBox != null)
            {
                TrackFragmentBaseMediaDecodeTimeBox.ToBuffer(ref writer);
            }
            if (TrackRunBox != null)
            {
                TrackRunBox.ToBuffer(ref writer);
            }
            if (SampleToGroupBox != null)
            {
                SampleToGroupBox.ToBuffer(ref writer);
            }
            if (SubSampleInformationBox != null)
            {
                SubSampleInformationBox.ToBuffer(ref writer);
            }
            End(ref writer);
        }
    }
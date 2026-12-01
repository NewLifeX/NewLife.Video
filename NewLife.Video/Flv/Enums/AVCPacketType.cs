namespace NewLife.Video.Flv.Enums;

/// <summary>AVC（H.264）视频包类型</summary>
public enum AvcPacketType : Byte
{
    /// <summary>AVC 序列头</summary>
    SequenceHeader,
    /// <summary>原始 NALU 数据</summary>
    Raw,
    /// <summary>AVC 序列结束</summary>
    AVCEndSequence,
}

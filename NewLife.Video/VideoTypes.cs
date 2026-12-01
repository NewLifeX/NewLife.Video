namespace NewLife.Video;

/// <summary>视频编码类型</summary>
public enum VideoTypes : Byte
{
    /// <summary>H.264 / AVC</summary>
    H264 = 98,

    /// <summary>H.265 / HEVC</summary>
    H265 = 99,

    /// <summary>MJPEG (Motion JPEG)</summary>
    MJPEG = 1,

    /// <summary>VP8</summary>
    VP8 = 2,

    /// <summary>VP9</summary>
    VP9 = 3,

    /// <summary>AV1</summary>
    AV1 = 4,

    /// <summary>MPEG-1 Video</summary>
    MPEG1 = 5,

    /// <summary>MPEG-2 Video</summary>
    MPEG2 = 6,

    /// <summary>MPEG-4 Part 2（DivX/Xvid）</summary>
    MPEG4 = 7,

    /// <summary>H.263</summary>
    H263 = 8,

    /// <summary>Apple ProRes</summary>
    ProRes = 9,

    /// <summary>Avid DNxHD/DNxHR</summary>
    DNxHD = 10,

    /// <summary>VVC / H.266</summary>
    VVC = 11,

    /// <summary>AVS2</summary>
    AVS2 = 12,

    /// <summary>AVS3</summary>
    AVS3 = 13,

    /// <summary>VC-1 / WMV3</summary>
    VC1 = 14,

    /// <summary>Theora</summary>
    Theora = 15,

    /// <summary>VP6（FLV 历史编码）</summary>
    VP6 = 16,

    /// <summary>H.261</summary>
    H261 = 17,

    /// <summary>YUV420P 平面格式 (YYYY...UU...VV...)</summary>
    YUV420P = 50,

    /// <summary>NV12 半平面格式 (YYYY...UVUV...)</summary>
    NV12 = 51,

    /// <summary>NV21 半平面格式 (YYYY...VUVU...)</summary>
    NV21 = 52,

    /// <summary>YUV422P 平面格式</summary>
    YUV422P = 53,

    /// <summary>YUV444P 平面格式</summary>
    YUV444P = 54,

    /// <summary>P010 半平面 10-bit 格式（高位对齐，UV 交错）</summary>
    P010 = 55,

    /// <summary>YUV420P 10-bit 平面格式（小端）</summary>
    YUV420P10LE = 56,

    /// <summary>YUV422P 10-bit 平面格式（小端）</summary>
    YUV422P10LE = 57,

    /// <summary>YUV444P 10-bit 平面格式（小端）</summary>
    YUV444P10LE = 58,

    /// <summary>YUV420P 12-bit 平面格式（小端）</summary>
    YUV420P12LE = 59,

    /// <summary>RGB24 打包格式 (BGR顺序，8位/通道)</summary>
    RGB24 = 70,

    /// <summary>BGR24 打包格式 (RGB顺序，8位/通道)</summary>
    BGR24 = 71,

    /// <summary>BGRA32 打包格式 (BGRA顺序，8位/通道)</summary>
    BGRA32 = 72,

    /// <summary>RGBA32 打包格式 (RGBA顺序，8位/通道)</summary>
    RGBA32 = 73,

    /// <summary>灰度 8位</summary>
    GRAY8 = 80,

    /// <summary>自定义编码格式（配合编解码器名称使用）</summary>
    Custom = 200,

    /// <summary>未知/原始数据</summary>
    Unknown = 255,
}

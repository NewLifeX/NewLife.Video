namespace NewLife.Video;

/// <summary>视频编码/像素格式辅助方法</summary>
/// <remarks>集中处理像素格式的样本位深、FFmpeg 名称映射与压缩格式判定，避免各编解码器重复判断。</remarks>
public static class VideoTypesHelper
{
    /// <summary>判断是否为压缩编码格式（非原始像素格式）</summary>
    /// <param name="type">视频类型</param>
    /// <returns>是压缩编码返回 true</returns>
    public static Boolean IsCompressed(VideoTypes type) => type switch
    {
        VideoTypes.H264 or VideoTypes.H265 or VideoTypes.MJPEG or VideoTypes.VP8 or VideoTypes.VP9 or VideoTypes.AV1 => true,
        VideoTypes.MPEG1 or VideoTypes.MPEG2 or VideoTypes.MPEG4 or VideoTypes.H263 or VideoTypes.ProRes => true,
        VideoTypes.DNxHD or VideoTypes.VVC or VideoTypes.AVS2 or VideoTypes.AVS3 or VideoTypes.VC1 => true,
        VideoTypes.Theora or VideoTypes.VP6 or VideoTypes.H261 => true,
        _ => false,
    };

    /// <summary>判断是否为 10/12-bit 高位深像素格式</summary>
    /// <param name="type">像素格式</param>
    /// <returns>高位深返回 true</returns>
    public static Boolean IsHighBitDepth(VideoTypes type) => type switch
    {
        VideoTypes.P010 or VideoTypes.YUV420P10LE or VideoTypes.YUV422P10LE or VideoTypes.YUV444P10LE or VideoTypes.YUV420P12LE => true,
        _ => false,
    };

    /// <summary>获取每个样本的字节数</summary>
    /// <param name="type">像素格式</param>
    /// <returns>8-bit 返回 1，10/12-bit 返回 2</returns>
    public static Int32 GetBytesPerSample(VideoTypes type) => IsHighBitDepth(type) ? 2 : 1;

    /// <summary>获取像素格式对应的 FFmpeg 名称</summary>
    /// <param name="type">像素格式</param>
    /// <returns>FFmpeg -pix_fmt 名称；未知格式返回 yuv420p</returns>
    public static String ToFFmpegName(VideoTypes type) => type switch
    {
        VideoTypes.YUV420P => "yuv420p",
        VideoTypes.NV12 => "nv12",
        VideoTypes.NV21 => "nv21",
        VideoTypes.YUV422P => "yuv422p",
        VideoTypes.YUV444P => "yuv444p",
        VideoTypes.P010 => "p010le",
        VideoTypes.YUV420P10LE => "yuv420p10le",
        VideoTypes.YUV422P10LE => "yuv422p10le",
        VideoTypes.YUV444P10LE => "yuv444p10le",
        VideoTypes.YUV420P12LE => "yuv420p12le",
        VideoTypes.RGB24 => "rgb24",
        VideoTypes.BGR24 => "bgr24",
        VideoTypes.BGRA32 => "bgra",
        VideoTypes.RGBA32 => "rgba",
        VideoTypes.GRAY8 => "gray",
        _ => "yuv420p",
    };

    /// <summary>根据编码类型获取 FFmpeg 解复用器名称</summary>
    /// <param name="type">编码类型</param>
    /// <returns>输入格式名称；返回 null 表示由 FFmpeg 自动探测</returns>
    public static String GetFFmpegDemuxer(VideoTypes type) => type switch
    {
        VideoTypes.H264 => "h264",
        VideoTypes.H265 => "hevc",
        VideoTypes.AV1 => "ivf",
        VideoTypes.VP8 or VideoTypes.VP9 => "ivf",
        VideoTypes.MPEG1 => "mpeg1video",
        VideoTypes.MPEG2 => "mpeg2video",
        VideoTypes.MPEG4 => "m4v",
        VideoTypes.H263 => "h263",
        VideoTypes.H261 => "h261",
        VideoTypes.ProRes => "prores",
        VideoTypes.DNxHD => "dnxhd",
        VideoTypes.VC1 => "vc1",
        VideoTypes.Theora => "ogg",
        VideoTypes.VP6 => "flv",
        _ => null,
    };

    /// <summary>根据编码类型获取 FFmpeg 编码器名称</summary>
    /// <param name="type">编码类型</param>
    /// <returns>编码器名称；未知返回 null（需调用方显式指定 codecName）</returns>
    public static String GetFFmpegEncoder(VideoTypes type) => type switch
    {
        VideoTypes.H264 => "libx264",
        VideoTypes.H265 => "libx265",
        VideoTypes.VP8 => "libvpx",
        VideoTypes.VP9 => "libvpx-vp9",
        VideoTypes.AV1 => "libsvtav1",
        VideoTypes.MPEG2 => "mpeg2video",
        VideoTypes.MPEG4 => "mpeg4",
        VideoTypes.H263 => "h263",
        VideoTypes.H261 => "h261",
        VideoTypes.ProRes => "prores_ks",
        VideoTypes.DNxHD => "dnxhd",
        VideoTypes.VC1 => "wmv2",
        VideoTypes.Theora => "libtheora",
        _ => null,
    };

    /// <summary>根据编码类型获取 FFmpeg 编码输出格式（-f）</summary>
    /// <param name="type">编码类型</param>
    /// <returns>容器格式名称</returns>
    public static String GetFFmpegMuxer(VideoTypes type) => type switch
    {
        VideoTypes.H264 => "h264",
        VideoTypes.H265 => "hevc",
        VideoTypes.VP8 or VideoTypes.VP9 => "ivf",
        VideoTypes.AV1 => "ivf",
        VideoTypes.MPEG1 => "mpeg1video",
        VideoTypes.MPEG2 => "mpeg2video",
        VideoTypes.MPEG4 => "m4v",
        VideoTypes.H263 => "h263",
        VideoTypes.H261 => "h261",
        VideoTypes.ProRes => "mov",
        VideoTypes.DNxHD => "mxf",
        VideoTypes.VC1 => "asf",
        VideoTypes.Theora => "ogg",
        _ => null,
    };
}

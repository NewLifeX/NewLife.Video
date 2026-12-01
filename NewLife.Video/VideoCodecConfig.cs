namespace NewLife.Video;

/// <summary>视频编解码器配置。保存参数集、宽高和解码器配置记录</summary>
/// <remarks>
/// 从 Annex B 码流中提取 SPS/PPS/VPS，构建 FLV/MP4 所需的 AVCDecoderConfigurationRecord
/// 或 HEVCDecoderConfigurationRecord。实例不可变，可作为流信息缓存共享。
/// </remarks>
public class VideoCodecConfig
{
    /// <summary>编码类型</summary>
    public VideoTypes CodecType { get; init; }

    /// <summary>视频宽度（像素），无法解析时为 0</summary>
    public Int32 Width { get; init; }

    /// <summary>视频高度（像素），无法解析时为 0</summary>
    public Int32 Height { get; init; }

    /// <summary>H.264 SPS 或 H.265 SPS（不含起始码）</summary>
    public Byte[] Sps { get; init; }

    /// <summary>H.264 PPS 或 H.265 PPS（不含起始码）</summary>
    public Byte[] Pps { get; init; }

    /// <summary>H.265 VPS（不含起始码）</summary>
    public Byte[] Vps { get; init; }

    /// <summary>AVCDecoderConfigurationRecord 或 HEVCDecoderConfigurationRecord</summary>
    public Byte[] DecoderConfiguration { get; init; }

    /// <summary>是否包含完整的解码器配置</summary>
    public Boolean IsValid => Sps != null && Sps.Length > 0 && Pps != null && Pps.Length > 0 && DecoderConfiguration != null && DecoderConfiguration.Length > 0;

    /// <summary>从 Annex B 码流解析参数集并构建配置</summary>
    /// <param name="data">Annex B 数据（可包含多个 NAL 单元）</param>
    /// <param name="codecType">视频编码类型</param>
    /// <returns>解析成功返回配置；缺少 SPS/PPS 或数据非法时返回 null</returns>
    public static VideoCodecConfig Parse(ReadOnlySpan<Byte> data, VideoTypes codecType)
    {
        if (data.Length < 4) return null;
        if (codecType != VideoTypes.H264 && codecType != VideoTypes.H265) return null;

        Byte[] sps = null;
        Byte[] pps = null;
        Byte[] vps = null;

        var offset = 0;
        while (TryReadNalUnit(data, ref offset, out var nal))
        {
            if (nal.Length < 1) continue;

            if (codecType == VideoTypes.H264)
            {
                var nalType = nal[0] & 0x1F;
                if (nalType == 7) sps = nal.ToArray();
                else if (nalType == 8) pps = nal.ToArray();
            }
            else
            {
                if (nal.Length < 2) continue;
                var nalType = (nal[0] >> 1) & 0x3F;
                if (nalType == 32) vps = nal.ToArray();
                else if (nalType == 33) sps = nal.ToArray();
                else if (nalType == 34) pps = nal.ToArray();
            }
        }

        return Create(codecType, sps, pps, vps);
    }

    /// <summary>使用参数集构建配置</summary>
    /// <param name="codecType">视频编码类型</param>
    /// <param name="sps">SPS（含 NAL 头，不含起始码）</param>
    /// <param name="pps">PPS（含 NAL 头，不含起始码）</param>
    /// <param name="vps">H.265 VPS（含 NAL 头，不含起始码）</param>
    /// <returns>配置；参数不完整时返回 null</returns>
    public static VideoCodecConfig Create(VideoTypes codecType, Byte[] sps, Byte[] pps, Byte[] vps = null)
    {
        if (sps == null || sps.Length == 0 || pps == null || pps.Length == 0) return null;

        var (width, height) = codecType == VideoTypes.H265 ? ParseHevcSize(sps) : ParseAvcSize(sps);

        var config = new VideoCodecConfig
        {
            CodecType = codecType,
            Width = width,
            Height = height,
            Sps = sps,
            Pps = pps,
            Vps = vps,
            DecoderConfiguration = codecType == VideoTypes.H265
                ? BuildHevcDecoderConfigurationRecord(vps, sps, pps)
                : BuildAvcDecoderConfigurationRecord(sps, pps),
        };

        return config;
    }

    /// <summary>拆分 Annex B 码流中的 NAL 单元</summary>
    /// <param name="data">Annex B 数据</param>
    /// <returns>NAL 单元列表（不含起始码）</returns>
    public static List<Byte[]> SplitNalUnits(ReadOnlySpan<Byte> data)
    {
        var list = new List<Byte[]>();
        var offset = 0;
        while (TryReadNalUnit(data, ref offset, out var nal))
        {
            if (nal.Length > 0) list.Add(nal.ToArray());
        }
        return list;
    }

    /// <summary>是否包含关键帧（H.264 IDR / H.265 IRAP）</summary>
    /// <param name="data">Annex B 数据</param>
    /// <param name="codecType">视频编码类型</param>
    /// <returns>包含关键帧返回 true</returns>
    public static Boolean ContainsKeyFrame(ReadOnlySpan<Byte> data, VideoTypes codecType)
    {
        var offset = 0;
        while (TryReadNalUnit(data, ref offset, out var nal))
        {
            if (nal.Length < 1) continue;

            if (codecType == VideoTypes.H265)
            {
                if (nal.Length < 2) continue;
                var nalType = (nal[0] >> 1) & 0x3F;
                if (nalType is >= 16 and <= 21) return true;
            }
            else
            {
                var nalType = nal[0] & 0x1F;
                if (nalType == 5) return true;
            }
        }
        return false;
    }

    #region 辅助

    /// <summary>读取下一个 NAL 单元</summary>
    /// <param name="data">Annex B 数据</param>
    /// <param name="offset">当前偏移，读出后指向下一个 NAL 起始</param>
    /// <param name="nal">NAL 单元（不含起始码）</param>
    /// <returns>读到返回 true</returns>
    internal static Boolean TryReadNalUnit(ReadOnlySpan<Byte> data, ref Int32 offset, out ReadOnlySpan<Byte> nal)
    {
        nal = default;
        if (offset >= data.Length) return false;

        // 查找起始码 00 00 01 或 00 00 00 01
        var start = -1;
        var nalStart = -1;
        for (var i = offset; i < data.Length - 2; i++)
        {
            if (data[i] == 0 && data[i + 1] == 0)
            {
                if (data[i + 2] == 1)
                {
                    start = i;
                    nalStart = i + 3;
                    break;
                }
                if (i + 3 < data.Length && data[i + 2] == 0 && data[i + 3] == 1)
                {
                    start = i;
                    nalStart = i + 4;
                    break;
                }
            }
        }

        if (start < 0)
        {
            // 没有起始码时，把剩余数据视为一个 NAL（兼容裸 NAL 输入）
            if (offset == 0 && data.Length > 0)
            {
                nal = data;
                offset = data.Length;
                return true;
            }
            return false;
        }

        // 查找下一个起始码
        var end = data.Length;
        for (var i = nalStart; i < data.Length - 2; i++)
        {
            if (data[i] == 0 && data[i + 1] == 0 &&
                (data[i + 2] == 1 || (i + 3 < data.Length && data[i + 2] == 0 && data[i + 3] == 1)))
            {
                end = i;
                break;
            }
        }

        // 去掉尾部填充的 0（仅用于裸 NAL 输入；带起始码时由下一个起始码界定边界）
        // 保留合法 NAL 末尾的 0x00，避免破坏原始数据。

        nal = data.Slice(nalStart, end - nalStart);
        offset = end;
        return true;
    }

    /// <summary>解析 H.264 SPS 宽高</summary>
    private static (Int32 Width, Int32 Height) ParseAvcSize(Byte[] sps)
    {
        try
        {
            var data = RemoveEmulationPrevention(sps);
            if (data.Length < 4) return (0, 0);

            var reader = new BitReader(data, 8); // 跳过 NAL 头
            var profileIdc = reader.ReadBits(8);
            reader.SkipBits(8); // constraint_set flags + reserved
            reader.ReadBits(8); // level_idc
            reader.ReadUe();    // seq_parameter_set_id

            if (profileIdc is 100 or 110 or 122 or 244 or 44 or 83 or 86 or 118 or 128)
            {
                var chromaFormatIdc = reader.ReadUe();
                if (chromaFormatIdc == 3) reader.ReadBit();
                reader.ReadUe(); // bit_depth_luma_minus8
                reader.ReadUe(); // bit_depth_chroma_minus8
                reader.ReadBit(); // qpprime_y_zero_transform_bypass_flag
                if (reader.ReadBit())
                {
                    var scalingListCount = chromaFormatIdc != 3 ? 8 : 12;
                    for (var i = 0; i < scalingListCount; i++)
                    {
                        if (reader.ReadBit()) SkipScalingList(reader, i < 6 ? 16 : 64);
                    }
                }
            }

            reader.ReadUe(); // log2_max_frame_num_minus4
            var picOrderCntType = reader.ReadUe();
            if (picOrderCntType == 0)
                reader.ReadUe();
            else if (picOrderCntType == 1)
            {
                reader.ReadBit();
                reader.ReadSe();
                reader.ReadSe();
                var numRefFrames = reader.ReadUe();
                for (var i = 0; i < numRefFrames; i++) reader.ReadSe();
            }

            reader.ReadUe(); // max_num_ref_frames
            reader.ReadBit(); // gaps_in_frame_num_value_allowed_flag

            var widthInMbs = (Int32)reader.ReadUe() + 1;
            var heightInMapUnits = (Int32)reader.ReadUe() + 1;
            var frameMbsOnly = reader.ReadBit();
            if (!frameMbsOnly) reader.ReadBit(); // mb_adaptive_frame_field_flag
            reader.ReadBit(); // direct_8x8_inference_flag

            var cropLeft = 0;
            var cropRight = 0;
            var cropTop = 0;
            var cropBottom = 0;
            if (reader.ReadBit())
            {
                cropLeft = (Int32)reader.ReadUe();
                cropRight = (Int32)reader.ReadUe();
                cropTop = (Int32)reader.ReadUe();
                cropBottom = (Int32)reader.ReadUe();
            }

            var width = widthInMbs * 16 - (cropLeft + cropRight) * 2;
            var height = (frameMbsOnly ? 1 : 2) * heightInMapUnits * 16 - (frameMbsOnly ? 2 : 4) * (cropTop + cropBottom);
            return (width, height);
        }
        catch
        {
            return (0, 0);
        }
    }

    private static void SkipScalingList(BitReader reader, Int32 count)
    {
        var lastScale = 8;
        var nextScale = 8;
        for (var i = 0; i < count; i++)
        {
            if (nextScale != 0)
            {
                var deltaScale = reader.ReadSe();
                nextScale = (lastScale + deltaScale + 256) % 256;
            }
            lastScale = nextScale == 0 ? lastScale : nextScale;
        }
    }

    /// <summary>解析 H.265 SPS 宽高</summary>
    private static (Int32 Width, Int32 Height) ParseHevcSize(Byte[] sps)
    {
        try
        {
            var data = RemoveEmulationPrevention(sps);
            if (data.Length < 3) return (0, 0);

            var reader = new BitReader(data, 16);
            reader.ReadBits(4); // sps_video_parameter_set_id
            var maxSubLayersMinus1 = (Int32)reader.ReadBits(3);
            reader.ReadBits(1); // sps_temporal_id_nesting_flag

            // profile_tier_level(1, maxSubLayersMinus1)
            reader.SkipBits(96);
            if (maxSubLayersMinus1 > 0)
            {
                var profilePresent = new Boolean[maxSubLayersMinus1];
                var levelPresent = new Boolean[maxSubLayersMinus1];
                for (var i = 0; i < maxSubLayersMinus1; i++)
                {
                    profilePresent[i] = reader.ReadBit();
                    levelPresent[i] = reader.ReadBit();
                }
                reader.SkipBits((8 - (maxSubLayersMinus1 * 2) % 8) % 8);
                for (var i = 0; i < maxSubLayersMinus1; i++)
                {
                    if (profilePresent[i]) reader.SkipBits(88);
                    if (levelPresent[i]) reader.SkipBits(8);
                }
            }

            reader.ReadUe(); // sps_seq_parameter_set_id
            var chromaFormatIdc = (Int32)reader.ReadUe();
            if (chromaFormatIdc == 3) reader.ReadBit(); // separate_colour_plane_flag
            var width = (Int32)reader.ReadUe();
            var height = (Int32)reader.ReadUe();
            var conformanceWindow = reader.ReadBit();
            if (conformanceWindow)
            {
                var left = (Int32)reader.ReadUe();
                var right = (Int32)reader.ReadUe();
                var top = (Int32)reader.ReadUe();
                var bottom = (Int32)reader.ReadUe();
                var subWidth = chromaFormatIdc is 1 or 2 ? 2 : 1;
                var subHeight = chromaFormatIdc == 1 ? 2 : 1;
                width -= (left + right) * subWidth;
                height -= (top + bottom) * subHeight;
            }

            return (width, height);
        }
        catch
        {
            return (0, 0);
        }
    }

    /// <summary>去除 H.264/H.265 防竞争字节 00 00 03</summary>
    private static Byte[] RemoveEmulationPrevention(Byte[] data)
    {
        var list = new List<Byte>(data.Length);
        for (var i = 0; i < data.Length; i++)
        {
            if (i >= 2 && data[i] == 0x03 && data[i - 1] == 0 && data[i - 2] == 0)
                continue;
            list.Add(data[i]);
        }
        return list.ToArray();
    }

    /// <summary>构建 AVCDecoderConfigurationRecord（ISO 14496-15）</summary>
    private static Byte[] BuildAvcDecoderConfigurationRecord(Byte[] sps, Byte[] pps)
    {
        using var ms = new MemoryStream();
        ms.WriteByte(1); // configurationVersion

        if (sps.Length > 3)
        {
            ms.WriteByte(sps[1]); // AVCProfileIndication
            ms.WriteByte(sps[2]); // profile_compatibility
            ms.WriteByte(sps[3]); // AVCLevelIndication
        }
        else
        {
            ms.WriteByte(0x42);
            ms.WriteByte(0x00);
            ms.WriteByte(0x1E);
        }

        ms.WriteByte(0xFF); // 6 bits reserved + lengthSizeMinusOne=3
        ms.WriteByte(0xE1); // 3 bits reserved + numOfSequenceParameterSets=1

        ms.WriteByte((Byte)(sps.Length >> 8));
        ms.WriteByte((Byte)(sps.Length & 0xFF));
        ms.Write(sps, 0, sps.Length);

        ms.WriteByte(1); // numOfPictureParameterSets
        ms.WriteByte((Byte)(pps.Length >> 8));
        ms.WriteByte((Byte)(pps.Length & 0xFF));
        ms.Write(pps, 0, pps.Length);

        return ms.ToArray();
    }

    /// <summary>构建 HEVCDecoderConfigurationRecord（ISO 14496-15）</summary>
    private static Byte[] BuildHevcDecoderConfigurationRecord(Byte[] vps, Byte[] sps, Byte[] pps)
    {
        using var ms = new MemoryStream();
        ms.WriteByte(1); // configurationVersion

        var profileSpace = sps.Length > 1 ? (sps[1] >> 6) & 0x03 : 0;
        var tierFlag = sps.Length > 1 ? (sps[1] >> 5) & 0x01 : 0;
        var profileIdc = sps.Length > 1 ? sps[1] & 0x1F : 1;
        ms.WriteByte((Byte)((profileSpace << 6) | (tierFlag << 5) | profileIdc));

        ms.WriteByte(0x60);
        ms.WriteByte(0x00);
        ms.WriteByte(0x00);
        ms.WriteByte(0x00);

        for (var i = 0; i < 6; i++)
            ms.WriteByte(0x00);

        var levelIdc = sps.Length > 3 ? sps[3] : (Byte)0x7A;
        ms.WriteByte(levelIdc);

        ms.WriteByte(0xF0);
        ms.WriteByte(0x00); // min_spatial_segmentation_idc
        ms.WriteByte(0xFC); // parallelismType
        ms.WriteByte(0xFC); // chromaFormatIdc
        ms.WriteByte(0xF8); // bitDepthLumaMinus8
        ms.WriteByte(0xF8); // bitDepthChromaMinus8
        ms.WriteByte(0x00);
        ms.WriteByte(0x00); // avgFrameRate
        ms.WriteByte(0x0F); // constantFrameRate/numTemporalLayers/temporalIdNested/lengthSizeMinusOne

        var arrayCount = (Byte)((vps != null ? 1 : 0) + 1 + 1);
        ms.WriteByte(arrayCount);

        if (vps != null) WriteHevcArray(ms, 32, vps);
        WriteHevcArray(ms, 33, sps);
        WriteHevcArray(ms, 34, pps);

        return ms.ToArray();
    }

    private static void WriteHevcArray(Stream stream, Byte nalType, Byte[] nal)
    {
        stream.WriteByte(nalType);
        stream.WriteByte(0x00);
        stream.WriteByte(1); // numNalus
        stream.WriteByte((Byte)(nal.Length >> 8));
        stream.WriteByte((Byte)(nal.Length & 0xFF));
        stream.Write(nal, 0, nal.Length);
    }

    /// <summary>带边界检查的位读取器</summary>
    private sealed class BitReader
    {
        private readonly Byte[] _data;
        private Int32 _bitPos;

        public BitReader(Byte[] data, Int32 bitOffset)
        {
            _data = data;
            _bitPos = bitOffset;
        }

        public Boolean ReadBit() => ReadBits(1) != 0;

        public UInt32 ReadBits(Int32 count)
        {
            if (count < 0 || _bitPos + count > _data.Length * 8)
                throw new InvalidOperationException();

            UInt32 value = 0;
            for (var i = 0; i < count; i++)
            {
                var index = _bitPos >> 3;
                var bit = 7 - (_bitPos & 7);
                value = (value << 1) | (UInt32)((_data[index] >> bit) & 1);
                _bitPos++;
            }
            return value;
        }

        public void SkipBits(Int32 count)
        {
            if (count < 0 || _bitPos + count > _data.Length * 8)
                throw new InvalidOperationException();
            _bitPos += count;
        }

        public UInt32 ReadUe()
        {
            var zeros = 0;
            while (ReadBit() == false)
            {
                zeros++;
                if (zeros > 31) throw new InvalidOperationException();
            }
            if (zeros == 0) return 0;
            return (1U << zeros) - 1 + ReadBits(zeros);
        }

        public Int32 ReadSe()
        {
            var value = ReadUe();
            return (value & 1) != 0 ? (Int32)((value + 1) / 2) : -(Int32)(value / 2);
        }
    }

    #endregion
}

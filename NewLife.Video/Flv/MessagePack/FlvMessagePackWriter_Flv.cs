using NewLife.Video.Flv.Enums;
using NewLife.Video.Flv.Metadata;

namespace NewLife.Video.Flv.MessagePack;

public ref partial struct FlvMessagePackWriter
{
    /// <summary>写入 FLV 标签</summary>
    /// <param name="tag">FLV 标签</param>
    public void WriteFlvTag(FlvTags tag)
    {
        WriteByte((Byte)tag.Type);
        Skip(3, out var DataSizePosition);
        WriteUInt24(tag.Timestamp);
        WriteByte(tag.TimestampExt);
        WriteUInt24(tag.StreamId);
        switch (tag.Type)
        {
            case TagType.Audio:
                WriteAudioTags(tag.AudioTagsData);
                break;
            case TagType.Video:
                //VideoTag
                WriteVideoTags(tag.VideoTagsData);
                break;
            case TagType.ScriptData:
                //DataTags
                //flv Amf0
                WriteAmf0();
                //flv Amf3
                WriteAmf3(tag.DataTagsData);
                break;
        }
        tag.DataSize = (GetCurrentPosition() - DataSizePosition - 3 - 7);
        WriteInt24Return(tag.DataSize, DataSizePosition);
    }

    /// <summary>写入 24 位无符号整数</summary>
    /// <param name="value">要写入的值</param>
    public void WriteUInt24(UInt32 value)
    {
        var span = writer.Free;
        span[0] = (Byte)(value >> 16);
        span[1] = (Byte)(value >> 8);
        span[2] = (Byte)value;
        writer.Advance(3);
    }

    /// <summary>在指定位置回填 24 位有符号整数</summary>
    /// <param name="value">要写入的值</param>
    /// <param name="position">回填位置</param>
    public void WriteInt24Return(Int32 value, Int32 position)
    {
        var span = writer.Written.Slice(position, 3);
        span[0] = (Byte)(value >> 16);
        span[1] = (Byte)(value >> 8);
        span[2] = (Byte)value;
    }

    /// <summary>写入 FLV 视频标签</summary>
    /// <param name="videoTags">视频标签</param>
    public void WriteVideoTags(VideoTags videoTags)
    {
        WriteByte((Byte)((Byte)videoTags.FrameType | (Byte)videoTags.CodecId));
        if (videoTags.CodecId == CodecId.AvcVideoPacke)
        {
            WriteAvcVideoPacke(videoTags.VideoData);
        }
    }

    /// <summary>写入 FLV 音频标签</summary>
    /// <param name="audioTags">音频标签</param>
    public void WriteAudioTags(AudioTags audioTags) => WriteArray(audioTags.ToArray());

    /// <summary>写入 AVC 视频包</summary>
    /// <param name="videoPacke">AVC 视频包</param>
    public void WriteAvcVideoPacke(AvcVideoPacke videoPacke)
    {
        WriteByte((Byte)videoPacke.AvcPacketType);
        if (videoPacke.AvcPacketType == AvcPacketType.SequenceHeader)
        {
            //videoPacke.CompositionTime = 0;
            WriteUInt24(0);
            //AVCDecoderConfigurationRecord
            WriteAVCDecoderConfigurationRecord(videoPacke.AVCDecoderConfiguration);
        }
        else if (videoPacke.AvcPacketType == AvcPacketType.Raw)
        {
            WriteUInt24(videoPacke.CompositionTime);
            if (videoPacke.MultiData != null && videoPacke.MultiData.Count > 0)
            {
                foreach (var item in videoPacke.MultiData)
                {
                    WriteInt32(item.Length);
                    WriteArray(item);
                }
            }
        }
        else
        {
            videoPacke.CompositionTime = 0;
            WriteUInt24(videoPacke.CompositionTime);
            //Empty
        }
    }

    /// <summary>写入 AVC 解码配置记录</summary>
    /// <param name="configurationRecord">参数 configurationRecord</param>
    public void WriteAVCDecoderConfigurationRecord(AVCDecoderConfigurationRecord configurationRecord)
    {
        WriteByte(configurationRecord.ConfigurationVersion);
        WriteByte(configurationRecord.AVCProfileIndication);
        WriteByte(configurationRecord.ProfileCompatibility);
        WriteByte(configurationRecord.AVCLevelIndication);
        //reserved(6bits)+LengthSizeMinusOne(2bits)
        WriteByte(0xFF);
        WriteByte((Byte)configurationRecord.NumOfSequenceParameterSets);
        WriteUInt16((UInt16)(configurationRecord.SPSBuffer.Length));
        WriteArray(configurationRecord.SPSBuffer);
        WriteByte(configurationRecord.NumOfPictureParameterSets);
        WriteUInt16((UInt16)(configurationRecord.PPSBuffer.Length));
        WriteArray(configurationRecord.PPSBuffer);
    }
}

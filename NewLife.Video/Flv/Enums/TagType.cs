namespace NewLife.Video.Flv.Enums;

/// <summary>FLV 标签类型</summary>
public enum TagType : Byte
{
    /// <summary>音频</summary>
    Audio = 0x08,
    /// <summary>视频</summary>
    Video = 0x09,
    /// <summary>脚本数据</summary>
    ScriptData = 0x12,
}
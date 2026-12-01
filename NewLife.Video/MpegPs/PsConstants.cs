namespace NewLife.Video.MpegPs;

/// <summary>MPEG-PS 常量</summary>
internal static class PsConstants
{
    /// <summary>Pack header 起始码</summary>
    public const UInt32 PackStartCode = 0x000001BA;

    /// <summary>System header 起始码</summary>
    public const UInt32 SystemHeaderStartCode = 0x000001BB;

    /// <summary>Program Stream Map 起始码</summary>
    public const UInt32 ProgramStreamMapStartCode = 0x000001BC;

    /// <summary>Padding stream 起始码</summary>
    public const UInt32 PaddingStreamStartCode = 0x000001BE;

    /// <summary>Program Stream Directory 起始码</summary>
    public const UInt32 ProgramStreamDirectoryStartCode = 0x000001FF;

    /// <summary>Private Stream 1 起始码</summary>
    public const UInt32 PrivateStream1StartCode = 0x000001BD;
}

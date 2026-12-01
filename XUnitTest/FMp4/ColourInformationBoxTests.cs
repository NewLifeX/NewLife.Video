using NewLife.Video.FMp4;
using NewLife.Video.FMp4.MessagePack;
using Xunit;

namespace XUnitTest.FMp4;

public class ColourInformationBoxTests
{
    [Fact(DisplayName = "ColourInformationBox未指定类型时按nclx写入")]
    public void ToBuffer_DefaultType_WritesNclx()
    {
        var box = new ColourInformationBox
        {
            ColourPrimaries = 1,
            TransferCharacteristics = 13,
            MatrixCoefficients = 6,
            FullRangeFlag = true,
            Reserved = 0x2A,
        };

        var data = Serialize(box);

        Assert.Equal(19, data.Length);
        Assert.Equal("colr", System.Text.Encoding.ASCII.GetString(data, 4, 4));
        Assert.Equal("nclx", System.Text.Encoding.ASCII.GetString(data, 8, 4));
        Assert.Equal([0x00, 0x01, 0x00, 0x0D, 0x00, 0x06, 0xAA], data[12..19]);
    }

    [Fact(DisplayName = "ColourInformationBox写入nclc时不带范围字节")]
    public void ToBuffer_Nclc_WritesWithoutRangeByte()
    {
        var box = new ColourInformationBox
        {
            ColourType = "nclc",
            ColourPrimaries = 5,
            TransferCharacteristics = 6,
            MatrixCoefficients = 1,
        };

        var data = Serialize(box);

        Assert.Equal(18, data.Length);
        Assert.Equal("nclc", System.Text.Encoding.ASCII.GetString(data, 8, 4));
        Assert.Equal([0x00, 0x05, 0x00, 0x06, 0x00, 0x01], data[12..18]);
    }

    [Fact(DisplayName = "ColourInformationBox写入ICC配置文件")]
    public void ToBuffer_Prof_WritesIccProfile()
    {
        Byte[] profile = [0x00, 0x01, 0x02, 0x03];
        var box = new ColourInformationBox
        {
            ColourType = "prof",
            ICCProfile = profile,
        };

        var data = Serialize(box);

        Assert.Equal(16, data.Length);
        Assert.Equal("prof", System.Text.Encoding.ASCII.GetString(data, 8, 4));
        Assert.Equal(profile, data[12..16]);
    }

    private static Byte[] Serialize(ColourInformationBox box)
    {
        var buffer = new Byte[64];
        var writer = new Fmp4MessagePackWriter(buffer);
        box.ToBuffer(ref writer);
        return writer.FlushAndGetArray();
    }
}

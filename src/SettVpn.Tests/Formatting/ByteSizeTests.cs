using SettVpn.Domain.Formatting;

namespace SettVpn.Tests.Formatting;

public sealed class ByteSizeTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1572864, "1.5 MB")]
    [InlineData(3221225472, "3.0 GB")]
    public void Formats_with_powershell_thresholds(long bytes, string expected)
    {
        Assert.Equal(expected, ByteSize.Format(bytes));
    }
}

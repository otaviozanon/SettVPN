using System.Buffers.Binary;
using System.Text;
using SettVpn.Infrastructure.GeoIp;

namespace SettVpn.Tests.GeoIp;

public sealed class GeoIpDatabaseTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"settvpn-geoip-{Guid.NewGuid():N}");
    private readonly string _path;

    public GeoIpDatabaseTests()
    {
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "geoip.bin");
    }

    [Fact]
    public void Finds_country_codes_with_binary_search()
    {
        WriteRecords(
            ("1.0.0.0", "1.255.255.255", "US"),
            ("2.0.0.0", "2.0.0.255", "ZZ"),
            ("8.8.8.0", "8.8.8.255", "BR"));

        var database = GeoIpDatabase.Load(_path);

        Assert.NotNull(database);
        Assert.Equal("US", database.GetCountryCode("1.2.3.4"));
        Assert.Equal("BR", database.GetCountryCode("8.8.8.8"));
        Assert.Equal(string.Empty, database.GetCountryCode("2.0.0.1"));
        Assert.Equal(string.Empty, database.GetCountryCode("9.9.9.9"));
        Assert.Equal(string.Empty, database.GetCountryCode("2001:db8::1"));
        Assert.Equal(string.Empty, database.GetCountryCode("not-an-ip"));
    }

    [Fact]
    public void Rejects_missing_or_malformed_files()
    {
        Assert.Null(GeoIpDatabase.Load(_path));
        Assert.Null(GeoIpDatabase.Load(null));

        File.WriteAllBytes(_path, new byte[9]);
        Assert.Null(GeoIpDatabase.Load(_path));
    }

    private void WriteRecords(params (string Start, string End, string Code)[] records)
    {
        var data = new byte[records.Length * 10];
        for (var i = 0; i < records.Length; i++)
        {
            var offset = i * 10;
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset, 4), Numeric(records[i].Start));
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset + 4, 4), Numeric(records[i].End));
            Encoding.ASCII.GetBytes(records[i].Code).CopyTo(data, offset + 8);
        }

        File.WriteAllBytes(_path, data);
    }

    private static uint Numeric(string ip)
    {
        var bytes = System.Net.IPAddress.Parse(ip).GetAddressBytes();
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

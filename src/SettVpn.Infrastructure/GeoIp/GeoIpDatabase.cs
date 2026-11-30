using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SettVpn.Infrastructure.GeoIp;

/// <summary>
/// Port of Initialize-GeoIpData/Get-CountryCodeOffline. File format: 10 bytes per
/// record, start(4 LE) end(4 LE) countryCode(2 ASCII).
/// </summary>
public sealed class GeoIpDatabase
{
    private readonly byte[] _data;

    private GeoIpDatabase(byte[] data)
    {
        _data = data;
    }

    public static GeoIpDatabase? Load(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        try
        {
            var data = File.ReadAllBytes(path);
            if (data.Length < 10 || data.Length % 10 != 0)
            {
                return null;
            }

            return new GeoIpDatabase(data);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public string GetCountryCode(string? ipAddress)
    {
        if (!IPAddress.TryParse(ipAddress, out var address) || address.AddressFamily != AddressFamily.InterNetwork)
        {
            return string.Empty;
        }

        var bytes = address.GetAddressBytes();
        var numeric = ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
        var count = _data.Length / 10;
        var low = 0;
        var high = count - 1;

        while (low <= high)
        {
            var middle = (int)(((long)low + high) / 2);
            var offset = middle * 10;
            var start = BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(offset, 4));
            var end = BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(offset + 4, 4));

            if (numeric < start)
            {
                high = middle - 1;
            }
            else if (numeric > end)
            {
                low = middle + 1;
            }
            else
            {
                var code = Encoding.ASCII.GetString(_data, offset + 8, 2);
                return code == "ZZ" ? string.Empty : code;
            }
        }

        return string.Empty;
    }
}

using System.Text;
using System.Text.Json.Nodes;

namespace SettVpn.Infrastructure.Xray;

/// <summary>Writes the document produced by XrayConfigBuilder, compressed like ConvertTo-Json -Compress.</summary>
public static class XrayConfigWriter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static void Write(string path, JsonObject config)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, config.ToJsonString(), Utf8NoBom);
    }
}

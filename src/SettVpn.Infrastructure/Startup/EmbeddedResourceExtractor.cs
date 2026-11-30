using System.Reflection;
using System.Security.Cryptography;

namespace SettVpn.Infrastructure.Startup;

/// <summary>
/// Port of the launcher's ExtractTo: compare SHA-256 before overwriting, because the
/// extracted binary runs elevated and a swapped file at rest must not pass.
/// </summary>
public static class EmbeddedResourceExtractor
{
    public static bool Extract(Assembly assembly, string resourceSuffix, string destinationPath)
    {
        try
        {
            var resource = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase));
            if (resource is null)
            {
                return false;
            }

            using var stream = assembly.GetManifestResourceStream(resource);
            return stream is not null && ExtractStream(stream, destinationPath);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool ExtractStream(Stream source, string destinationPath)
    {
        using var buffered = new MemoryStream();
        source.CopyTo(buffered);
        var data = buffered.ToArray();
        var expected = Convert.ToBase64String(SHA256.HashData(data));

        if (File.Exists(destinationPath))
        {
            try
            {
                using var existing = File.OpenRead(destinationPath);
                var actual = Convert.ToBase64String(SHA256.HashData(existing));
                if (string.Equals(actual, expected, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            catch (Exception)
            {
                // Unreadable existing file: rewrite it.
            }
        }

        var directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(destinationPath, data);
        return true;
    }
}

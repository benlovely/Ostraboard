using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace SQLBI.Whiteboard;

internal static class EmbeddedAssets
{
    private static readonly Assembly MainAssembly = typeof(EmbeddedAssets).Assembly;

    public static string ReadUtf8Text(string fileName) =>
        ReadText(OpenMainResource(fileName), static stream =>
        {
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        });

    public static byte[] ReadLocalizedRtf(string baseName, CultureInfo? culture = null) =>
        ReadBytes(OpenLocalizedResource($"{baseName}.rtf", culture ?? CultureInfo.CurrentUICulture));

    public static byte[] ReadRtf(string fileName) =>
        ReadBytes(OpenMainResource(fileName));

    private static string ReadText(Stream stream, Func<Stream, string> read)
    {
        using (stream)
        {
            return read(stream);
        }
    }

    private static byte[] ReadBytes(Stream stream)
    {
        using (stream)
        {
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
    }

    private static Stream OpenMainResource(string fileName)
    {
        if (TryOpenFromAssembly(MainAssembly, fileName, out var stream))
        {
            return stream;
        }

        throw new InvalidOperationException($"Missing embedded resource '{fileName}'.");
    }

    private static Stream OpenLocalizedResource(string fileName, CultureInfo culture)
    {
        if (TryOpenLocalizedResource(fileName, culture, out var stream))
        {
            return stream;
        }

        throw new InvalidOperationException($"Missing embedded resource '{fileName}' for culture '{culture.Name}'.");
    }

    private static bool TryOpenLocalizedResource(string fileName, CultureInfo culture, out Stream stream)
    {
        foreach (var current in CultureChain(culture))
        {
            if (current.Name is "en" or "en-US")
            {
                if (TryOpenFromAssembly(MainAssembly, fileName, out stream))
                {
                    return true;
                }

                continue;
            }

            var localizedFileName = LocalizedFileName(fileName, current.Name);
            if (TryOpenFromSatellite(localizedFileName, fileName, current, out stream))
            {
                return true;
            }
        }

        stream = Stream.Null;
        return false;
    }

    private static IEnumerable<CultureInfo> CultureChain(CultureInfo culture)
    {
        for (var current = culture; !Equals(current, CultureInfo.InvariantCulture); current = current.Parent)
        {
            yield return current;
        }
    }

    private static bool TryOpenFromSatellite(
        string localizedFileName,
        string neutralFileName,
        CultureInfo culture,
        out Stream stream)
    {
        stream = Stream.Null;
        try
        {
            var satellite = MainAssembly.GetSatelliteAssembly(culture);
            if (TryOpenFromAssembly(satellite, localizedFileName, out stream))
            {
                return true;
            }

            // SDK satellite embedding often keeps the neutral manifest name (Shortcuts.rtf).
            return TryOpenFromAssembly(satellite, neutralFileName, out stream);
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }

    private static bool TryOpenFromAssembly(Assembly assembly, string fileName, out Stream stream)
    {
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith($".{fileName}", StringComparison.Ordinal));
        if (resourceName is null)
        {
            stream = Stream.Null;
            return false;
        }

        stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource '{fileName}'.");
        return true;
    }

    private static string LocalizedFileName(string fileName, string cultureName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        return $"{stem}.{cultureName}{extension}";
    }
}
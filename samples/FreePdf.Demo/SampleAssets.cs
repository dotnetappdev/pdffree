using System.Reflection;

namespace FreePdf.Demo;

/// <summary>Files the samples use: the logo, photo, and the samples' own source code.</summary>
public sealed class SampleAssets(HttpClient http)
{
    private readonly Dictionary<string, byte[]> _files = new();

    public async Task<byte[]> GetAsync(string path)
    {
        if (!_files.TryGetValue(path, out var bytes))
        {
            bytes = await http.GetByteArrayAsync(path);
            _files[path] = bytes;
        }

        return bytes;
    }

    /// <summary>True when Samples/ has a file of this name.</summary>
    public static bool Exists(string fileName) =>
        Assembly.GetExecutingAssembly().GetManifestResourceInfo("Samples." + fileName) != null;

    /// <summary>The source of a file in Samples/, embedded at build time.</summary>
    public static string Source(string fileName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Samples." + fileName)
            ?? throw new InvalidOperationException($"No embedded sample named {fileName}.");
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd();
        // Hide the demo's own plumbing (the namespace and the class wrapper's options) only.
        return text.Replace("\r\n", "\n").Trim();
    }
}

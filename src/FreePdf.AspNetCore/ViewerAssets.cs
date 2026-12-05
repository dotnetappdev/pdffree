using System;
using System.IO;
using System.Reflection;

namespace FreePdf.AspNetCore
{
    /// <summary>The script and stylesheet of the <c>&lt;pdf-viewer&gt;</c> tag helper, embedded in this assembly.</summary>
    internal static class ViewerAssets
    {
        private static readonly Lazy<byte[]> Script = new Lazy<byte[]>(() => Read("viewer.js"));
        private static readonly Lazy<byte[]> Style = new Lazy<byte[]>(() => Read("viewer.css"));

        /// <summary>Changes with each package version, so browsers can cache the files for a long time.</summary>
        public static string Version { get; } =
            typeof(ViewerAssets).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "1";

        /// <summary>The file's bytes and content type, or null for any other name.</summary>
        public static (byte[] Content, string ContentType)? Get(string name) => name switch
        {
            "viewer.js" => (Script.Value, "text/javascript; charset=utf-8"),
            "viewer.css" => (Style.Value, "text/css; charset=utf-8"),
            _ => null,
        };

        private static byte[] Read(string name)
        {
            using var stream = typeof(ViewerAssets).Assembly.GetManifestResourceStream("FreePdf.AspNetCore." + name)
                ?? throw new InvalidOperationException($"The embedded {name} is missing.");
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        }
    }
}

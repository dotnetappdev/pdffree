using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>
    /// The TrueType fonts shipped inside this package: the Liberation fonts 2.1.5 (Sans, Serif and
    /// Mono, each in four styles), licensed under the SIL Open Font License 1.1. They have the same
    /// metrics as Arial/Helvetica, Times New Roman and Courier New.
    /// </summary>
    public static class BundledFonts
    {
        /// <summary>The names that <see cref="Load"/> accepts, such as <c>LiberationSans-Bold</c>.</summary>
        public static IReadOnlyList<string> Names { get; } = new[]
        {
            "LiberationSans-Regular", "LiberationSans-Bold", "LiberationSans-Italic", "LiberationSans-BoldItalic",
            "LiberationSerif-Regular", "LiberationSerif-Bold", "LiberationSerif-Italic", "LiberationSerif-BoldItalic",
            "LiberationMono-Regular", "LiberationMono-Bold", "LiberationMono-Italic", "LiberationMono-BoldItalic",
        };

        /// <summary>Returns a fresh copy of a bundled font file (unmodified TrueType bytes).</summary>
        /// <exception cref="ArgumentException">The name is not one of <see cref="Names"/>.</exception>
        public static byte[] Load(string name) =>
            TryLoad(name) ?? throw new ArgumentException($"There is no bundled font called '{name}'.", nameof(name));

        internal static byte[]? TryLoad(string name)
        {
            using var stream = typeof(BundledFonts).Assembly.GetManifestResourceStream($"FreePdf.Fonts.{name}.ttf.gz");
            if (stream == null)
            {
                return null;
            }

            using var gz = new GZipStream(stream, CompressionMode.Decompress);
            using var ms = new MemoryStream();
            gz.CopyTo(ms);
            return ms.ToArray();
        }
    }
}

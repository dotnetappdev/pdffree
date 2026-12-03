using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>
    /// Substitutes for fonts that are not embedded, including the 14 standard PDF fonts, using the
    /// bundled Liberation fonts (metric-compatible with Helvetica/Arial, Times and Courier).
    /// </summary>
    internal static class StandardFonts
    {
        private static readonly ConcurrentDictionary<string, TrueTypeFont?> Cache = new ConcurrentDictionary<string, TrueTypeFont?>();

        /// <summary>Picks and loads a substitute font for a PDF font name and descriptor.</summary>
        public static TrueTypeFont? GetSubstitute(string? baseFont, int flags, double weight, double italicAngle)
        {
            var name = Normalise(baseFont);
            var family = "Sans";
            if ((flags & 1) != 0 || Contains(name, "courier", "mono", "consol", "typewriter", "fixed", "lucidaconsole"))
            {
                family = "Mono";
            }
            else if (!Contains(name, "sans", "arial", "helvetica", "verdana", "tahoma", "calibri", "segoe", "gothic", "frutiger", "univers")
                && (Contains(name, "times", "roman", "serif", "georgia", "garamond", "palatino", "cambria", "minion", "bookman", "century", "baskerville", "caslon", "didot", "bodoni", "cmr", "cmbx", "cmti", "nimbusrom", "utopia", "charter")
                    || (flags & 2) != 0))
            {
                family = "Serif";
            }

            var bold = weight >= 600 || (flags & 0x40000) != 0 || Contains(name, "bold", "black", "heavy", "semibold", "demi", "cmbx");
            var italic = (flags & 64) != 0 || Math.Abs(italicAngle) > 0.5 || Contains(name, "italic", "oblique", "cmti", "cmsl") || name.EndsWith("it", StringComparison.Ordinal);

            var style = bold && italic ? "BoldItalic" : bold ? "Bold" : italic ? "Italic" : "Regular";
            return Load($"Liberation{family}-{style}");
        }

        /// <summary>Whether the name is one of the 14 standard fonts (or a common alias).</summary>
        public static bool IsStandard14(string? baseFont)
        {
            var n = Normalise(baseFont);
            return Contains(n, "helvetica", "arial", "times", "courier", "symbol", "zapfdingbats");
        }

        public static bool IsSymbolic14(string? baseFont)
        {
            var n = Normalise(baseFont);
            return Contains(n, "symbol", "zapfdingbats", "dingbats");
        }

        private static TrueTypeFont? Load(string file) => Cache.GetOrAdd(file, f =>
        {
            using var stream = typeof(StandardFonts).Assembly.GetManifestResourceStream($"FreePdf.Fonts.{f}.ttf.gz");
            if (stream == null)
            {
                return null;
            }

            using var gz = new GZipStream(stream, CompressionMode.Decompress);
            using var ms = new MemoryStream();
            gz.CopyTo(ms);
            return TrueTypeFont.Load(ms.ToArray()) as TrueTypeFont;
        });

        private static string Normalise(string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            var plus = name!.IndexOf('+');
            if (plus == 6)
            {
                name = name.Substring(7);
            }

            var chars = new System.Text.StringBuilder(name.Length);
            foreach (var c in name)
            {
                if (char.IsLetterOrDigit(c))
                {
                    chars.Append(char.ToLowerInvariant(c));
                }
            }

            return chars.ToString();
        }

        private static bool Contains(string name, params string[] parts)
        {
            foreach (var p in parts)
            {
                if (name.IndexOf(p, StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

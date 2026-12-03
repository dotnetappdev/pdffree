using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>Adobe Glyph List: glyph names to Unicode, plus the uniXXXX / uXXXXX conventions.</summary>
    internal static class GlyphList
    {
        private static readonly Lazy<(Dictionary<string, string> ToUnicode, Dictionary<int, string> ToName)> Data =
            new Lazy<(Dictionary<string, string>, Dictionary<int, string>)>(Load);

        /// <summary>The Unicode text for a glyph name, or null.</summary>
        public static string? ToUnicode(string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            if (Data.Value.ToUnicode.TryGetValue(name!, out var text))
            {
                return text;
            }

            // "a.sc", "f_f_i", "uni0041", "u1F600".
            var dot = name!.IndexOf('.');
            if (dot > 0)
            {
                return ToUnicode(name.Substring(0, dot));
            }

            if (name.IndexOf('_') > 0)
            {
                var sb = new StringBuilder();
                foreach (var part in name.Split('_'))
                {
                    var t = ToUnicode(part);
                    if (t == null)
                    {
                        return null;
                    }

                    sb.Append(t);
                }

                return sb.ToString();
            }

            if (name.StartsWith("uni", StringComparison.Ordinal) && name.Length >= 7 && (name.Length - 3) % 4 == 0)
            {
                var sb = new StringBuilder();
                for (var i = 3; i < name.Length; i += 4)
                {
                    if (!int.TryParse(name.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var cp))
                    {
                        return null;
                    }

                    sb.Append((char)cp);
                }

                return sb.ToString();
            }

            if (name[0] == 'u' && name.Length >= 5 && name.Length <= 7
                && int.TryParse(name.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code)
                && code <= 0x10FFFF)
            {
                return char.ConvertFromUtf32(code);
            }

            return null;
        }

        /// <summary>A glyph name for a code point (AGL name, or uniXXXX).</summary>
        public static string NameFor(int codePoint)
            => Data.Value.ToName.TryGetValue(codePoint, out var name) ? name : (codePoint <= 0xFFFF ? "uni" + codePoint.ToString("X4", CultureInfo.InvariantCulture) : "u" + codePoint.ToString("X", CultureInfo.InvariantCulture));

        private static (Dictionary<string, string>, Dictionary<int, string>) Load()
        {
            var toUnicode = new Dictionary<string, string>(StringComparer.Ordinal);
            var toName = new Dictionary<int, string>();
            using var stream = typeof(GlyphList).Assembly.GetManifestResourceStream("FreePdf.Fonts.glyphlist.txt.gz");
            if (stream == null)
            {
                return (toUnicode, toName);
            }

            using var gz = new GZipStream(stream, CompressionMode.Decompress);
            using var reader = new StreamReader(gz, Encoding.ASCII);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                var semi = line.IndexOf(';');
                if (semi <= 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                var name = line.Substring(0, semi);
                var sb = new StringBuilder();
                foreach (var hex in line.Substring(semi + 1).Split(' '))
                {
                    if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var cp))
                    {
                        sb.Append((char)cp);
                    }
                }

                var text = sb.ToString();
                toUnicode[name] = text;
                if (text.Length == 1 && !toName.ContainsKey(text[0]))
                {
                    toName[text[0]] = name;
                }
            }

            return (toUnicode, toName);
        }
    }
}

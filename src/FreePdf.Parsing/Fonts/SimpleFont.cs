using System;
using System.Collections.Generic;
using FreePdf.Parsing.Graphics;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>Type1, MMType1 and TrueType fonts: single-byte codes with an encoding.</summary>
    internal sealed class SimpleFont : PdfFont
    {
        private readonly string?[] _names = new string?[256];
        private readonly bool _hasEncoding;
        private readonly bool _symbolic;
        private readonly bool _isTrueType;
        private readonly int _firstChar;
        private readonly double[]? _widths;
        private readonly double _missingWidth;

        public SimpleFont(PdfDictionary dict)
            : base(dict)
        {
            _isTrueType = dict.GetName("Subtype") == "TrueType";
            var descriptor = dict.GetDictionary("FontDescriptor");
            var flags = descriptor?.GetInt("Flags") ?? 0;
            _symbolic = (flags & 4) != 0 || StandardFonts.IsSymbolic14(BaseFont);
            _missingWidth = (descriptor?.GetNumber("MissingWidth") ?? 0) / 1000.0;

            Program = LoadProgram(descriptor, out var embedded);
            IsEmbedded = embedded && Program != null;
            if (Program == null)
            {
                Program = StandardFonts.GetSubstitute(BaseFont, flags, descriptor?.GetNumber("FontWeight") ?? 400, descriptor?.GetNumber("ItalicAngle") ?? 0);
            }

            _firstChar = dict.GetInt("FirstChar");
            if (dict.GetArray("Widths") is PdfArray widths && widths.Count > 0)
            {
                _widths = new double[widths.Count];
                for (var i = 0; i < widths.Count; i++)
                {
                    _widths[i] = widths.GetNumber(i) / 1000.0;
                }
            }

            _hasEncoding = ReadEncoding(dict);
        }

        public override IReadOnlyList<CharCode> Decode(byte[] bytes)
        {
            var result = new CharCode[bytes.Length];
            for (var i = 0; i < bytes.Length; i++)
            {
                result[i] = new CharCode(bytes[i], 1, bytes[i]);
            }

            return result;
        }

        public override double GetWidth(CharCode code)
        {
            var c = (int)code.Code;
            if (_widths != null)
            {
                var i = c - _firstChar;
                return i >= 0 && i < _widths.Length ? _widths[i] : _missingWidth;
            }

            // No /Widths (standard 14 fonts): use the program's metrics.
            var gid = GlyphId(c);
            if (Program != null && gid >= 0)
            {
                var advance = Program.AdvanceWidth(gid);
                if (advance >= 0)
                {
                    return advance * Program.FontMatrix.A;
                }
            }

            return _missingWidth > 0 ? _missingWidth : 0.5;
        }

        internal override string? GetUnicodeFallback(CharCode code)
        {
            var name = _names[code.Code];
            var text = GlyphList.ToUnicode(name);
            if (text != null)
            {
                return text;
            }

            if (name == null && !_hasEncoding && Program is Type1Font t1 && GlyphList.ToUnicode(t1.EncodingName((int)code.Code)) is string builtIn)
            {
                return builtIn;
            }

            var c = (char)code.Code;
            return c >= 0x20 && c != 0x7F ? c.ToString() : null;
        }

        internal override PdfPath? BuildGlyphPath(CharCode code)
        {
            if (Program == null)
            {
                return null;
            }

            var gid = GlyphId((int)code.Code);
            var target = IsEmbedded || _widths == null ? -1 : GetWidth(code);
            return ToTextSpace(Program, gid, target);
        }

        private int GlyphId(int code)
        {
            var program = Program!;
            var name = _names[code];

            if (program is TrueTypeFont tt)
            {
                if (_symbolic || !_hasEncoding || name == null)
                {
                    var g = tt.GlyphIdForCode(code);
                    if (g > 0)
                    {
                        return g;
                    }
                }

                if (name != null)
                {
                    var g = tt.GlyphIdForName(name);
                    if (g > 0 && !IsEmbedded)
                    {
                        return g;
                    }

                    var unicode = GlyphList.ToUnicode(name);
                    if (unicode != null && unicode.Length == 1)
                    {
                        var u = tt.GlyphIdForUnicode(unicode[0]);
                        if (u > 0)
                        {
                            return u;
                        }
                    }

                    if (g > 0)
                    {
                        return g;
                    }

                    var mac = Array.IndexOf(EncodingTables.MacRoman, name);
                    if (mac >= 0 && tt.GlyphIdForMacCode(mac) is int m && m > 0)
                    {
                        return m;
                    }
                }

                var direct = tt.GlyphIdForUnicode(code);
                if (direct > 0)
                {
                    return direct;
                }

                // Subset fonts without a usable cmap often map codes straight to glyph ids.
                return IsEmbedded && code < tt.GlyphCount ? code : -1;
            }

            // Type 1 / CFF.
            if (name != null)
            {
                var g = program.GlyphIdForName(name);
                if (g >= 0)
                {
                    return g;
                }

                var unicode = GlyphList.ToUnicode(name);
                if (unicode != null && unicode.Length == 1)
                {
                    g = program.GlyphIdForUnicode(unicode[0]);
                    if (g >= 0)
                    {
                        return g;
                    }
                }
            }

            return program.GlyphIdForCode(code);
        }

        private bool ReadEncoding(PdfDictionary dict)
        {
            var encoding = dict.Get("Encoding");
            string?[]? baseTable = null;
            var explicitEncoding = encoding != null;
            PdfArray? differences = null;

            if (encoding is PdfName name)
            {
                baseTable = TableFor(name.Value);
            }
            else if (encoding is PdfDictionary ed)
            {
                if (ed.GetName("BaseEncoding") is string baseName)
                {
                    baseTable = TableFor(baseName);
                }

                differences = ed.GetArray("Differences");
            }

            if (baseTable == null)
            {
                // Implicit base: the font's built-in encoding for embedded Type1/CFF and symbolic fonts,
                // otherwise StandardEncoding.
                var useBuiltIn = (IsEmbedded && !_isTrueType) || _symbolic;
                baseTable = useBuiltIn ? null : EncodingTables.Standard;
                if (_isTrueType && !_symbolic && !explicitEncoding)
                {
                    baseTable = EncodingTables.WinAnsi;
                }
            }

            if (baseTable != null)
            {
                Array.Copy(baseTable, _names, 256);
            }

            if (differences != null)
            {
                var code = 0;
                foreach (var item in differences)
                {
                    if (item is PdfNumber n)
                    {
                        code = n.IntValue;
                    }
                    else if (item is PdfName glyph && code >= 0 && code < 256)
                    {
                        _names[code++] = glyph.Value;
                    }
                }
            }

            return baseTable != null || differences != null;
        }

        private static string?[]? TableFor(string name) => name switch
        {
            "WinAnsiEncoding" => EncodingTables.WinAnsi,
            "MacRomanEncoding" => EncodingTables.MacRoman,
            "StandardEncoding" => EncodingTables.Standard,
            "PDFDocEncoding" => EncodingTables.WinAnsi,
            _ => null,
        };
    }
}

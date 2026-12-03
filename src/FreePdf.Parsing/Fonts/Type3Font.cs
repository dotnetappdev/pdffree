using System.Collections.Generic;
using FreePdf.Parsing.Graphics;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>Type 3 fonts: each glyph is a small content stream.</summary>
    internal sealed class Type3Font : PdfFont
    {
        private readonly string?[] _names = new string?[256];
        private readonly int _firstChar;
        private readonly double[]? _widths;

        public Type3Font(PdfDictionary dict)
            : base(dict)
        {
            FontMatrix = PdfMatrix.FromArray(dict.GetArray("FontMatrix"));
            CharProcs = dict.GetDictionary("CharProcs");
            Resources = dict.GetDictionary("Resources");
            IsEmbedded = true;
            _firstChar = dict.GetInt("FirstChar");
            if (dict.GetArray("Widths") is PdfArray widths)
            {
                _widths = widths.ToNumbers();
            }

            if (dict.GetDictionary("Encoding")?.GetArray("Differences") is PdfArray differences)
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
        }

        public override bool IsType3 => true;

        public PdfMatrix FontMatrix { get; }

        public PdfDictionary? CharProcs { get; }

        public PdfDictionary? Resources { get; }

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
            var i = (int)code.Code - _firstChar;
            var w = _widths != null && i >= 0 && i < _widths.Length ? _widths[i] : 0;
            return w * FontMatrix.A;
        }

        /// <summary>The glyph procedure for a code, or null.</summary>
        public PdfStream? GetCharProc(CharCode code)
        {
            var name = _names[code.Code];
            return name != null ? CharProcs?.GetStream(name) : null;
        }

        internal override string? GetUnicodeFallback(CharCode code)
            => GlyphList.ToUnicode(_names[code.Code]) ?? (code.Code >= 0x20 ? ((char)code.Code).ToString() : null);

        // Type 3 glyphs are drawn by running their procedures, not as outlines.
        internal override PdfPath? BuildGlyphPath(CharCode code) => null;
    }
}

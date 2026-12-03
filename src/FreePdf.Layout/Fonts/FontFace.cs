using System.Threading;

namespace FreePdf.Layout.Fonts
{
    /// <summary>One loaded font file (a family in one weight and style).</summary>
    internal sealed class FontFace
    {
        private static int _nextId;

        public FontFace(string family, TrueTypeFile file)
        {
            Family = family;
            File = file;
            Id = Interlocked.Increment(ref _nextId);
            var upm = (double)file.UnitsPerEm;
            Ascent = file.Ascent / upm;
            Descent = file.Descent / upm;
            UnderlinePosition = file.UnderlinePosition / upm;
            UnderlineThickness = file.UnderlineThickness / upm;
            StrikeoutPosition = file.StrikeoutPosition / upm;
            StrikeoutThickness = file.StrikeoutSize / upm;
        }

        public int Id { get; }

        public string Family { get; }

        public TrueTypeFile File { get; }

        public bool Bold => File.IsBold;

        public bool Italic => File.IsItalic;

        /// <summary>Ascent above the baseline, as a fraction of the font size.</summary>
        public double Ascent { get; }

        /// <summary>Descent below the baseline (negative), as a fraction of the font size.</summary>
        public double Descent { get; }

        public double UnderlinePosition { get; }

        public double UnderlineThickness { get; }

        public double StrikeoutPosition { get; }

        public double StrikeoutThickness { get; }

        public int GlyphId(int codePoint) => File.GlyphId(codePoint);

        /// <summary>Advance width in thousandths of an em, as written to the PDF's /W array.</summary>
        public double Advance1000(int glyphId) => File.Advance(glyphId) * 1000.0 / File.UnitsPerEm;

        /// <summary>Pair kerning in thousandths of an em.</summary>
        public double Kerning1000(int left, int right) => File.Kerning(left, right) * 1000.0 / File.UnitsPerEm;
    }
}

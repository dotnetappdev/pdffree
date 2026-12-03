using FreePdf.Parsing.Graphics;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>A parsed font program that can produce glyph outlines.</summary>
    internal interface IGlyphSource
    {
        /// <summary>Maps glyph-program units to text space (1/1000 em scale is typical).</summary>
        PdfMatrix FontMatrix { get; }

        int GlyphCount { get; }

        /// <summary>Outline of a glyph in font units, or null if it does not exist.</summary>
        PdfPath? GetGlyph(int glyphId);

        /// <summary>Glyph id for a PostScript glyph name, or -1.</summary>
        int GlyphIdForName(string name);

        /// <summary>Glyph id for a Unicode code point via the font's own cmap, or -1.</summary>
        int GlyphIdForUnicode(int codePoint);

        /// <summary>Glyph id for a single-byte code via the font's own built-in encoding or symbol cmap, or -1.</summary>
        int GlyphIdForCode(int code);

        /// <summary>Glyph id for a CID (CID-keyed fonts), or -1.</summary>
        int GlyphIdForCid(int cid);

        /// <summary>Advance width in font units, or -1 if unknown.</summary>
        double AdvanceWidth(int glyphId);
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using FreePdf.Parsing.Graphics;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>One character code read from a string shown with a font.</summary>
    public readonly struct CharCode
    {
        internal CharCode(uint code, int length, int cid)
        {
            Code = code;
            Length = length;
            Cid = cid;
        }

        /// <summary>The code value.</summary>
        public uint Code { get; }

        /// <summary>Number of bytes in the string.</summary>
        public int Length { get; }

        /// <summary>CID for composite fonts; equals the code for simple fonts.</summary>
        public int Cid { get; }
    }

    /// <summary>A font resource: decodes strings into codes, and gives widths, Unicode text and glyph outlines.</summary>
    public abstract class PdfFont
    {
        private static readonly ConditionalWeakTable<PdfDictionary, PdfFont> FontCache = new ConditionalWeakTable<PdfDictionary, PdfFont>();
        private readonly Dictionary<long, PdfPath?> _glyphCache = new Dictionary<long, PdfPath?>();

        internal PdfFont(PdfDictionary dictionary)
        {
            Dictionary = dictionary;
            BaseFont = dictionary.GetName("BaseFont") ?? string.Empty;
            if (dictionary.GetStream("ToUnicode") is PdfStream toUnicode)
            {
                try
                {
                    ToUnicodeMap = CMap.Parse(toUnicode.GetData());
                }
                catch (Exception ex) when (ex is FormatException || ex is IndexOutOfRangeException)
                {
                    ToUnicodeMap = null;
                }
            }
        }

        /// <summary>The font dictionary.</summary>
        public PdfDictionary Dictionary { get; }

        /// <summary>The PostScript name of the font.</summary>
        public string BaseFont { get; }

        /// <summary>Whether text is laid out vertically.</summary>
        public virtual bool IsVertical => false;

        /// <summary>Whether this is a Type 3 font (glyphs are content streams).</summary>
        public virtual bool IsType3 => false;

        /// <summary>Whether the font program is embedded in the PDF (false means a substitute is used).</summary>
        public bool IsEmbedded { get; protected set; }

        internal CMap? ToUnicodeMap { get; }

        internal IGlyphSource? Program { get; set; }

        /// <summary>Creates (or returns the cached) font for a font dictionary.</summary>
        public static PdfFont Create(PdfDictionary dictionary)
        {
            lock (FontCache)
            {
                if (FontCache.TryGetValue(dictionary, out var font))
                {
                    return font;
                }

                font = dictionary.GetName("Subtype") switch
                {
                    "Type0" => new Type0Font(dictionary),
                    "Type3" => new Type3Font(dictionary),
                    _ => new SimpleFont(dictionary),
                };
                FontCache.Add(dictionary, font);
                return font;
            }
        }

        /// <summary>Splits a string into character codes.</summary>
        public abstract IReadOnlyList<CharCode> Decode(byte[] bytes);

        /// <summary>Horizontal advance in text space units (1 = font size).</summary>
        public abstract double GetWidth(CharCode code);

        /// <summary>Unicode text for a code, or null if unknown.</summary>
        public string? GetUnicode(CharCode code)
        {
            var fromMap = ToUnicodeMap?.ToUnicode(code.Code, code.Length);
            return fromMap ?? GetUnicodeFallback(code);
        }

        /// <summary>Glyph outline in text space (1 = font size), or null when the glyph has no outline.</summary>
        public PdfPath? GetGlyphPath(CharCode code)
        {
            var key = ((long)code.Length << 32) | code.Code;
            lock (_glyphCache)
            {
                if (!_glyphCache.TryGetValue(key, out var path))
                {
                    path = BuildGlyphPath(code);
                    _glyphCache[key] = path;
                }

                return path;
            }
        }

        internal abstract string? GetUnicodeFallback(CharCode code);

        internal abstract PdfPath? BuildGlyphPath(CharCode code);

        /// <summary>Loads the embedded font program described by a font descriptor.</summary>
        internal static IGlyphSource? LoadProgram(PdfDictionary? descriptor, out bool embedded)
        {
            embedded = false;
            if (descriptor == null)
            {
                return null;
            }

            try
            {
                if (descriptor.GetStream("FontFile2") is PdfStream ff2)
                {
                    embedded = true;
                    return TrueTypeFont.Load(ff2.GetData());
                }

                if (descriptor.GetStream("FontFile3") is PdfStream ff3)
                {
                    embedded = true;
                    var data = ff3.GetData();
                    return ff3.Dictionary.GetName("Subtype") == "OpenType" || (data.Length > 4 && data[0] != 1)
                        ? TrueTypeFont.Load(data)
                        : CffFont.Load(data);
                }

                if (descriptor.GetStream("FontFile") is PdfStream ff1)
                {
                    embedded = true;
                    var data = ff1.GetData();
                    if (data.Length > 0 && data[0] == 1)
                    {
                        return CffFont.Load(data);
                    }

                    return Type1Font.Load(data, ff1.Dictionary.GetInt("Length1"));
                }
            }
            catch (Exception ex) when (ex is FormatException || ex is IndexOutOfRangeException || ex is ArgumentException || ex is OverflowException)
            {
                return null;
            }

            return null;
        }

        /// <summary>Transforms a program glyph into text space, optionally stretched to a target advance.</summary>
        internal static PdfPath? ToTextSpace(IGlyphSource program, int gid, double targetWidth = -1)
        {
            if (gid < 0 || !(program.GetGlyph(gid) is PdfPath glyph))
            {
                return null;
            }

            var m = program.FontMatrix;
            if (targetWidth > 0)
            {
                var advance = program.AdvanceWidth(gid);
                if (advance > 0)
                {
                    var natural = advance * m.A;
                    var ratio = targetWidth / natural;
                    if (ratio > 0.5 && ratio < 2 && Math.Abs(ratio - 1) > 0.01)
                    {
                        m = m.Multiply(PdfMatrix.Scale(ratio, 1));
                    }
                }
            }

            var path = new PdfPath();
            path.Append(glyph, m);
            return path;
        }
    }
}

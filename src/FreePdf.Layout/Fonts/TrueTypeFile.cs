using System;
using System.Collections.Generic;
using System.Text;

namespace FreePdf.Layout.Fonts
{
    /// <summary>The parts of a TrueType font that layout and embedding need.</summary>
    internal sealed class TrueTypeFile
    {
        private readonly Dictionary<string, (int Offset, int Length)> _tables = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
        private readonly Dictionary<int, int> _cmap = new Dictionary<int, int>();
        private readonly Dictionary<uint, short> _kerning = new Dictionary<uint, short>();
        private readonly ushort[] _advances;

        public TrueTypeFile(byte[] data)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            if (data.Length < 12)
            {
                throw new FormatException("The data is too short to be a font.");
            }

            var version = U32(0);
            if (version == 0x4F54544F)
            {
                throw new NotSupportedException("OpenType fonts with CFF outlines (.otf) are not supported yet; use a TrueType (.ttf) font.");
            }

            if (version == 0x74746366)
            {
                throw new NotSupportedException("Font collections (.ttc) are not supported; extract a single .ttf first.");
            }

            if (version != 0x00010000 && version != 0x74727565)
            {
                throw new FormatException("The data is not a TrueType font.");
            }

            var count = U16(4);
            for (var i = 0; i < count; i++)
            {
                var r = 12 + (i * 16);
                var tag = Encoding.ASCII.GetString(data, r, 4);
                var offset = (int)U32(r + 8);
                var length = (int)U32(r + 12);
                if (offset < 0 || length < 0 || (long)offset + length > data.Length)
                {
                    throw new FormatException($"The font's '{tag}' table lies outside the file.");
                }

                _tables[tag] = (offset, length);
            }

            foreach (var required in new[] { "head", "hhea", "hmtx", "maxp", "cmap", "loca", "glyf" })
            {
                if (!_tables.ContainsKey(required))
                {
                    throw new FormatException($"The font has no '{required}' table.");
                }
            }

            var head = _tables["head"].Offset;
            UnitsPerEm = Math.Max(16, (int)U16(head + 18));
            BBox = new[] { S16(head + 36), S16(head + 38), S16(head + 40), S16(head + 42) };
            MacStyle = U16(head + 44);
            LongLoca = S16(head + 50) == 1;

            GlyphCount = U16(_tables["maxp"].Offset + 4);

            var hhea = _tables["hhea"].Offset;
            Ascent = S16(hhea + 4);
            Descent = S16(hhea + 6);
            LineGap = S16(hhea + 8);
            var metrics = Math.Max(1, (int)U16(hhea + 34));

            _advances = new ushort[GlyphCount];
            var hmtx = _tables["hmtx"].Offset;
            ushort last = 0;
            for (var g = 0; g < GlyphCount; g++)
            {
                if (g < metrics)
                {
                    last = U16(hmtx + (g * 4));
                }

                _advances[g] = last;
            }

            CapHeight = (int)(Ascent * 0.7);
            Weight = (MacStyle & 1) != 0 ? 700 : 400;
            StrikeoutPosition = (int)(UnitsPerEm * 0.25);
            StrikeoutSize = UnitsPerEm / 20;
            if (_tables.TryGetValue("OS/2", out var os2) && os2.Length >= 78)
            {
                var o = os2.Offset;
                Weight = U16(o + 4);
                FsType = U16(o + 8);
                StrikeoutSize = S16(o + 26);
                StrikeoutPosition = S16(o + 28);
                Ascent = S16(o + 68);
                Descent = S16(o + 70);
                LineGap = S16(o + 72);
                if (U16(o) >= 2 && os2.Length >= 90)
                {
                    CapHeight = S16(o + 88);
                }
            }

            UnderlinePosition = -UnitsPerEm / 10;
            UnderlineThickness = UnitsPerEm / 20;
            if (_tables.TryGetValue("post", out var post) && post.Length >= 16)
            {
                ItalicAngle = (int)U32(post.Offset + 4) / 65536.0;
                UnderlinePosition = S16(post.Offset + 8);
                UnderlineThickness = S16(post.Offset + 10);
                IsFixedPitch = U32(post.Offset + 12) != 0;
            }

            ReadCmap();
            ReadKerning();
            ReadNames();
        }

        public byte[] Data { get; }

        public int UnitsPerEm { get; }

        public int GlyphCount { get; }

        public short[] BBox { get; }

        public int MacStyle { get; }

        public bool LongLoca { get; }

        public int Ascent { get; }

        public int Descent { get; }

        public int LineGap { get; }

        public int CapHeight { get; }

        public int Weight { get; }

        public int FsType { get; }

        public double ItalicAngle { get; }

        public int UnderlinePosition { get; }

        public int UnderlineThickness { get; }

        public int StrikeoutPosition { get; }

        public int StrikeoutSize { get; }

        public bool IsFixedPitch { get; }

        public bool IsBold => Weight >= 600 || (MacStyle & 1) != 0;

        public bool IsItalic => (MacStyle & 2) != 0 || Math.Abs(ItalicAngle) > 0.1;

        public string PostScriptName { get; private set; } = "Font";

        public string FamilyName { get; private set; } = "Font";

        public bool TryGetTable(string tag, out int offset, out int length)
        {
            if (_tables.TryGetValue(tag, out var t))
            {
                offset = t.Offset;
                length = t.Length;
                return true;
            }

            offset = length = 0;
            return false;
        }

        public IEnumerable<string> TableTags => _tables.Keys;

        public int GlyphId(int codePoint) => _cmap.TryGetValue(codePoint, out var g) && g < GlyphCount ? g : 0;

        public bool HasGlyph(int codePoint) => GlyphId(codePoint) != 0;

        public int Advance(int glyphId) => glyphId >= 0 && glyphId < _advances.Length ? _advances[glyphId] : 0;

        public int Kerning(int left, int right) => _kerning.TryGetValue(((uint)left << 16) | (uint)right, out var k) ? k : 0;

        public bool HasKerning => _kerning.Count > 0;

        /// <summary>Where glyph <paramref name="glyphId"/> lies in the glyf table.</summary>
        public (int Offset, int Length) GlyphLocation(int glyphId)
        {
            var loca = _tables["loca"].Offset;
            int start, end;
            if (LongLoca)
            {
                start = (int)U32(loca + (glyphId * 4));
                end = (int)U32(loca + ((glyphId + 1) * 4));
            }
            else
            {
                start = U16(loca + (glyphId * 2)) * 2;
                end = U16(loca + ((glyphId + 1) * 2)) * 2;
            }

            var glyf = _tables["glyf"];
            if (end < start || start < 0 || end > glyf.Length)
            {
                return (0, 0);
            }

            return (glyf.Offset + start, end - start);
        }

        public ushort U16(int o) => o >= 0 && o + 1 < Data.Length ? (ushort)((Data[o] << 8) | Data[o + 1]) : (ushort)0;

        public short S16(int o) => (short)U16(o);

        public uint U32(int o) => o >= 0 && o + 3 < Data.Length ? ((uint)Data[o] << 24) | ((uint)Data[o + 1] << 16) | ((uint)Data[o + 2] << 8) | Data[o + 3] : 0;

        private void ReadCmap()
        {
            var (cmap, length) = _tables["cmap"];
            var count = U16(cmap + 2);
            int best = -1, bestScore = -1;
            for (var i = 0; i < count; i++)
            {
                var r = cmap + 4 + (i * 8);
                var platform = U16(r);
                var encoding = U16(r + 2);
                var offset = cmap + (int)U32(r + 4);
                var format = U16(offset);
                var score = platform == 3 && encoding == 10 && format == 12 ? 4
                    : platform == 0 && format == 12 ? 3
                    : platform == 3 && encoding == 1 && format == 4 ? 2
                    : platform == 0 && format == 4 ? 1
                    : -1;
                if (score > bestScore && offset < cmap + length)
                {
                    best = offset;
                    bestScore = score;
                }
            }

            if (best < 0)
            {
                throw new FormatException("The font has no Unicode cmap.");
            }

            if (U16(best) == 4)
            {
                var segX2 = U16(best + 6);
                var ends = best + 14;
                var starts = ends + segX2 + 2;
                var deltas = starts + segX2;
                var ranges = deltas + segX2;
                for (var s = 0; s < segX2 / 2; s++)
                {
                    int end = U16(ends + (s * 2)), start = U16(starts + (s * 2));
                    var delta = S16(deltas + (s * 2));
                    var rangeOffset = U16(ranges + (s * 2));
                    for (var c = start; c <= end && c != 0xFFFF; c++)
                    {
                        int g;
                        if (rangeOffset == 0)
                        {
                            g = (c + delta) & 0xFFFF;
                        }
                        else
                        {
                            var at = ranges + (s * 2) + rangeOffset + ((c - start) * 2);
                            g = U16(at);
                            if (g != 0)
                            {
                                g = (g + delta) & 0xFFFF;
                            }
                        }

                        if (g != 0)
                        {
                            _cmap[c] = g;
                        }
                    }
                }
            }
            else
            {
                var groups = (int)Math.Min(U32(best + 12), 1_000_000);
                for (var i = 0; i < groups; i++)
                {
                    var r = best + 16 + (i * 12);
                    var start = U32(r);
                    var end = Math.Min(U32(r + 4), 0x10FFFF);
                    var g = U32(r + 8);
                    for (var c = start; c <= end && end - start < 0x110000; c++)
                    {
                        _cmap[(int)c] = (int)(g + (c - start));
                    }
                }
            }
        }

        private void ReadKerning()
        {
            if (!_tables.TryGetValue("kern", out var kern) || kern.Length < 4 || U16(kern.Offset) != 0)
            {
                return;
            }

            var tables = U16(kern.Offset + 2);
            var o = kern.Offset + 4;
            for (var t = 0; t < tables && o + 6 <= kern.Offset + kern.Length; t++)
            {
                var length = U16(o + 2);
                var coverage = U16(o + 4);
                if ((coverage >> 8) == 0 && (coverage & 1) != 0 && (coverage & 4) == 0)
                {
                    var pairs = U16(o + 6);
                    for (var i = 0; i < pairs; i++)
                    {
                        var p = o + 14 + (i * 6);
                        _kerning[((uint)U16(p) << 16) | U16(p + 2)] = S16(p + 4);
                    }
                }

                o += Math.Max(6, (int)length);
            }
        }

        private void ReadNames()
        {
            if (!_tables.TryGetValue("name", out var name))
            {
                return;
            }

            var count = U16(name.Offset + 2);
            var strings = name.Offset + U16(name.Offset + 4);
            string? family = null, typographic = null, postscript = null;
            for (var i = 0; i < count; i++)
            {
                var r = name.Offset + 6 + (i * 12);
                var platform = U16(r);
                var id = U16(r + 6);
                var length = U16(r + 8);
                var offset = strings + U16(r + 10);
                if (offset + length > Data.Length || (id != 1 && id != 6 && id != 16))
                {
                    continue;
                }

                string value;
                if (platform == 3 || platform == 0)
                {
                    value = Encoding.BigEndianUnicode.GetString(Data, offset, length);
                }
                else if (platform == 1)
                {
                    value = Encoding.ASCII.GetString(Data, offset, length);
                }
                else
                {
                    continue;
                }

                switch (id)
                {
                    case 1: family ??= value; break;
                    case 6: postscript ??= value; break;
                    default: typographic ??= value; break;
                }
            }

            FamilyName = typographic ?? family ?? FamilyName;
            var ps = new StringBuilder();
            foreach (var c in postscript ?? FamilyName)
            {
                if (c > 32 && c < 127 && "[](){}<>/%#".IndexOf(c) < 0)
                {
                    ps.Append(c);
                }
            }

            PostScriptName = ps.Length > 0 ? ps.ToString() : "Font";
        }
    }
}

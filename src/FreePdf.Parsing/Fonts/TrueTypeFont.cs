using System;
using System.Collections.Generic;
using FreePdf.Parsing.Graphics;
using static FreePdf.Parsing.Fonts.BigEndian;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>
    /// Reads TrueType outlines (glyf/loca), cmap subtables (formats 0, 4, 6, 12), horizontal metrics and
    /// post-table glyph names. OpenType files with CFF outlines are handed to <see cref="CffFont"/> via <see cref="Load"/>.
    /// </summary>
    internal sealed class TrueTypeFont : IGlyphSource
    {
        private readonly byte[] _data;
        private readonly Dictionary<int, (int Offset, int Length)> _tables = new Dictionary<int, (int, int)>();
        private readonly int[] _loca;
        private readonly int _glyfOffset;
        private readonly int _glyfLength;
        private readonly int[] _advances;
        private readonly Dictionary<int, int>? _unicodeCmap;
        private readonly Dictionary<int, int>? _symbolCmap;
        private readonly Dictionary<int, int>? _macCmap;
        private readonly Dictionary<string, int>? _names;
        private readonly Dictionary<int, PdfPath?> _glyphCache = new Dictionary<int, PdfPath?>();

        private TrueTypeFont(byte[] data, int fontOffset)
        {
            _data = data;
            var numTables = U16(data, fontOffset + 4);
            for (var i = 0; i < numTables; i++)
            {
                var rec = fontOffset + 12 + (i * 16);
                var offset = (int)U32(data, rec + 8);
                var length = (int)U32(data, rec + 12);
                if (offset >= 0 && offset <= data.Length)
                {
                    _tables[Tag(data, rec)] = (offset, Math.Min(length, data.Length - offset));
                }
            }

            UnitsPerEm = 1000;
            var indexToLocFormat = 0;
            if (TryTable("head", out var head, out _))
            {
                var upem = U16(data, head + 18);
                UnitsPerEm = upem >= 16 && upem <= 16384 ? upem : 1000;
                indexToLocFormat = S16(data, head + 50);
            }

            GlyphCount = TryTable("maxp", out var maxp, out _) ? U16(data, maxp + 4) : 0;

            if (TryTable("loca", out var loca, out var locaLength) && TryTable("glyf", out _glyfOffset, out _glyfLength))
            {
                var count = indexToLocFormat == 0 ? locaLength / 2 : locaLength / 4;
                if (GlyphCount == 0)
                {
                    GlyphCount = Math.Max(0, count - 1);
                }

                count = Math.Min(count, GlyphCount + 1);
                _loca = new int[count];
                for (var i = 0; i < count; i++)
                {
                    _loca[i] = indexToLocFormat == 0 ? U16(data, loca + (i * 2)) * 2 : (int)U32(data, loca + (i * 4));
                }
            }
            else
            {
                _loca = Array.Empty<int>();
            }

            _advances = ReadAdvances();
            ReadCmaps(out _unicodeCmap, out _symbolCmap, out _macCmap);
            _names = ReadPostNames();
            FontMatrix = PdfMatrix.Scale(1.0 / UnitsPerEm, 1.0 / UnitsPerEm);
        }

        public int UnitsPerEm { get; }

        public int GlyphCount { get; }

        public PdfMatrix FontMatrix { get; }

        public bool HasUnicodeCmap => _unicodeCmap != null;

        public bool HasSymbolCmap => _symbolCmap != null;

        /// <summary>Parses a TrueType/OpenType/TTC file. Returns a <see cref="CffFont"/> for CFF-flavoured OpenType. Null if unreadable.</summary>
        public static IGlyphSource? Load(byte[] data)
        {
            if (data.Length < 12)
            {
                return null;
            }

            var offset = 0;
            if (Tag(data, 0) == MakeTag("ttcf"))
            {
                offset = (int)U32(data, 12);
            }

            var version = Tag(data, offset);
            if (version == MakeTag("OTTO"))
            {
                var tt = new TrueTypeFont(data, offset);
                if (tt.TryTable("CFF ", out var cffOffset, out var cffLength))
                {
                    var cff = new byte[cffLength];
                    Buffer.BlockCopy(data, cffOffset, cff, 0, cffLength);
                    return CffFont.Load(cff, tt);
                }

                return null;
            }

            if (version != 0x00010000 && version != MakeTag("true") && version != MakeTag("typ1"))
            {
                // Some embedded fonts lack a proper version; accept if a table directory looks sane.
                var n = U16(data, offset + 4);
                if (n == 0 || n > 64)
                {
                    return null;
                }
            }

            var font = new TrueTypeFont(data, offset);
            return font._loca.Length > 0 ? font : null;
        }

        public bool TryTable(string tag, out int offset, out int length)
        {
            if (_tables.TryGetValue(MakeTag(tag), out var t))
            {
                offset = t.Offset;
                length = t.Length;
                return true;
            }

            offset = length = 0;
            return false;
        }

        public int GlyphIdForName(string name) => _names != null && _names.TryGetValue(name, out var gid) ? gid : -1;

        public int GlyphIdForUnicode(int codePoint) => _unicodeCmap != null && _unicodeCmap.TryGetValue(codePoint, out var gid) ? gid : -1;

        public int GlyphIdForCode(int code)
        {
            if (_symbolCmap != null)
            {
                foreach (var prefix in new[] { 0xF000, 0xF100, 0xF200, 0x0000 })
                {
                    if (_symbolCmap.TryGetValue(prefix | code, out var gid))
                    {
                        return gid;
                    }
                }
            }

            if (_macCmap != null && _macCmap.TryGetValue(code, out var macGid))
            {
                return macGid;
            }

            return -1;
        }

        /// <summary>Lookup in the (1,0) Mac Roman cmap only.</summary>
        public int GlyphIdForMacCode(int code) => _macCmap != null && _macCmap.TryGetValue(code, out var gid) ? gid : -1;

        public int GlyphIdForCid(int cid) => cid < GlyphCount ? cid : -1;

        public double AdvanceWidth(int glyphId)
        {
            if (_advances.Length == 0 || glyphId < 0)
            {
                return -1;
            }

            return _advances[Math.Min(glyphId, _advances.Length - 1)];
        }

        public PdfPath? GetGlyph(int glyphId)
        {
            lock (_glyphCache)
            {
                if (!_glyphCache.TryGetValue(glyphId, out var path))
                {
                    path = new PdfPath();
                    if (!AppendGlyph(path, glyphId, PdfMatrix.Identity, 0))
                    {
                        path = null;
                    }

                    _glyphCache[glyphId] = path;
                }

                return path;
            }
        }

        private bool AppendGlyph(PdfPath path, int glyphId, PdfMatrix m, int depth)
        {
            if (glyphId < 0 || glyphId + 1 >= _loca.Length || depth > 8)
            {
                return false;
            }

            var start = _loca[glyphId];
            var end = _loca[glyphId + 1];
            if (end <= start)
            {
                return true; // Empty glyph (space).
            }

            if (start >= _glyfLength)
            {
                return false;
            }

            var g = _glyfOffset + start;
            var contours = S16(_data, g);
            if (contours >= 0)
            {
                AppendSimple(path, g, contours, m);
            }
            else
            {
                AppendComposite(path, g + 10, m, depth);
            }

            return true;
        }

        private void AppendSimple(PdfPath path, int g, int contourCount, PdfMatrix m)
        {
            if (contourCount == 0)
            {
                return;
            }

            var p = g + 10;
            var endPts = new int[contourCount];
            for (var i = 0; i < contourCount; i++)
            {
                endPts[i] = U16(_data, p);
                p += 2;
            }

            var pointCount = endPts[contourCount - 1] + 1;
            if (pointCount <= 0 || pointCount > 65536)
            {
                return;
            }

            var instructionLength = U16(_data, p);
            p += 2 + instructionLength;

            var flags = new byte[pointCount];
            for (var i = 0; i < pointCount && p < _data.Length;)
            {
                var f = _data[p++];
                flags[i++] = f;
                if ((f & 8) != 0 && p < _data.Length)
                {
                    var repeat = _data[p++];
                    for (var r = 0; r < repeat && i < pointCount; r++)
                    {
                        flags[i++] = f;
                    }
                }
            }

            var xs = new int[pointCount];
            var x = 0;
            for (var i = 0; i < pointCount; i++)
            {
                var f = flags[i];
                if ((f & 2) != 0)
                {
                    var dx = U8(_data, p++);
                    x += (f & 16) != 0 ? dx : -dx;
                }
                else if ((f & 16) == 0)
                {
                    x += S16(_data, p);
                    p += 2;
                }

                xs[i] = x;
            }

            var ys = new int[pointCount];
            var y = 0;
            for (var i = 0; i < pointCount; i++)
            {
                var f = flags[i];
                if ((f & 4) != 0)
                {
                    var dy = U8(_data, p++);
                    y += (f & 32) != 0 ? dy : -dy;
                }
                else if ((f & 32) == 0)
                {
                    y += S16(_data, p);
                    p += 2;
                }

                ys[i] = y;
            }

            var first = 0;
            foreach (var last in endPts)
            {
                if (last < first || last >= pointCount)
                {
                    break;
                }

                AppendContour(path, xs, ys, flags, first, last, m);
                first = last + 1;
            }
        }

        private static void AppendContour(PdfPath path, int[] xs, int[] ys, byte[] flags, int first, int last, PdfMatrix m)
        {
            var count = last - first + 1;
            if (count < 2)
            {
                return;
            }

            bool On(int i) => (flags[first + (((i % count) + count) % count)] & 1) != 0;
            double X(int i) => xs[first + (((i % count) + count) % count)];
            double Y(int i) => ys[first + (((i % count) + count) % count)];

            // Find a starting on-curve point (or the midpoint of two off-curve points).
            int startIndex = -1;
            for (var i = 0; i < count; i++)
            {
                if (On(i))
                {
                    startIndex = i;
                    break;
                }
            }

            double sx, sy;
            if (startIndex >= 0)
            {
                sx = X(startIndex);
                sy = Y(startIndex);
            }
            else
            {
                sx = (X(0) + X(1)) / 2;
                sy = (Y(0) + Y(1)) / 2;
                startIndex = 0;
            }

            Move(path, m, sx, sy);
            double? ctrlX = null, ctrlY = null;
            for (var k = 1; k <= count; k++)
            {
                var i = startIndex + k;
                var x = X(i);
                var y = Y(i);
                if (k == count && On(startIndex))
                {
                    x = sx;
                    y = sy;
                }

                if (k == count && !On(i))
                {
                    // Contour made only of off-curve points: close through the starting midpoint.
                    if (ctrlX.HasValue)
                    {
                        Quad(path, m, ctrlX.Value, ctrlY!.Value, (ctrlX.Value + x) / 2, (ctrlY.Value + y) / 2);
                    }

                    Quad(path, m, x, y, sx, sy);
                    break;
                }

                if (On(i) || k == count)
                {
                    if (ctrlX.HasValue)
                    {
                        Quad(path, m, ctrlX.Value, ctrlY!.Value, k == count ? sx : x, k == count ? sy : y);
                        ctrlX = null;
                    }
                    else
                    {
                        Line(path, m, k == count ? sx : x, k == count ? sy : y);
                    }
                }
                else
                {
                    if (ctrlX.HasValue)
                    {
                        var mx = (ctrlX.Value + x) / 2;
                        var my = (ctrlY!.Value + y) / 2;
                        Quad(path, m, ctrlX.Value, ctrlY.Value, mx, my);
                    }

                    ctrlX = x;
                    ctrlY = y;
                }
            }

            path.Close();
        }

        private static void Move(PdfPath p, PdfMatrix m, double x, double y)
        {
            m.Transform(x, y, out var tx, out var ty);
            p.MoveTo(tx, ty);
        }

        private static void Line(PdfPath p, PdfMatrix m, double x, double y)
        {
            m.Transform(x, y, out var tx, out var ty);
            p.LineTo(tx, ty);
        }

        private static void Quad(PdfPath p, PdfMatrix m, double cx, double cy, double x, double y)
        {
            m.Transform(cx, cy, out var tcx, out var tcy);
            m.Transform(x, y, out var tx, out var ty);
            p.QuadTo(tcx, tcy, tx, ty);
        }

        private void AppendComposite(PdfPath path, int p, PdfMatrix m, int depth)
        {
            const int ArgsAreWords = 1, ArgsAreXY = 2, HaveScale = 8, MoreComponents = 32, HaveXYScale = 64, HaveTwoByTwo = 128;
            int flags;
            do
            {
                flags = U16(_data, p);
                var glyph = U16(_data, p + 2);
                p += 4;
                double dx, dy;
                if ((flags & ArgsAreWords) != 0)
                {
                    dx = S16(_data, p);
                    dy = S16(_data, p + 2);
                    p += 4;
                }
                else
                {
                    dx = (sbyte)U8(_data, p);
                    dy = (sbyte)U8(_data, p + 1);
                    p += 2;
                }

                if ((flags & ArgsAreXY) == 0)
                {
                    // Point matching is rare in PDF-embedded fonts; ignore the offset.
                    dx = dy = 0;
                }

                double a = 1, b = 0, c = 0, d = 1;
                if ((flags & HaveScale) != 0)
                {
                    a = d = F2Dot14(p);
                    p += 2;
                }
                else if ((flags & HaveXYScale) != 0)
                {
                    a = F2Dot14(p);
                    d = F2Dot14(p + 2);
                    p += 4;
                }
                else if ((flags & HaveTwoByTwo) != 0)
                {
                    a = F2Dot14(p);
                    b = F2Dot14(p + 2);
                    c = F2Dot14(p + 4);
                    d = F2Dot14(p + 6);
                    p += 8;
                }

                var component = new PdfMatrix(a, b, c, d, dx, dy).Multiply(m);
                AppendGlyph(path, glyph, component, depth + 1);
            }
            while ((flags & MoreComponents) != 0 && p < _data.Length);
        }

        private double F2Dot14(int p) => S16(_data, p) / 16384.0;

        private int[] ReadAdvances()
        {
            if (!TryTable("hhea", out var hhea, out _) || !TryTable("hmtx", out var hmtx, out var hmtxLength))
            {
                return Array.Empty<int>();
            }

            var n = Math.Min(U16(_data, hhea + 34), hmtxLength / 4);
            var result = new int[n];
            for (var i = 0; i < n; i++)
            {
                result[i] = U16(_data, hmtx + (i * 4));
            }

            return result;
        }

        private void ReadCmaps(out Dictionary<int, int>? unicode, out Dictionary<int, int>? symbol, out Dictionary<int, int>? mac)
        {
            unicode = symbol = mac = null;
            if (!TryTable("cmap", out var cmap, out _))
            {
                return;
            }

            var count = U16(_data, cmap + 2);
            int unicodeOffset = -1, unicodeFullOffset = -1, symbolOffset = -1, macOffset = -1;
            for (var i = 0; i < count; i++)
            {
                var rec = cmap + 4 + (i * 8);
                var platform = U16(_data, rec);
                var encoding = U16(_data, rec + 2);
                var offset = cmap + (int)U32(_data, rec + 4);
                if ((platform == 3 && encoding == 10) || (platform == 0 && (encoding == 4 || encoding == 6)))
                {
                    unicodeFullOffset = offset;
                }
                else if ((platform == 3 && encoding == 1) || platform == 0)
                {
                    unicodeOffset = offset;
                }
                else if (platform == 3 && encoding == 0)
                {
                    symbolOffset = offset;
                }
                else if (platform == 1 && encoding == 0)
                {
                    macOffset = offset;
                }
            }

            if (unicodeFullOffset >= 0)
            {
                unicode = ReadCmapSubtable(unicodeFullOffset);
            }

            if (unicodeOffset >= 0)
            {
                var basic = ReadCmapSubtable(unicodeOffset);
                if (unicode == null)
                {
                    unicode = basic;
                }
                else if (basic != null)
                {
                    foreach (var kv in basic)
                    {
                        if (!unicode.ContainsKey(kv.Key))
                        {
                            unicode[kv.Key] = kv.Value;
                        }
                    }
                }
            }

            if (symbolOffset >= 0)
            {
                symbol = ReadCmapSubtable(symbolOffset);
            }

            if (macOffset >= 0)
            {
                mac = ReadCmapSubtable(macOffset);
            }
        }

        private Dictionary<int, int>? ReadCmapSubtable(int offset)
        {
            var map = new Dictionary<int, int>();
            var format = U16(_data, offset);
            switch (format)
            {
                case 0:
                    for (var c = 0; c < 256; c++)
                    {
                        var gid = U8(_data, offset + 6 + c);
                        if (gid != 0)
                        {
                            map[c] = gid;
                        }
                    }

                    break;
                case 4:
                {
                    var segX2 = U16(_data, offset + 6);
                    var ends = offset + 14;
                    var starts = ends + segX2 + 2;
                    var deltas = starts + segX2;
                    var rangeOffsets = deltas + segX2;
                    for (var s = 0; s < segX2 / 2; s++)
                    {
                        var end = U16(_data, ends + (s * 2));
                        var start = U16(_data, starts + (s * 2));
                        var delta = S16(_data, deltas + (s * 2));
                        var ro = U16(_data, rangeOffsets + (s * 2));
                        if (start > end)
                        {
                            continue;
                        }

                        for (var c = start; c <= end && c != 0xFFFF; c++)
                        {
                            int gid;
                            if (ro == 0)
                            {
                                gid = (c + delta) & 0xFFFF;
                            }
                            else
                            {
                                var glyphAddr = rangeOffsets + (s * 2) + ro + ((c - start) * 2);
                                gid = U16(_data, glyphAddr);
                                if (gid != 0)
                                {
                                    gid = (gid + delta) & 0xFFFF;
                                }
                            }

                            if (gid != 0)
                            {
                                map[c] = gid;
                            }
                        }
                    }

                    break;
                }

                case 6:
                {
                    var first = U16(_data, offset + 6);
                    var n = U16(_data, offset + 8);
                    for (var i = 0; i < n; i++)
                    {
                        var gid = U16(_data, offset + 10 + (i * 2));
                        if (gid != 0)
                        {
                            map[first + i] = gid;
                        }
                    }

                    break;
                }

                case 12:
                {
                    var groups = (int)Math.Min(U32(_data, offset + 12), 100000);
                    for (var i = 0; i < groups; i++)
                    {
                        var g = offset + 16 + (i * 12);
                        var start = (int)U32(_data, g);
                        var end = (int)U32(_data, g + 4);
                        var gid = (int)U32(_data, g + 8);
                        for (var c = start; c <= end && c - start < 65536; c++)
                        {
                            map[c] = gid + (c - start);
                        }
                    }

                    break;
                }

                default:
                    return null;
            }

            return map.Count > 0 ? map : null;
        }

        private Dictionary<string, int>? ReadPostNames()
        {
            if (!TryTable("post", out var post, out var postLength))
            {
                return null;
            }

            var format = U32(_data, post);
            var names = new Dictionary<string, int>(StringComparer.Ordinal);
            if (format == 0x00010000)
            {
                for (var i = 0; i < EncodingTables.MacGlyphOrder.Length && i < GlyphCount; i++)
                {
                    names[EncodingTables.MacGlyphOrder[i]!] = i;
                }

                return names;
            }

            if (format != 0x00020000)
            {
                return null;
            }

            var count = U16(_data, post + 32);
            var indexStart = post + 34;
            var stringsStart = indexStart + (count * 2);
            var extra = new List<string>();
            for (var p = stringsStart; p < post + postLength && p < _data.Length;)
            {
                var len = _data[p];
                if (p + 1 + len > _data.Length)
                {
                    break;
                }

                var chars = new char[len];
                for (var k = 0; k < len; k++)
                {
                    chars[k] = (char)_data[p + 1 + k];
                }

                extra.Add(new string(chars));
                p += 1 + len;
            }

            for (var gid = 0; gid < count; gid++)
            {
                var index = U16(_data, indexStart + (gid * 2));
                string? name = index < 258 ? EncodingTables.MacGlyphOrder[index] : (index - 258 < extra.Count ? extra[index - 258] : null);
                if (name != null && !names.ContainsKey(name))
                {
                    names[name] = gid;
                }
            }

            return names;
        }
    }
}

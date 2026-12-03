using System;
using System.Collections.Generic;
using FreePdf.Parsing.Graphics;
using static FreePdf.Parsing.Fonts.BigEndian;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>
    /// Compact Font Format (CFF 1) reader with a Type 2 charstring interpreter. Handles name-keyed and
    /// CID-keyed fonts (FDArray/FDSelect), custom and predefined charsets and encodings, subroutines,
    /// flex and seac-style accented glyphs.
    /// </summary>
    internal sealed class CffFont : IGlyphSource
    {
        private readonly byte[] _data;
        private readonly List<(int Start, int End)> _charStrings;
        private readonly List<(int Start, int End)> _globalSubrs;
        private readonly List<string> _strings = new List<string>();
        private readonly PrivateInfo _private;
        private readonly PrivateInfo[] _fdPrivates = Array.Empty<PrivateInfo>();
        private readonly byte[]? _fdSelect;
        private readonly int[] _charset; // gid -> SID (name-keyed) or CID (CID-keyed)
        private readonly Dictionary<string, int> _nameToGid = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<int, int> _cidToGid = new Dictionary<int, int>();
        private readonly int[] _codeToGid = new int[256];
        private readonly TrueTypeFont? _openType;
        private readonly Dictionary<int, (PdfPath? Path, double Width)> _cache = new Dictionary<int, (PdfPath?, double)>();
        private Dictionary<int, int>? _unicodeToGid;

        private CffFont(byte[] data, TrueTypeFont? openType)
        {
            _data = data;
            _openType = openType;
            var hdrSize = U8(data, 2);
            var pos = hdrSize;
            var names = ReadIndex(ref pos);
            var topDicts = ReadIndex(ref pos);
            var strings = ReadIndex(ref pos);
            _globalSubrs = ReadIndex(ref pos);
            if (names.Count == 0 || topDicts.Count == 0)
            {
                throw new FormatException("CFF font has no fonts.");
            }

            foreach (var (s, e) in strings)
            {
                _strings.Add(Latin1(s, e - s));
            }

            var top = ParseDict(topDicts[0].Start, topDicts[0].End);
            IsCidKeyed = top.ContainsKey(1230);
            FontMatrix = top.TryGetValue(1207, out var fm) && fm.Length >= 6
                ? new PdfMatrix(fm[0], fm[1], fm[2], fm[3], fm[4], fm[5])
                : new PdfMatrix(0.001, 0, 0, 0.001, 0, 0);

            var csOffset = top.TryGetValue(17, out var cs) && cs.Length > 0 ? (int)cs[0] : -1;
            if (csOffset <= 0)
            {
                throw new FormatException("CFF font has no CharStrings.");
            }

            var p = csOffset;
            _charStrings = ReadIndex(ref p);
            GlyphCount = _charStrings.Count;

            _private = top.TryGetValue(18, out var priv) && priv.Length >= 2 ? ReadPrivate((int)priv[1], (int)priv[0]) : new PrivateInfo();

            if (IsCidKeyed && top.TryGetValue(1236, out var fdArray) && fdArray.Length > 0)
            {
                var fp = (int)fdArray[0];
                var fds = ReadIndex(ref fp);
                _fdPrivates = new PrivateInfo[fds.Count];
                for (var i = 0; i < fds.Count; i++)
                {
                    var fd = ParseDict(fds[i].Start, fds[i].End);
                    _fdPrivates[i] = fd.TryGetValue(18, out var fpriv) && fpriv.Length >= 2 ? ReadPrivate((int)fpriv[1], (int)fpriv[0]) : new PrivateInfo();
                }

                if (top.TryGetValue(1237, out var fdSel) && fdSel.Length > 0)
                {
                    _fdSelect = ReadFdSelect((int)fdSel[0]);
                }
            }

            _charset = ReadCharset(top.TryGetValue(15, out var charsetOp) && charsetOp.Length > 0 ? (int)charsetOp[0] : 0);
            for (var gid = 0; gid < _charset.Length; gid++)
            {
                if (IsCidKeyed)
                {
                    if (!_cidToGid.ContainsKey(_charset[gid]))
                    {
                        _cidToGid[_charset[gid]] = gid;
                    }
                }
                else
                {
                    var name = StringFor(_charset[gid]);
                    if (name != null && !_nameToGid.ContainsKey(name))
                    {
                        _nameToGid[name] = gid;
                    }
                }
            }

            for (var i = 0; i < 256; i++)
            {
                _codeToGid[i] = -1;
            }

            if (!IsCidKeyed)
            {
                ReadEncoding(top.TryGetValue(16, out var enc) && enc.Length > 0 ? (int)enc[0] : 0);
            }
        }

        public bool IsCidKeyed { get; }

        public PdfMatrix FontMatrix { get; }

        public int GlyphCount { get; }

        public static CffFont? Load(byte[] data, TrueTypeFont? openType = null)
        {
            try
            {
                return data.Length > 4 && data[0] == 1 ? new CffFont(data, openType) : null;
            }
            catch (Exception ex) when (ex is FormatException || ex is IndexOutOfRangeException || ex is ArgumentException)
            {
                return null;
            }
        }

        public int GlyphIdForName(string name) => _nameToGid.TryGetValue(name, out var gid) ? gid : -1;

        public int GlyphIdForCid(int cid)
        {
            if (IsCidKeyed)
            {
                return _cidToGid.TryGetValue(cid, out var gid) ? gid : (cid == 0 ? 0 : -1);
            }

            return cid < GlyphCount ? cid : -1;
        }

        public int GlyphIdForCode(int code) => code >= 0 && code < 256 ? _codeToGid[code] : -1;

        public int GlyphIdForUnicode(int codePoint)
        {
            if (_openType != null)
            {
                var g = _openType.GlyphIdForUnicode(codePoint);
                if (g >= 0)
                {
                    return g;
                }
            }

            if (_unicodeToGid == null)
            {
                var map = new Dictionary<int, int>();
                foreach (var kv in _nameToGid)
                {
                    var text = GlyphList.ToUnicode(kv.Key);
                    if (text != null && text.Length == 1 && !map.ContainsKey(text[0]))
                    {
                        map[text[0]] = kv.Value;
                    }
                }

                _unicodeToGid = map;
            }

            return _unicodeToGid.TryGetValue(codePoint, out var gid) ? gid : -1;
        }

        public double AdvanceWidth(int glyphId)
        {
            if (_openType != null)
            {
                var w = _openType.AdvanceWidth(glyphId);
                if (w >= 0)
                {
                    return w;
                }
            }

            return Interpret(glyphId).Width;
        }

        public PdfPath? GetGlyph(int glyphId) => Interpret(glyphId).Path;

        private (PdfPath? Path, double Width) Interpret(int glyphId)
        {
            lock (_cache)
            {
                if (_cache.TryGetValue(glyphId, out var cached))
                {
                    return cached;
                }

                (PdfPath?, double) result = (null, -1);
                if (glyphId >= 0 && glyphId < _charStrings.Count)
                {
                    try
                    {
                        var priv = PrivateFor(glyphId);
                        var interpreter = new Type2Interpreter(this, priv);
                        interpreter.Run(_charStrings[glyphId]);
                        result = (interpreter.Path, interpreter.Width);
                    }
                    catch (Exception ex) when (ex is IndexOutOfRangeException || ex is InvalidOperationException || ex is ArgumentException)
                    {
                        result = (null, -1);
                    }
                }

                _cache[glyphId] = result;
                return result;
            }
        }

        private PrivateInfo PrivateFor(int gid)
        {
            if (_fdPrivates.Length == 0)
            {
                return _private;
            }

            var fd = _fdSelect != null && gid < _fdSelect.Length ? _fdSelect[gid] : 0;
            return fd < _fdPrivates.Length ? _fdPrivates[fd] : _fdPrivates[0];
        }

        private string? StringFor(int sid)
        {
            if (sid < EncodingTables.CffStandardStrings.Length)
            {
                return EncodingTables.CffStandardStrings[sid];
            }

            var i = sid - EncodingTables.CffStandardStrings.Length;
            return i < _strings.Count ? _strings[i] : null;
        }

        private string Latin1(int start, int length)
        {
            var chars = new char[Math.Max(0, Math.Min(length, _data.Length - start))];
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = (char)_data[start + i];
            }

            return new string(chars);
        }

        private List<(int Start, int End)> ReadIndex(ref int pos)
        {
            var result = new List<(int, int)>();
            var count = U16(_data, pos);
            if (count == 0)
            {
                pos += 2;
                return result;
            }

            var offSize = U8(_data, pos + 2);
            if (offSize < 1 || offSize > 4)
            {
                throw new FormatException("Bad CFF INDEX.");
            }

            var offsets = pos + 3;
            var dataStart = offsets + ((count + 1) * offSize) - 1;
            int Offset(int i)
            {
                var v = 0;
                for (var k = 0; k < offSize; k++)
                {
                    v = (v << 8) | U8(_data, offsets + (i * offSize) + k);
                }

                return v;
            }

            for (var i = 0; i < count; i++)
            {
                var s = dataStart + Offset(i);
                var e = dataStart + Offset(i + 1);
                result.Add((Math.Min(s, _data.Length), Math.Min(Math.Max(s, e), _data.Length)));
            }

            pos = dataStart + Offset(count);
            return result;
        }

        private Dictionary<int, double[]> ParseDict(int start, int end)
        {
            var dict = new Dictionary<int, double[]>();
            var operands = new List<double>();
            var p = start;
            while (p < end && p < _data.Length)
            {
                int b0 = _data[p];
                if (b0 <= 21)
                {
                    p++;
                    var op = b0;
                    if (b0 == 12)
                    {
                        op = 1200 + U8(_data, p);
                        p++;
                    }

                    dict[op] = operands.ToArray();
                    operands.Clear();
                }
                else if (b0 == 28)
                {
                    operands.Add(S16(_data, p + 1));
                    p += 3;
                }
                else if (b0 == 29)
                {
                    operands.Add((int)U32(_data, p + 1));
                    p += 5;
                }
                else if (b0 == 30)
                {
                    p++;
                    operands.Add(ReadReal(ref p));
                }
                else if (b0 >= 32 && b0 <= 246)
                {
                    operands.Add(b0 - 139);
                    p++;
                }
                else if (b0 >= 247 && b0 <= 250)
                {
                    operands.Add(((b0 - 247) * 256) + U8(_data, p + 1) + 108);
                    p += 2;
                }
                else if (b0 >= 251 && b0 <= 254)
                {
                    operands.Add((-(b0 - 251) * 256) - U8(_data, p + 1) - 108);
                    p += 2;
                }
                else
                {
                    p++;
                }
            }

            return dict;
        }

        private double ReadReal(ref int p)
        {
            var sb = new System.Text.StringBuilder();
            while (p < _data.Length)
            {
                var b = _data[p++];
                for (var shift = 4; shift >= 0; shift -= 4)
                {
                    var n = (b >> shift) & 0xF;
                    switch (n)
                    {
                        case 0xA: sb.Append('.'); break;
                        case 0xB: sb.Append('E'); break;
                        case 0xC: sb.Append("E-"); break;
                        case 0xE: sb.Append('-'); break;
                        case 0xF:
                            return double.TryParse(sb.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
                        case 0xD: break;
                        default: sb.Append((char)('0' + n)); break;
                    }
                }
            }

            return 0;
        }

        private PrivateInfo ReadPrivate(int offset, int size)
        {
            var info = new PrivateInfo();
            if (offset <= 0 || offset >= _data.Length)
            {
                return info;
            }

            var dict = ParseDict(offset, Math.Min(_data.Length, offset + size));
            if (dict.TryGetValue(20, out var dw) && dw.Length > 0)
            {
                info.DefaultWidthX = dw[0];
            }

            if (dict.TryGetValue(21, out var nw) && nw.Length > 0)
            {
                info.NominalWidthX = nw[0];
            }

            if (dict.TryGetValue(19, out var subrs) && subrs.Length > 0)
            {
                var p = offset + (int)subrs[0];
                info.Subrs = ReadIndex(ref p);
            }

            return info;
        }

        private byte[] ReadFdSelect(int offset)
        {
            var result = new byte[GlyphCount];
            var format = U8(_data, offset);
            if (format == 0)
            {
                for (var i = 0; i < GlyphCount; i++)
                {
                    result[i] = (byte)U8(_data, offset + 1 + i);
                }
            }
            else if (format == 3)
            {
                var ranges = U16(_data, offset + 1);
                for (var r = 0; r < ranges; r++)
                {
                    var rec = offset + 3 + (r * 3);
                    var first = U16(_data, rec);
                    var fd = U8(_data, rec + 2);
                    var next = U16(_data, rec + 3);
                    for (var g = first; g < next && g < GlyphCount; g++)
                    {
                        result[g] = (byte)fd;
                    }
                }
            }

            return result;
        }

        private int[] ReadCharset(int offset)
        {
            var result = new int[GlyphCount];
            if (offset <= 2)
            {
                // Predefined: ISOAdobe (SIDs 0..228); Expert sets are rare and treated the same.
                for (var i = 0; i < GlyphCount; i++)
                {
                    result[i] = i <= 228 ? i : 0;
                }

                return result;
            }

            var format = U8(_data, offset);
            var p = offset + 1;
            var gid = 1;
            switch (format)
            {
                case 0:
                    for (; gid < GlyphCount; gid++, p += 2)
                    {
                        result[gid] = U16(_data, p);
                    }

                    break;
                case 1:
                case 2:
                    while (gid < GlyphCount && p < _data.Length)
                    {
                        var first = U16(_data, p);
                        var left = format == 1 ? U8(_data, p + 2) : U16(_data, p + 2);
                        p += format == 1 ? 3 : 4;
                        for (var k = 0; k <= left && gid < GlyphCount; k++)
                        {
                            result[gid++] = first + k;
                        }
                    }

                    break;
            }

            return result;
        }

        private void ReadEncoding(int offset)
        {
            if (offset <= 1)
            {
                // Standard (or Expert) encoding: code -> name -> gid.
                for (var code = 0; code < 256; code++)
                {
                    var name = EncodingTables.Standard[code];
                    if (name != null && _nameToGid.TryGetValue(name, out var gid))
                    {
                        _codeToGid[code] = gid;
                    }
                }

                return;
            }

            var format = U8(_data, offset);
            var p = offset + 1;
            switch (format & 0x7F)
            {
                case 0:
                {
                    var n = U8(_data, p++);
                    for (var i = 1; i <= n; i++)
                    {
                        _codeToGid[U8(_data, p++)] = i;
                    }

                    break;
                }

                case 1:
                {
                    var ranges = U8(_data, p++);
                    var gid = 1;
                    for (var r = 0; r < ranges; r++)
                    {
                        var first = U8(_data, p);
                        var left = U8(_data, p + 1);
                        p += 2;
                        for (var k = 0; k <= left && first + k < 256; k++)
                        {
                            _codeToGid[first + k] = gid++;
                        }
                    }

                    break;
                }
            }

            if ((format & 0x80) != 0)
            {
                var sups = U8(_data, p++);
                for (var s = 0; s < sups; s++)
                {
                    var code = U8(_data, p);
                    var sid = U16(_data, p + 1);
                    p += 3;
                    var name = StringFor(sid);
                    if (name != null && _nameToGid.TryGetValue(name, out var gid))
                    {
                        _codeToGid[code] = gid;
                    }
                }
            }
        }

        private sealed class PrivateInfo
        {
            public double DefaultWidthX;
            public double NominalWidthX;
            public List<(int Start, int End)> Subrs = new List<(int, int)>();
        }

        private sealed class Type2Interpreter
        {
            private readonly CffFont _font;
            private readonly PrivateInfo _private;
            private readonly double[] _stack = new double[513];
            private readonly double[] _transient = new double[32];
            private int _sp;
            private int _stems;
            private bool _widthParsed;
            private bool _open;
            private double _x;
            private double _y;
            private int _depth;
            private bool _done;

            public Type2Interpreter(CffFont font, PrivateInfo priv)
            {
                _font = font;
                _private = priv;
                Width = priv.DefaultWidthX;
            }

            public PdfPath Path { get; } = new PdfPath();

            public double Width { get; private set; }

            public void Run((int Start, int End) charString)
            {
                Execute(charString.Start, charString.End);
                ClosePath();
            }

            private static int Bias(int count) => count < 1240 ? 107 : count < 33900 ? 1131 : 32768;

            private void Execute(int start, int end)
            {
                if (++_depth > 10)
                {
                    throw new InvalidOperationException("CFF subroutine nesting too deep.");
                }

                var data = _font._data;
                var p = start;
                while (p < end && !_done)
                {
                    int b0 = data[p++];
                    if (b0 >= 32 || b0 == 28)
                    {
                        double v;
                        if (b0 == 28)
                        {
                            v = S16(data, p);
                            p += 2;
                        }
                        else if (b0 <= 246)
                        {
                            v = b0 - 139;
                        }
                        else if (b0 <= 250)
                        {
                            v = ((b0 - 247) * 256) + data[p++] + 108;
                        }
                        else if (b0 <= 254)
                        {
                            v = (-(b0 - 251) * 256) - data[p++] - 108;
                        }
                        else
                        {
                            v = (int)U32(data, p) / 65536.0;
                            p += 4;
                        }

                        Push(v);
                        continue;
                    }

                    switch (b0)
                    {
                        case 1: // hstem
                        case 3: // vstem
                        case 18: // hstemhm
                        case 23: // vstemhm
                            ParseWidth(_sp % 2 == 1);
                            _stems += _sp / 2;
                            _sp = 0;
                            break;
                        case 19: // hintmask
                        case 20: // cntrmask
                            ParseWidth(_sp % 2 == 1);
                            _stems += _sp / 2;
                            _sp = 0;
                            p += (_stems + 7) / 8;
                            break;
                        case 21: // rmoveto
                            ParseWidth(_sp > 2);
                            MoveBy(Arg(_sp - 2), Arg(_sp - 1));
                            _sp = 0;
                            break;
                        case 22: // hmoveto
                            ParseWidth(_sp > 1);
                            MoveBy(Arg(_sp - 1), 0);
                            _sp = 0;
                            break;
                        case 4: // vmoveto
                            ParseWidth(_sp > 1);
                            MoveBy(0, Arg(_sp - 1));
                            _sp = 0;
                            break;
                        case 5: // rlineto
                            for (var i = 0; i + 1 < _sp; i += 2)
                            {
                                LineBy(_stack[i], _stack[i + 1]);
                            }

                            _sp = 0;
                            break;
                        case 6: // hlineto
                        case 7: // vlineto
                            var horizontal = b0 == 6;
                            for (var i = 0; i < _sp; i++)
                            {
                                if (horizontal)
                                {
                                    LineBy(_stack[i], 0);
                                }
                                else
                                {
                                    LineBy(0, _stack[i]);
                                }

                                horizontal = !horizontal;
                            }

                            _sp = 0;
                            break;
                        case 8: // rrcurveto
                            for (var i = 0; i + 5 < _sp; i += 6)
                            {
                                CurveBy(_stack[i], _stack[i + 1], _stack[i + 2], _stack[i + 3], _stack[i + 4], _stack[i + 5]);
                            }

                            _sp = 0;
                            break;
                        case 24: // rcurveline
                        {
                            var i = 0;
                            for (; i + 5 < _sp - 2; i += 6)
                            {
                                CurveBy(_stack[i], _stack[i + 1], _stack[i + 2], _stack[i + 3], _stack[i + 4], _stack[i + 5]);
                            }

                            if (i + 1 < _sp)
                            {
                                LineBy(_stack[i], _stack[i + 1]);
                            }

                            _sp = 0;
                            break;
                        }

                        case 25: // rlinecurve
                        {
                            var i = 0;
                            for (; i + 1 < _sp - 6; i += 2)
                            {
                                LineBy(_stack[i], _stack[i + 1]);
                            }

                            if (i + 5 < _sp)
                            {
                                CurveBy(_stack[i], _stack[i + 1], _stack[i + 2], _stack[i + 3], _stack[i + 4], _stack[i + 5]);
                            }

                            _sp = 0;
                            break;
                        }

                        case 26: // vvcurveto
                        {
                            var i = 0;
                            double dx1 = 0;
                            if (_sp % 2 == 1)
                            {
                                dx1 = _stack[0];
                                i = 1;
                            }

                            for (; i + 3 < _sp; i += 4)
                            {
                                CurveBy(dx1, _stack[i], _stack[i + 1], _stack[i + 2], 0, _stack[i + 3]);
                                dx1 = 0;
                            }

                            _sp = 0;
                            break;
                        }

                        case 27: // hhcurveto
                        {
                            var i = 0;
                            double dy1 = 0;
                            if (_sp % 2 == 1)
                            {
                                dy1 = _stack[0];
                                i = 1;
                            }

                            for (; i + 3 < _sp; i += 4)
                            {
                                CurveBy(_stack[i], dy1, _stack[i + 1], _stack[i + 2], _stack[i + 3], 0);
                                dy1 = 0;
                            }

                            _sp = 0;
                            break;
                        }

                        case 30: // vhcurveto
                        case 31: // hvcurveto
                        {
                            var horizontalFirst = b0 == 31;
                            var i = 0;
                            while (i + 3 < _sp)
                            {
                                var last = i + 4 >= _sp - 1;
                                var df = last && _sp - i == 5 ? _stack[i + 4] : 0;
                                if (horizontalFirst)
                                {
                                    CurveBy(_stack[i], 0, _stack[i + 1], _stack[i + 2], df, _stack[i + 3]);
                                }
                                else
                                {
                                    CurveBy(0, _stack[i], _stack[i + 1], _stack[i + 2], _stack[i + 3], df);
                                }

                                horizontalFirst = !horizontalFirst;
                                i += 4;
                            }

                            _sp = 0;
                            break;
                        }

                        case 10: // callsubr
                        case 29: // callgsubr
                        {
                            var subrs = b0 == 10 ? _private.Subrs : _font._globalSubrs;
                            var index = (int)Pop() + Bias(subrs.Count);
                            if (index >= 0 && index < subrs.Count)
                            {
                                Execute(subrs[index].Start, subrs[index].End);
                            }

                            break;
                        }

                        case 11: // return
                            _depth--;
                            return;
                        case 14: // endchar
                            ParseWidth(_sp == 1 || _sp == 5);
                            if (_sp >= 4)
                            {
                                Seac(_stack[_sp - 4], _stack[_sp - 3], (int)_stack[_sp - 2], (int)_stack[_sp - 1]);
                            }

                            ClosePath();
                            _done = true;
                            _sp = 0;
                            break;
                        case 12:
                            Escape(data[p++]);
                            break;
                        default:
                            _sp = 0;
                            break;
                    }
                }

                _depth--;
            }

            private void Escape(int op)
            {
                switch (op)
                {
                    case 35: // flex
                        if (_sp >= 12)
                        {
                            CurveBy(_stack[0], _stack[1], _stack[2], _stack[3], _stack[4], _stack[5]);
                            CurveBy(_stack[6], _stack[7], _stack[8], _stack[9], _stack[10], _stack[11]);
                        }

                        break;
                    case 34: // hflex
                        if (_sp >= 7)
                        {
                            var y = _y;
                            CurveBy(_stack[0], 0, _stack[1], _stack[2], _stack[3], 0);
                            CurveBy(_stack[4], 0, _stack[5], y - _y, _stack[6], 0);
                        }

                        break;
                    case 36: // hflex1
                        if (_sp >= 9)
                        {
                            var y = _y;
                            CurveBy(_stack[0], _stack[1], _stack[2], _stack[3], _stack[4], 0);
                            CurveBy(_stack[5], 0, _stack[6], _stack[7], _stack[8], y - (_y + _stack[7]));
                        }

                        break;
                    case 37: // flex1
                        if (_sp >= 11)
                        {
                            double dx = 0, dy = 0;
                            for (var i = 0; i < 10; i += 2)
                            {
                                dx += _stack[i];
                                dy += _stack[i + 1];
                            }

                            CurveBy(_stack[0], _stack[1], _stack[2], _stack[3], _stack[4], _stack[5]);
                            if (Math.Abs(dx) > Math.Abs(dy))
                            {
                                CurveBy(_stack[6], _stack[7], _stack[8], _stack[9], _stack[10], -dy);
                            }
                            else
                            {
                                CurveBy(_stack[6], _stack[7], _stack[8], _stack[9], -dx, _stack[10]);
                            }
                        }

                        break;
                    case 3: Binary((a, b) => a != 0 && b != 0 ? 1 : 0); return; // and
                    case 4: Binary((a, b) => a != 0 || b != 0 ? 1 : 0); return; // or
                    case 5: Push(Pop() == 0 ? 1 : 0); return; // not
                    case 9: Push(Math.Abs(Pop())); return;
                    case 10: Binary((a, b) => a + b); return;
                    case 11: Binary((a, b) => a - b); return;
                    case 12: Binary((a, b) => b == 0 ? 0 : a / b); return;
                    case 14: Push(-Pop()); return;
                    case 15: Binary((a, b) => a == b ? 1 : 0); return;
                    case 18: Pop(); return; // drop
                    case 20: // put
                    {
                        var i = (int)Pop();
                        var v = Pop();
                        if (i >= 0 && i < _transient.Length)
                        {
                            _transient[i] = v;
                        }

                        return;
                    }

                    case 21: // get
                    {
                        var i = (int)Pop();
                        Push(i >= 0 && i < _transient.Length ? _transient[i] : 0);
                        return;
                    }

                    case 22: // ifelse
                    {
                        var v2 = Pop();
                        var v1 = Pop();
                        var s2 = Pop();
                        var s1 = Pop();
                        Push(v1 <= v2 ? s1 : s2);
                        return;
                    }

                    case 23: Push(0.5); return; // random (deterministic)
                    case 24: Binary((a, b) => a * b); return;
                    case 26: Push(Math.Sqrt(Math.Abs(Pop()))); return;
                    case 27: // dup
                    {
                        var v = Pop();
                        Push(v);
                        Push(v);
                        return;
                    }

                    case 28: // exch
                    {
                        var b = Pop();
                        var a = Pop();
                        Push(b);
                        Push(a);
                        return;
                    }

                    case 29: // index
                    {
                        var i = (int)Pop();
                        Push(i >= 0 && _sp - 1 - i >= 0 ? _stack[_sp - 1 - i] : (_sp > 0 ? _stack[_sp - 1] : 0));
                        return;
                    }
                }

                _sp = 0;
            }

            private void Binary(Func<double, double, double> f)
            {
                var b = Pop();
                var a = Pop();
                Push(f(a, b));
            }

            private void Seac(double adx, double ady, int bchar, int achar)
            {
                var baseName = bchar >= 0 && bchar < 256 ? EncodingTables.Standard[bchar] : null;
                var accentName = achar >= 0 && achar < 256 ? EncodingTables.Standard[achar] : null;
                var baseGid = baseName != null ? _font.GlyphIdForName(baseName) : -1;
                var accentGid = accentName != null ? _font.GlyphIdForName(accentName) : -1;
                ClosePath();
                if (baseGid >= 0 && _font.GetGlyph(baseGid) is PdfPath b)
                {
                    Path.Append(b, PdfMatrix.Identity);
                }

                if (accentGid >= 0 && _font.GetGlyph(accentGid) is PdfPath a)
                {
                    Path.Append(a, PdfMatrix.Translation(adx, ady));
                }

                _sp = 0;
            }

            private void ParseWidth(bool hasWidth)
            {
                if (_widthParsed)
                {
                    return;
                }

                _widthParsed = true;
                if (hasWidth && _sp > 0)
                {
                    Width = _private.NominalWidthX + _stack[0];
                    Array.Copy(_stack, 1, _stack, 0, _sp - 1);
                    _sp--;
                }
            }

            private double Arg(int i) => i >= 0 && i < _sp ? _stack[i] : 0;

            private void Push(double v)
            {
                if (_sp < _stack.Length)
                {
                    _stack[_sp++] = v;
                }
            }

            private double Pop() => _sp > 0 ? _stack[--_sp] : 0;

            private void MoveBy(double dx, double dy)
            {
                ClosePath();
                _x += dx;
                _y += dy;
                Path.MoveTo(_x, _y);
                _open = true;
            }

            private void LineBy(double dx, double dy)
            {
                EnsureOpen();
                _x += dx;
                _y += dy;
                Path.LineTo(_x, _y);
            }

            private void CurveBy(double dx1, double dy1, double dx2, double dy2, double dx3, double dy3)
            {
                EnsureOpen();
                var x1 = _x + dx1;
                var y1 = _y + dy1;
                var x2 = x1 + dx2;
                var y2 = y1 + dy2;
                _x = x2 + dx3;
                _y = y2 + dy3;
                Path.CubicTo(x1, y1, x2, y2, _x, _y);
            }

            private void EnsureOpen()
            {
                if (!_open)
                {
                    Path.MoveTo(_x, _y);
                    _open = true;
                }
            }

            private void ClosePath()
            {
                if (_open)
                {
                    Path.Close();
                    _open = false;
                }
            }
        }
    }
}

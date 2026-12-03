using System;
using System.Collections.Generic;
using FreePdf.Parsing.Graphics;
using FreePdf.Parsing.IO;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>
    /// Type 1 (PostScript) font reader: PFA/PFB/PDF FontFile layouts, eexec and charstring decryption,
    /// and a Type 1 charstring interpreter (subrs, flex, hint replacement, seac).
    /// </summary>
    internal sealed class Type1Font : IGlyphSource
    {
        private readonly Dictionary<string, byte[]> _charStrings = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        private readonly List<byte[]> _subrs = new List<byte[]>();
        private readonly List<string> _glyphNames = new List<string>();
        private readonly Dictionary<string, int> _nameToGid = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly string?[] _encoding = new string?[256];
        private readonly Dictionary<int, (PdfPath? Path, double Width)> _cache = new Dictionary<int, (PdfPath?, double)>();
        private Dictionary<int, int>? _unicodeToGid;

        private Type1Font()
        {
        }

        public PdfMatrix FontMatrix { get; private set; } = new PdfMatrix(0.001, 0, 0, 0.001, 0, 0);

        public int GlyphCount => _glyphNames.Count;

        /// <summary>Parses a font program. <paramref name="length1"/> is the cleartext length from the PDF (0 if unknown).</summary>
        public static Type1Font? Load(byte[] data, int length1)
        {
            try
            {
                data = Unwrap(data, ref length1);
                var font = new Type1Font();
                if (length1 <= 0 || length1 > data.Length)
                {
                    length1 = FindEexec(data);
                }

                if (length1 <= 0)
                {
                    return null;
                }

                font.ParseCleartext(data, length1);
                var encrypted = new byte[data.Length - length1];
                Buffer.BlockCopy(data, length1, encrypted, 0, encrypted.Length);
                var privatePart = Decrypt(ToBinary(encrypted), 55665, 4);
                font.ParsePrivate(privatePart);
                return font._glyphNames.Count > 0 ? font : null;
            }
            catch (Exception ex) when (ex is IndexOutOfRangeException || ex is ArgumentException || ex is FormatException)
            {
                return null;
            }
        }

        public int GlyphIdForName(string name) => _nameToGid.TryGetValue(name, out var gid) ? gid : -1;

        public int GlyphIdForCode(int code) => code >= 0 && code < 256 && _encoding[code] is string name ? GlyphIdForName(name) : -1;

        public int GlyphIdForCid(int cid) => -1;

        public int GlyphIdForUnicode(int codePoint)
        {
            if (_unicodeToGid == null)
            {
                var map = new Dictionary<int, int>();
                for (var gid = 0; gid < _glyphNames.Count; gid++)
                {
                    var text = GlyphList.ToUnicode(_glyphNames[gid]);
                    if (text != null && text.Length == 1 && !map.ContainsKey(text[0]))
                    {
                        map[text[0]] = gid;
                    }
                }

                _unicodeToGid = map;
            }

            return _unicodeToGid.TryGetValue(codePoint, out var g) ? g : -1;
        }

        /// <summary>The built-in encoding's glyph name for a code, or null.</summary>
        public string? EncodingName(int code) => code >= 0 && code < 256 ? _encoding[code] : null;

        public double AdvanceWidth(int glyphId) => Interpret(glyphId).Width;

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
                if (glyphId >= 0 && glyphId < _glyphNames.Count)
                {
                    try
                    {
                        var interpreter = new Type1Interpreter(this);
                        interpreter.Run(_charStrings[_glyphNames[glyphId]], 0);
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

        // PFB segments (0x80 0x01 ...) to one buffer; returns cleartext length via length1.
        private static byte[] Unwrap(byte[] data, ref int length1)
        {
            if (data.Length < 6 || data[0] != 0x80 || data[1] != 0x01)
            {
                return data;
            }

            var output = new System.IO.MemoryStream();
            var p = 0;
            var first = true;
            while (p + 6 <= data.Length && data[p] == 0x80 && data[p + 1] != 3)
            {
                var len = data[p + 2] | (data[p + 3] << 8) | (data[p + 4] << 16) | (data[p + 5] << 24);
                p += 6;
                len = Math.Min(len, data.Length - p);
                output.Write(data, p, len);
                if (first)
                {
                    length1 = len;
                    first = false;
                }

                p += len;
            }

            return output.ToArray();
        }

        private static int FindEexec(byte[] data)
        {
            var key = "eexec";
            for (var i = 0; i <= data.Length - key.Length; i++)
            {
                var match = true;
                for (var k = 0; k < key.Length; k++)
                {
                    if (data[i + k] != key[k])
                    {
                        match = false;
                        break;
                    }
                }

                if (match)
                {
                    var p = i + key.Length;
                    while (p < data.Length && (data[p] == '\r' || data[p] == '\n' || data[p] == ' ' || data[p] == '\t'))
                    {
                        p++;
                    }

                    return p;
                }
            }

            return -1;
        }

        // The encrypted portion may be hex ("PFA"); detect by the first 4 bytes.
        private static byte[] ToBinary(byte[] encrypted)
        {
            var start = 0;
            while (start < encrypted.Length && Lexer.IsWhitespace(encrypted[start]))
            {
                start++;
            }

            var isHex = encrypted.Length - start >= 4;
            for (var i = start; i < start + 4 && i < encrypted.Length; i++)
            {
                isHex &= Lexer.IsHex(encrypted[i]);
            }

            if (!isHex)
            {
                return encrypted;
            }

            var result = new List<byte>(encrypted.Length / 2);
            var high = -1;
            for (var i = start; i < encrypted.Length; i++)
            {
                var c = encrypted[i];
                if (!Lexer.IsHex(c))
                {
                    if (Lexer.IsWhitespace(c))
                    {
                        continue;
                    }

                    break;
                }

                if (high < 0)
                {
                    high = Lexer.HexValue(c);
                }
                else
                {
                    result.Add((byte)((high << 4) | Lexer.HexValue(c)));
                    high = -1;
                }
            }

            return result.ToArray();
        }

        private static byte[] Decrypt(byte[] data, int r, int skip)
        {
            const int C1 = 52845, C2 = 22719;
            if (data.Length <= skip)
            {
                return Array.Empty<byte>();
            }

            var result = new byte[data.Length - skip];
            for (var i = 0; i < data.Length; i++)
            {
                var cipher = data[i];
                var plain = (byte)(cipher ^ (r >> 8));
                r = ((cipher + r) * C1 + C2) & 0xFFFF;
                if (i >= skip)
                {
                    result[i - skip] = plain;
                }
            }

            return result;
        }

        private void ParseCleartext(byte[] data, int length)
        {
            var lexer = new Lexer(data, 0, length);
            while (true)
            {
                var t = lexer.Next();
                if (t.Type == TokenType.Eof)
                {
                    break;
                }

                if (t.Type != TokenType.Name)
                {
                    continue;
                }

                if (t.Text == "FontMatrix")
                {
                    var values = new List<double>();
                    var open = lexer.Next();
                    if (open.Type != TokenType.ArrayStart && open.Type != TokenType.BraceStart)
                    {
                        continue;
                    }

                    while (true)
                    {
                        var n = lexer.Next();
                        if (n.Type == TokenType.Integer || n.Type == TokenType.Real)
                        {
                            values.Add(n.Number);
                        }
                        else
                        {
                            break;
                        }
                    }

                    if (values.Count == 6)
                    {
                        FontMatrix = new PdfMatrix(values[0], values[1], values[2], values[3], values[4], values[5]);
                    }
                }
                else if (t.Text == "Encoding")
                {
                    var next = lexer.Next();
                    if (next.Type == TokenType.Keyword && next.Text == "StandardEncoding")
                    {
                        Array.Copy(EncodingTables.Standard, _encoding, 256);
                        continue;
                    }

                    // "dup <code> /<name> put" entries until "readonly def" or "def".
                    while (true)
                    {
                        var k = lexer.Next();
                        if (k.Type == TokenType.Eof || (k.Type == TokenType.Keyword && k.Text == "def"))
                        {
                            break;
                        }

                        if (k.Type == TokenType.Keyword && k.Text == "dup")
                        {
                            var code = lexer.Next();
                            var name = lexer.Next();
                            if (code.Type == TokenType.Integer && name.Type == TokenType.Name && code.Number >= 0 && code.Number < 256)
                            {
                                _encoding[(int)code.Number] = name.Text;
                            }
                        }
                    }
                }
            }
        }

        private void ParsePrivate(byte[] data)
        {
            var lexer = new Lexer(data);
            var lenIV = 4;
            while (true)
            {
                var t = lexer.Next();
                if (t.Type == TokenType.Eof)
                {
                    break;
                }

                if (t.Type != TokenType.Name)
                {
                    continue;
                }

                switch (t.Text)
                {
                    case "lenIV":
                        var n = lexer.Next();
                        if (n.Type == TokenType.Integer)
                        {
                            lenIV = (int)n.Number;
                        }

                        break;
                    case "Subrs":
                        ReadSubrs(lexer, lenIV);
                        break;
                    case "CharStrings":
                        ReadCharStrings(lexer, lenIV);
                        return;
                }
            }
        }

        // "dup <i> <n> RD <n bytes> NP"
        private void ReadSubrs(Lexer lexer, int lenIV)
        {
            var count = lexer.Next();
            if (count.Type != TokenType.Integer)
            {
                return;
            }

            var total = (int)Math.Min(count.Number, 65536);
            for (var i = 0; i < total; i++)
            {
                _subrs.Add(Array.Empty<byte>());
            }

            while (true)
            {
                var save = lexer.Position;
                var t = lexer.Next();
                if (t.Type == TokenType.Eof)
                {
                    return;
                }

                if (t.Type == TokenType.Keyword && t.Text == "dup")
                {
                    var index = lexer.Next();
                    var length = lexer.Next();
                    lexer.Next(); // RD or -|
                    var bytes = ReadBinary(lexer, (int)length.Number);
                    if (index.Type == TokenType.Integer && index.Number >= 0 && index.Number < _subrs.Count)
                    {
                        _subrs[(int)index.Number] = lenIV >= 0 ? Decrypt(bytes, 4330, lenIV) : bytes;
                    }
                }
                else if (t.Type == TokenType.Name && t.Text == "CharStrings")
                {
                    lexer.Position = save;
                    return;
                }
                else if (t.Type == TokenType.Keyword && (t.Text == "def" || t.Text == "readonly") && _subrs.Count > 0 && AllRead())
                {
                    return;
                }
            }
        }

        private bool AllRead()
        {
            foreach (var s in _subrs)
            {
                if (s.Length == 0)
                {
                    return false;
                }
            }

            return true;
        }

        // "/<name> <n> RD <n bytes> ND"
        private void ReadCharStrings(Lexer lexer, int lenIV)
        {
            while (true)
            {
                var t = lexer.Next();
                if (t.Type == TokenType.Eof)
                {
                    return;
                }

                if (t.Type == TokenType.Keyword && t.Text == "end" && _charStrings.Count > 0)
                {
                    return;
                }

                if (t.Type != TokenType.Name)
                {
                    continue;
                }

                var length = lexer.Next();
                if (length.Type != TokenType.Integer)
                {
                    continue;
                }

                lexer.Next(); // RD or -|
                var bytes = ReadBinary(lexer, (int)length.Number);
                if (!_charStrings.ContainsKey(t.Text!))
                {
                    _nameToGid[t.Text!] = _glyphNames.Count;
                    _glyphNames.Add(t.Text!);
                }

                _charStrings[t.Text!] = lenIV >= 0 ? Decrypt(bytes, 4330, lenIV) : bytes;
            }
        }

        private static byte[] ReadBinary(Lexer lexer, int length)
        {
            // Exactly one space separates RD from the binary data.
            var start = lexer.Position + 1;
            length = Math.Max(0, Math.Min(length, lexer.End - start));
            var bytes = new byte[length];
            Buffer.BlockCopy(lexer.Data, start, bytes, 0, length);
            lexer.Position = start + length;
            return bytes;
        }

        private sealed class Type1Interpreter
        {
            private readonly Type1Font _font;
            private readonly double[] _stack = new double[64];
            private readonly List<double> _psStack = new List<double>();
            private readonly List<double> _flex = new List<double>();
            private int _sp;
            private double _x;
            private double _y;
            private bool _open;
            private bool _inFlex;
            private bool _done;

            public Type1Interpreter(Type1Font font) => _font = font;

            public PdfPath Path { get; } = new PdfPath();

            public double Width { get; private set; } = -1;

            public double SideBearingX { get; private set; }

            public void Run(byte[] code, int depth)
            {
                if (depth > 10)
                {
                    return;
                }

                var p = 0;
                while (p < code.Length && !_done)
                {
                    int v = code[p++];
                    if (v >= 32)
                    {
                        double n;
                        if (v <= 246)
                        {
                            n = v - 139;
                        }
                        else if (v <= 250)
                        {
                            n = ((v - 247) * 256) + code[p++] + 108;
                        }
                        else if (v <= 254)
                        {
                            n = (-(v - 251) * 256) - code[p++] - 108;
                        }
                        else
                        {
                            n = (code[p] << 24) | (code[p + 1] << 16) | (code[p + 2] << 8) | code[p + 3];
                            p += 4;
                        }

                        Push(n);
                        continue;
                    }

                    switch (v)
                    {
                        case 13: // hsbw
                            SideBearingX = Arg(0);
                            Width = Arg(1);
                            _x = SideBearingX;
                            _y = 0;
                            _sp = 0;
                            break;
                        case 9: // closepath
                            if (_open)
                            {
                                Path.Close();
                                _open = false;
                            }

                            _sp = 0;
                            break;
                        case 21: // rmoveto
                            MoveBy(Arg(0), Arg(1));
                            _sp = 0;
                            break;
                        case 22: // hmoveto
                            MoveBy(Arg(0), 0);
                            _sp = 0;
                            break;
                        case 4: // vmoveto
                            MoveBy(0, Arg(0));
                            _sp = 0;
                            break;
                        case 5: // rlineto
                            LineBy(Arg(0), Arg(1));
                            _sp = 0;
                            break;
                        case 6: // hlineto
                            LineBy(Arg(0), 0);
                            _sp = 0;
                            break;
                        case 7: // vlineto
                            LineBy(0, Arg(0));
                            _sp = 0;
                            break;
                        case 8: // rrcurveto
                            CurveBy(Arg(0), Arg(1), Arg(2), Arg(3), Arg(4), Arg(5));
                            _sp = 0;
                            break;
                        case 30: // vhcurveto
                            CurveBy(0, Arg(0), Arg(1), Arg(2), Arg(3), 0);
                            _sp = 0;
                            break;
                        case 31: // hvcurveto
                            CurveBy(Arg(0), 0, Arg(1), Arg(2), 0, Arg(3));
                            _sp = 0;
                            break;
                        case 10: // callsubr
                        {
                            var index = (int)Pop();
                            if (index >= 0 && index < _font._subrs.Count)
                            {
                                Run(_font._subrs[index], depth + 1);
                            }

                            break;
                        }

                        case 11: // return
                            return;
                        case 14: // endchar
                            if (_open)
                            {
                                Path.Close();
                                _open = false;
                            }

                            _done = true;
                            break;
                        case 1: // hstem
                        case 3: // vstem
                            _sp = 0;
                            break;
                        case 12:
                            Escape(code[p++], depth);
                            break;
                        default:
                            _sp = 0;
                            break;
                    }
                }
            }

            private void Escape(int op, int depth)
            {
                switch (op)
                {
                    case 7: // sbw
                        SideBearingX = Arg(0);
                        Width = Arg(2);
                        _x = Arg(0);
                        _y = Arg(1);
                        _sp = 0;
                        break;
                    case 6: // seac
                        Seac(Arg(1), Arg(2), Arg(3), (int)Arg(4), (int)Arg(5));
                        _done = true;
                        break;
                    case 12: // div
                    {
                        var b = Pop();
                        var a = Pop();
                        Push(b == 0 ? 0 : a / b);
                        break;
                    }

                    case 16: // callothersubr
                    {
                        var othersubr = (int)Pop();
                        var n = (int)Pop();
                        var args = new double[Math.Max(0, Math.Min(n, _sp))];
                        for (var i = args.Length - 1; i >= 0; i--)
                        {
                            args[i] = Pop();
                        }

                        OtherSubr(othersubr, args);
                        break;
                    }

                    case 17: // pop
                        if (_psStack.Count > 0)
                        {
                            Push(_psStack[_psStack.Count - 1]);
                            _psStack.RemoveAt(_psStack.Count - 1);
                        }

                        break;
                    case 33: // setcurrentpoint
                        _x = Arg(0);
                        _y = Arg(1);
                        _sp = 0;
                        break;
                    default: // dotsection, vstem3, hstem3 and others: hints only
                        _sp = 0;
                        break;
                }
            }

            private void OtherSubr(int index, double[] args)
            {
                switch (index)
                {
                    case 1: // start flex
                        _inFlex = true;
                        _flex.Clear();
                        break;
                    case 2: // add flex point
                        _flex.Add(_x);
                        _flex.Add(_y);
                        break;
                    case 0: // end flex: 7 points collected (reference point + 6)
                        _inFlex = false;
                        if (_flex.Count >= 14)
                        {
                            EnsureOpen();
                            Path.CubicTo(_flex[2], _flex[3], _flex[4], _flex[5], _flex[6], _flex[7]);
                            Path.CubicTo(_flex[8], _flex[9], _flex[10], _flex[11], _flex[12], _flex[13]);
                            _x = _flex[12];
                            _y = _flex[13];
                        }

                        // Leave end point for the two "pop" calls that follow.
                        _psStack.Add(_y);
                        _psStack.Add(_x);
                        break;
                    case 3: // hint replacement
                        _psStack.Add(3);
                        break;
                    default:
                        for (var i = args.Length - 1; i >= 0; i--)
                        {
                            _psStack.Add(args[i]);
                        }

                        break;
                }
            }

            private void Seac(double asb, double adx, double ady, int bchar, int achar)
            {
                var baseName = bchar >= 0 && bchar < 256 ? EncodingTables.Standard[bchar] : null;
                var accentName = achar >= 0 && achar < 256 ? EncodingTables.Standard[achar] : null;
                var baseGid = baseName != null ? _font.GlyphIdForName(baseName) : -1;
                var accentGid = accentName != null ? _font.GlyphIdForName(accentName) : -1;
                if (baseGid >= 0 && _font.GetGlyph(baseGid) is PdfPath b)
                {
                    Path.Append(b, PdfMatrix.Identity);
                }

                if (accentGid >= 0)
                {
                    var accent = new Type1Interpreter(_font);
                    accent.Run(_font._charStrings[_font._glyphNames[accentGid]], 0);
                    // As in the Type 1 spec / FreeType: the accent is shifted by (adx - asb, ady) relative to the base.
                    Path.Append(accent.Path, PdfMatrix.Translation(adx - asb, ady));
                }
            }

            private double Arg(int i) => i < _sp ? _stack[i] : 0;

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
                _x += dx;
                _y += dy;
                if (_inFlex)
                {
                    return;
                }

                if (_open)
                {
                    Path.Close();
                }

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
        }
    }
}

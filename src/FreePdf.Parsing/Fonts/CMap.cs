using System;
using System.Collections.Generic;
using System.Text;
using FreePdf.Parsing.IO;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>
    /// A CMap: splits byte strings into character codes (codespace ranges), maps codes to CIDs
    /// and/or to Unicode (ToUnicode CMaps).
    /// </summary>
    internal sealed class CMap
    {
        private readonly List<(byte[] Low, byte[] High)> _codespaces = new List<(byte[], byte[])>();
        private readonly Dictionary<long, int> _cidChars = new Dictionary<long, int>();
        private readonly List<(int Length, uint Low, uint High, int Cid)> _cidRanges = new List<(int, uint, uint, int)>();
        private readonly Dictionary<long, string> _unicode = new Dictionary<long, string>();
        private readonly List<(int Length, uint Low, uint High, string Start)> _unicodeRanges = new List<(int, uint, uint, string)>();

        private CMap()
        {
        }

        /// <summary>Whether this is a two-byte identity CMap (code = CID).</summary>
        public bool IsIdentity { get; private set; }

        /// <summary>Whether the writing mode is vertical.</summary>
        public bool IsVertical { get; private set; }

        public bool HasUnicode => _unicode.Count > 0 || _unicodeRanges.Count > 0;

        /// <summary>The predefined Identity-H / Identity-V CMap (also used for other predefined names we do not ship).</summary>
        public static CMap Identity(bool vertical)
        {
            var cmap = new CMap { IsIdentity = true, IsVertical = vertical };
            cmap._codespaces.Add((new byte[] { 0, 0 }, new byte[] { 0xFF, 0xFF }));
            return cmap;
        }

        public static CMap Parse(byte[] data, int defaultCodeLength = 1)
        {
            var cmap = new CMap();
            var lexer = new Lexer(data);
            var operands = new List<Token>();
            while (true)
            {
                var t = lexer.Next();
                if (t.Type == TokenType.Eof)
                {
                    break;
                }

                if (t.Type != TokenType.Keyword)
                {
                    if (t.Type == TokenType.ArrayStart)
                    {
                        // Only bfrange uses arrays; handled inside ReadBfRange.
                        continue;
                    }

                    operands.Add(t);
                    if (operands.Count > 8)
                    {
                        operands.RemoveAt(0);
                    }

                    continue;
                }

                switch (t.Text)
                {
                    case "begincodespacerange":
                        ReadPairs(lexer, "endcodespacerange", (lo, hi) =>
                        {
                            if (lo.Length == hi.Length && lo.Length >= 1 && lo.Length <= 4)
                            {
                                cmap._codespaces.Add((lo, hi));
                            }
                        });
                        break;
                    case "begincidchar":
                        ReadCidChars(lexer, cmap);
                        break;
                    case "begincidrange":
                        ReadCidRanges(lexer, cmap);
                        break;
                    case "beginbfchar":
                        ReadBfChars(lexer, cmap);
                        break;
                    case "beginbfrange":
                        ReadBfRanges(lexer, cmap);
                        break;
                    case "usecmap":
                        if (operands.Count > 0 && operands[operands.Count - 1].Type == TokenType.Name && operands[operands.Count - 1].Text!.StartsWith("Identity", StringComparison.Ordinal))
                        {
                            cmap.IsIdentity = true;
                            cmap._codespaces.Add((new byte[] { 0, 0 }, new byte[] { 0xFF, 0xFF }));
                        }

                        break;
                    case "def":
                        if (operands.Count >= 2 && operands[operands.Count - 2].Type == TokenType.Name && operands[operands.Count - 2].Text == "WMode")
                        {
                            cmap.IsVertical = operands[operands.Count - 1].Number == 1;
                        }

                        break;
                }

                operands.Clear();
            }

            if (cmap._codespaces.Count == 0)
            {
                var lo = new byte[defaultCodeLength];
                var hi = new byte[defaultCodeLength];
                for (var i = 0; i < hi.Length; i++)
                {
                    hi[i] = 0xFF;
                }

                cmap._codespaces.Add((lo, hi));
            }

            return cmap;
        }

        /// <summary>Reads the next code from <paramref name="bytes"/> at <paramref name="pos"/>; returns its length in bytes.</summary>
        public int NextCode(byte[] bytes, int pos, out uint code)
        {
            for (var length = 1; length <= 4; length++)
            {
                if (pos + length > bytes.Length)
                {
                    break;
                }

                foreach (var (low, high) in _codespaces)
                {
                    if (low.Length != length)
                    {
                        continue;
                    }

                    var match = true;
                    for (var i = 0; i < length && match; i++)
                    {
                        var b = bytes[pos + i];
                        match = b >= low[i] && b <= high[i];
                    }

                    if (match)
                    {
                        code = Read(bytes, pos, length);
                        return length;
                    }
                }
            }

            // No codespace matched: consume the shortest defined code length.
            var fallback = int.MaxValue;
            foreach (var (low, _) in _codespaces)
            {
                fallback = Math.Min(fallback, low.Length);
            }

            fallback = Math.Max(1, Math.Min(fallback == int.MaxValue ? 1 : fallback, bytes.Length - pos));
            code = Read(bytes, pos, fallback);
            return fallback;
        }

        public int ToCid(uint code, int length)
        {
            if (_cidChars.TryGetValue(Key(code, length), out var cid))
            {
                return cid;
            }

            foreach (var r in _cidRanges)
            {
                if (r.Length == length && code >= r.Low && code <= r.High)
                {
                    return r.Cid + (int)(code - r.Low);
                }
            }

            return IsIdentity || (_cidChars.Count == 0 && _cidRanges.Count == 0) ? (int)code : 0;
        }

        public string? ToUnicode(uint code, int length)
        {
            if (_unicode.TryGetValue(Key(code, length), out var text))
            {
                return text;
            }

            foreach (var r in _unicodeRanges)
            {
                if (r.Length == length && code >= r.Low && code <= r.High)
                {
                    return Increment(r.Start, (int)(code - r.Low));
                }
            }

            // Writers sometimes use a different code length in the ToUnicode map.
            for (var other = 1; other <= 4; other++)
            {
                if (other != length && _unicode.TryGetValue(Key(code, other), out text))
                {
                    return text;
                }
            }

            return null;
        }

        private static long Key(uint code, int length) => ((long)length << 32) | code;

        private static uint Read(byte[] bytes, int pos, int length)
        {
            uint v = 0;
            for (var i = 0; i < length; i++)
            {
                v = (v << 8) | bytes[pos + i];
            }

            return v;
        }

        private static string Increment(string start, int offset)
        {
            if (offset == 0 || start.Length == 0)
            {
                return start;
            }

            var chars = start.ToCharArray();
            chars[chars.Length - 1] = (char)(chars[chars.Length - 1] + offset);
            return new string(chars);
        }

        private static string DecodeUtf16(byte[] bytes)
        {
            if (bytes.Length == 1)
            {
                return ((char)bytes[0]).ToString();
            }

            return Encoding.BigEndianUnicode.GetString(bytes, 0, bytes.Length & ~1);
        }

        private static void ReadPairs(Lexer lexer, string end, Action<byte[], byte[]> pair)
        {
            while (true)
            {
                var a = lexer.Next();
                if (a.Type == TokenType.Eof || (a.Type == TokenType.Keyword && a.Text == end))
                {
                    return;
                }

                var b = lexer.Next();
                if (a.Type == TokenType.HexString && b.Type == TokenType.HexString)
                {
                    pair(a.Bytes!, b.Bytes!);
                }
            }
        }

        private static void ReadCidChars(Lexer lexer, CMap cmap)
        {
            while (true)
            {
                var a = lexer.Next();
                if (a.Type == TokenType.Eof || (a.Type == TokenType.Keyword && a.Text == "endcidchar"))
                {
                    return;
                }

                var cid = lexer.Next();
                if ((a.Type == TokenType.HexString || a.Type == TokenType.String) && cid.Type == TokenType.Integer && a.Bytes!.Length is int n && n >= 1 && n <= 4)
                {
                    cmap._cidChars[Key(Read(a.Bytes, 0, n), n)] = (int)cid.Number;
                }
            }
        }

        private static void ReadCidRanges(Lexer lexer, CMap cmap)
        {
            while (true)
            {
                var a = lexer.Next();
                if (a.Type == TokenType.Eof || (a.Type == TokenType.Keyword && a.Text == "endcidrange"))
                {
                    return;
                }

                var b = lexer.Next();
                var cid = lexer.Next();
                if (a.Bytes != null && b.Bytes != null && cid.Type == TokenType.Integer && a.Bytes.Length >= 1 && a.Bytes.Length <= 4 && a.Bytes.Length == b.Bytes.Length)
                {
                    cmap._cidRanges.Add((a.Bytes.Length, Read(a.Bytes, 0, a.Bytes.Length), Read(b.Bytes, 0, b.Bytes.Length), (int)cid.Number));
                }
            }
        }

        private static void ReadBfChars(Lexer lexer, CMap cmap)
        {
            while (true)
            {
                var a = lexer.Next();
                if (a.Type == TokenType.Eof || (a.Type == TokenType.Keyword && a.Text == "endbfchar"))
                {
                    return;
                }

                var dst = lexer.Next();
                if (a.Bytes == null || a.Bytes.Length < 1 || a.Bytes.Length > 4)
                {
                    continue;
                }

                string? text = dst.Type == TokenType.HexString || dst.Type == TokenType.String ? DecodeUtf16(dst.Bytes!)
                    : dst.Type == TokenType.Name ? GlyphList.ToUnicode(dst.Text) : null;
                if (text != null)
                {
                    cmap._unicode[Key(Read(a.Bytes, 0, a.Bytes.Length), a.Bytes.Length)] = text;
                }
            }
        }

        private static void ReadBfRanges(Lexer lexer, CMap cmap)
        {
            while (true)
            {
                var a = lexer.Next();
                if (a.Type == TokenType.Eof || (a.Type == TokenType.Keyword && a.Text == "endbfrange"))
                {
                    return;
                }

                var b = lexer.Next();
                var dst = lexer.Next();
                if (a.Bytes == null || b.Bytes == null || a.Bytes.Length < 1 || a.Bytes.Length > 4)
                {
                    continue;
                }

                var n = a.Bytes.Length;
                var low = Read(a.Bytes, 0, n);
                var high = Read(b.Bytes, 0, Math.Min(n, b.Bytes.Length));
                if (high < low || high - low > 65535)
                {
                    continue;
                }

                if (dst.Type == TokenType.ArrayStart)
                {
                    var code = low;
                    while (true)
                    {
                        var item = lexer.Next();
                        if (item.Type == TokenType.ArrayEnd || item.Type == TokenType.Eof)
                        {
                            break;
                        }

                        if (item.Bytes != null && code <= high)
                        {
                            cmap._unicode[Key(code, n)] = DecodeUtf16(item.Bytes);
                        }

                        code++;
                    }
                }
                else if (dst.Bytes != null)
                {
                    cmap._unicodeRanges.Add((n, low, high, DecodeUtf16(dst.Bytes)));
                }
            }
        }
    }
}

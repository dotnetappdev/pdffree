using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FreePdf.Parsing.IO
{
    internal enum TokenType
    {
        Eof,
        Integer,
        Real,
        String,
        HexString,
        Name,
        Keyword,
        ArrayStart,
        ArrayEnd,
        DictStart,
        DictEnd,
        BraceStart,
        BraceEnd,
    }

    internal struct Token
    {
        public TokenType Type;
        public double Number;
        public string? Text;
        public byte[]? Bytes;
        public int Position;

        public override string ToString() => $"{Type} {Text ?? Number.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>Splits PDF bytes into tokens. Lenient: malformed input yields best-effort tokens, never exceptions.</summary>
    internal sealed class Lexer
    {
        private readonly byte[] _data;
        private readonly int _end;

        public Lexer(byte[] data, int start = 0, int end = -1)
        {
            _data = data;
            Position = start;
            _end = end < 0 ? data.Length : Math.Min(end, data.Length);
        }

        public int Position { get; set; }

        public int End => _end;

        public byte[] Data => _data;

        public static bool IsWhitespace(int c) => c == 0x20 || c == 0x0A || c == 0x0D || c == 0x09 || c == 0x0C || c == 0x00;

        public static bool IsDelimiter(int c) => c == '(' || c == ')' || c == '<' || c == '>' || c == '[' || c == ']' || c == '{' || c == '}' || c == '/' || c == '%';

        public static bool IsRegular(int c) => !IsWhitespace(c) && !IsDelimiter(c);

        public int Peek() => Position < _end ? _data[Position] : -1;

        public void SkipWhitespace()
        {
            while (Position < _end)
            {
                var c = _data[Position];
                if (IsWhitespace(c))
                {
                    Position++;
                }
                else if (c == '%')
                {
                    while (Position < _end && _data[Position] != '\n' && _data[Position] != '\r')
                    {
                        Position++;
                    }
                }
                else
                {
                    break;
                }
            }
        }

        public Token Next()
        {
            SkipWhitespace();
            var token = new Token { Position = Position };
            if (Position >= _end)
            {
                token.Type = TokenType.Eof;
                return token;
            }

            var c = _data[Position];
            switch (c)
            {
                case (byte)'[':
                    Position++;
                    token.Type = TokenType.ArrayStart;
                    return token;
                case (byte)']':
                    Position++;
                    token.Type = TokenType.ArrayEnd;
                    return token;
                case (byte)'{':
                    Position++;
                    token.Type = TokenType.BraceStart;
                    return token;
                case (byte)'}':
                    Position++;
                    token.Type = TokenType.BraceEnd;
                    return token;
                case (byte)'(':
                    Position++;
                    token.Type = TokenType.String;
                    token.Bytes = ReadLiteralString();
                    return token;
                case (byte)'/':
                    Position++;
                    token.Type = TokenType.Name;
                    token.Text = ReadName();
                    return token;
                case (byte)'<':
                    if (Position + 1 < _end && _data[Position + 1] == '<')
                    {
                        Position += 2;
                        token.Type = TokenType.DictStart;
                        return token;
                    }

                    Position++;
                    token.Type = TokenType.HexString;
                    token.Bytes = ReadHexString();
                    return token;
                case (byte)'>':
                    Position++;
                    if (Peek() == '>')
                    {
                        Position++;
                    }

                    token.Type = TokenType.DictEnd;
                    return token;
                case (byte)')':
                    // Stray close paren: skip it.
                    Position++;
                    return Next();
            }

            if (c == '+' || c == '-' || c == '.' || (c >= '0' && c <= '9'))
            {
                if (TryReadNumber(ref token))
                {
                    return token;
                }
            }

            var start = Position;
            while (Position < _end && IsRegular(_data[Position]))
            {
                Position++;
            }

            if (Position == start)
            {
                Position++;
            }

            token.Type = TokenType.Keyword;
            token.Text = Latin1(start, Position - start);
            return token;
        }

        public string Latin1(int start, int length)
        {
            var chars = new char[length];
            for (var i = 0; i < length; i++)
            {
                chars[i] = (char)_data[start + i];
            }

            return new string(chars);
        }

        /// <summary>Reads an unsigned integer at the current position (after whitespace), or -1.</summary>
        public long ReadUnsignedInteger()
        {
            SkipWhitespace();
            long value = 0;
            var digits = 0;
            while (Position < _end && _data[Position] >= '0' && _data[Position] <= '9')
            {
                value = (value * 10) + (_data[Position] - '0');
                Position++;
                if (++digits > 18)
                {
                    return -1;
                }
            }

            return digits == 0 ? -1 : value;
        }

        /// <summary>Whether <paramref name="keyword"/> occurs at the current position (after whitespace), followed by a non-regular byte. Consumes it if so.</summary>
        public bool TryKeyword(string keyword)
        {
            SkipWhitespace();
            if (Position + keyword.Length > _end)
            {
                return false;
            }

            for (var i = 0; i < keyword.Length; i++)
            {
                if (_data[Position + i] != keyword[i])
                {
                    return false;
                }
            }

            var after = Position + keyword.Length;
            if (after < _end && IsRegular(_data[after]))
            {
                return false;
            }

            Position = after;
            return true;
        }

        private bool TryReadNumber(ref Token token)
        {
            var start = Position;
            var p = Position;
            var negative = false;

            // Accept repeated signs ("--5") leniently, like other readers do.
            while (p < _end && (_data[p] == '+' || _data[p] == '-'))
            {
                if (_data[p] == '-')
                {
                    negative = !negative;
                }

                p++;
            }

            double intPart = 0;
            var digits = 0;
            while (p < _end && _data[p] >= '0' && _data[p] <= '9')
            {
                intPart = (intPart * 10) + (_data[p] - '0');
                p++;
                digits++;
            }

            var isReal = false;
            double frac = 0;
            if (p < _end && _data[p] == '.')
            {
                isReal = true;
                p++;
                double scale = 0.1;
                while (p < _end && _data[p] >= '0' && _data[p] <= '9')
                {
                    frac += (_data[p] - '0') * scale;
                    scale /= 10;
                    p++;
                    digits++;
                }
            }

            if (digits == 0)
            {
                Position = start;
                return false;
            }

            // Tolerate a stray '-' inside a number ("0.00-5") by stopping there.
            Position = p;
            var value = intPart + frac;
            token.Type = isReal ? TokenType.Real : TokenType.Integer;
            token.Number = negative ? -value : value;
            return true;
        }

        private string ReadName()
        {
            var sb = new StringBuilder();
            var bytes = new List<byte>();
            while (Position < _end && IsRegular(_data[Position]))
            {
                var c = _data[Position];
                if (c == '#' && Position + 2 < _end && IsHex(_data[Position + 1]) && IsHex(_data[Position + 2]))
                {
                    bytes.Add((byte)((HexValue(_data[Position + 1]) << 4) | HexValue(_data[Position + 2])));
                    Position += 3;
                }
                else
                {
                    bytes.Add(c);
                    Position++;
                }
            }

            // Names are byte sequences; decode as UTF-8 when valid, otherwise Latin-1.
            var array = bytes.ToArray();
            var allAscii = true;
            foreach (var b in array)
            {
                if (b >= 0x80)
                {
                    allAscii = false;
                    break;
                }
            }

            if (allAscii)
            {
                return Latin1Of(array);
            }

            try
            {
                return new UTF8Encoding(false, true).GetString(array);
            }
            catch (DecoderFallbackException)
            {
                return Latin1Of(array);
            }
        }

        private static string Latin1Of(byte[] array)
        {
            var chars = new char[array.Length];
            for (var i = 0; i < array.Length; i++)
            {
                chars[i] = (char)array[i];
            }

            return new string(chars);
        }

        private byte[] ReadLiteralString()
        {
            var result = new List<byte>();
            var depth = 1;
            while (Position < _end)
            {
                var c = _data[Position++];
                switch (c)
                {
                    case (byte)'(':
                        depth++;
                        result.Add(c);
                        break;
                    case (byte)')':
                        if (--depth == 0)
                        {
                            return result.ToArray();
                        }

                        result.Add(c);
                        break;
                    case (byte)'\r':
                        // Unescaped end-of-line markers become a single LF.
                        if (Position < _end && _data[Position] == '\n')
                        {
                            Position++;
                        }

                        result.Add((byte)'\n');
                        break;
                    case (byte)'\\':
                        if (Position >= _end)
                        {
                            break;
                        }

                        var e = _data[Position++];
                        switch (e)
                        {
                            case (byte)'n': result.Add((byte)'\n'); break;
                            case (byte)'r': result.Add((byte)'\r'); break;
                            case (byte)'t': result.Add((byte)'\t'); break;
                            case (byte)'b': result.Add(8); break;
                            case (byte)'f': result.Add(12); break;
                            case (byte)'\r':
                                if (Position < _end && _data[Position] == '\n')
                                {
                                    Position++;
                                }

                                break;
                            case (byte)'\n':
                                break;
                            default:
                                if (e >= '0' && e <= '7')
                                {
                                    var value = e - '0';
                                    for (var i = 0; i < 2 && Position < _end && _data[Position] >= '0' && _data[Position] <= '7'; i++)
                                    {
                                        value = (value * 8) + (_data[Position++] - '0');
                                    }

                                    result.Add((byte)value);
                                }
                                else
                                {
                                    result.Add(e);
                                }

                                break;
                        }

                        break;
                    default:
                        result.Add(c);
                        break;
                }
            }

            return result.ToArray();
        }

        private byte[] ReadHexString()
        {
            var result = new List<byte>();
            var high = -1;
            while (Position < _end)
            {
                var c = _data[Position++];
                if (c == '>')
                {
                    break;
                }

                if (!IsHex(c))
                {
                    continue;
                }

                if (high < 0)
                {
                    high = HexValue(c);
                }
                else
                {
                    result.Add((byte)((high << 4) | HexValue(c)));
                    high = -1;
                }
            }

            if (high >= 0)
            {
                result.Add((byte)(high << 4));
            }

            return result.ToArray();
        }

        public static bool IsHex(int c) => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

        public static int HexValue(int c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;
    }
}

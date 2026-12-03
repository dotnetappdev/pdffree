using System.Collections.Generic;

namespace FreePdf.Parsing.IO
{
    /// <summary>Parses PDF objects from a token stream.</summary>
    internal sealed class ObjectParser
    {
        private const int MaxDepth = 256;
        private readonly Lexer _lexer;
        private readonly IPdfResolver? _resolver;

        public ObjectParser(Lexer lexer, IPdfResolver? resolver)
        {
            _lexer = lexer;
            _resolver = resolver;
        }

        public Lexer Lexer => _lexer;

        /// <summary>Parses one object. Returns null at end of input or on an unexpected keyword (which is left in <paramref name="keyword"/>).</summary>
        public PdfObject? Parse(out string? keyword) => Parse(_lexer.Next(), 0, out keyword);

        public PdfObject? Parse() => Parse(out _);

        private PdfObject? Parse(Token t, int depth, out string? keyword)
        {
            keyword = null;
            if (depth > MaxDepth)
            {
                return PdfNull.Instance;
            }

            switch (t.Type)
            {
                case TokenType.Integer:
                    return ParseNumberOrReference(t);
                case TokenType.Real:
                    return new PdfNumber(t.Number, false);
                case TokenType.String:
                    return new PdfString(t.Bytes!);
                case TokenType.HexString:
                    return new PdfString(t.Bytes!, true);
                case TokenType.Name:
                    return PdfName.Get(t.Text!);
                case TokenType.ArrayStart:
                    return ParseArray(depth);
                case TokenType.DictStart:
                    return ParseDictionary(depth);
                case TokenType.Keyword:
                    switch (t.Text)
                    {
                        case "true": return PdfBoolean.True;
                        case "false": return PdfBoolean.False;
                        case "null": return PdfNull.Instance;
                    }

                    keyword = t.Text;
                    return null;
                default:
                    keyword = t.Type == TokenType.Eof ? null : t.Type.ToString();
                    return null;
            }
        }

        private PdfObject ParseNumberOrReference(Token t)
        {
            var number = new PdfNumber(t.Number, true);
            if (t.Number < 0 || t.Number > int.MaxValue)
            {
                return number;
            }

            var save = _lexer.Position;
            var gen = _lexer.Next();
            if (gen.Type == TokenType.Integer && gen.Number >= 0)
            {
                var r = _lexer.Next();
                if (r.Type == TokenType.Keyword && r.Text == "R")
                {
                    return new PdfReference((int)t.Number, (int)gen.Number);
                }
            }

            _lexer.Position = save;
            return number;
        }

        private PdfArray ParseArray(int depth)
        {
            var items = new List<PdfObject>();
            while (true)
            {
                var t = _lexer.Next();
                if (t.Type == TokenType.ArrayEnd || t.Type == TokenType.Eof)
                {
                    break;
                }

                if (t.Type == TokenType.DictEnd)
                {
                    // Malformed: dictionary closed inside an array. Stop here.
                    _lexer.Position = t.Position;
                    break;
                }

                var o = Parse(t, depth + 1, out var kw);
                if (o != null)
                {
                    items.Add(o);
                }
                else if (kw == "endobj" || kw == "stream" || kw == "obj")
                {
                    _lexer.Position = t.Position;
                    break;
                }
            }

            return new PdfArray(items, _resolver);
        }

        private PdfDictionary ParseDictionary(int depth)
        {
            var items = new Dictionary<PdfName, PdfObject>();
            while (true)
            {
                var t = _lexer.Next();
                if (t.Type == TokenType.DictEnd || t.Type == TokenType.Eof)
                {
                    break;
                }

                if (t.Type != TokenType.Name)
                {
                    if (t.Type == TokenType.Keyword && (t.Text == "endobj" || t.Text == "stream" || t.Text == "obj"))
                    {
                        _lexer.Position = t.Position;
                        break;
                    }

                    // Skip junk keys.
                    continue;
                }

                var key = PdfName.Get(t.Text!);
                var valueToken = _lexer.Next();
                if (valueToken.Type == TokenType.DictEnd)
                {
                    break;
                }


                var value = Parse(valueToken, depth + 1, out var kw);
                if (value == null)
                {
                    if (kw == "endobj" || kw == "stream" || kw == "obj")
                    {
                        _lexer.Position = valueToken.Position;
                        break;
                    }

                    continue;
                }

                if (!(value is PdfNull))
                {
                    items[key] = value;
                }
            }

            return new PdfDictionary(items, _resolver);
        }
    }
}

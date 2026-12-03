using System.Collections.Generic;
using FreePdf.Parsing.IO;

namespace FreePdf.Parsing.Content
{
    /// <summary>One content-stream operation: operands followed by an operator.</summary>
    public readonly struct ContentOperation
    {
        internal ContentOperation(string op, List<PdfObject> operands)
        {
            Operator = op;
            Operands = operands;
        }

        /// <summary>The operator, for example "Tj".</summary>
        public string Operator { get; }

        /// <summary>The operands. For "BI" (inline image) there is one operand: a <see cref="PdfStream"/>.</summary>
        public IReadOnlyList<PdfObject> Operands { get; }
    }

    /// <summary>Splits a content stream into operations, including inline images.</summary>
    public static class ContentParser
    {
        private const int MaxOperands = 4096;

        /// <summary>Parses content bytes lazily.</summary>
        public static IEnumerable<ContentOperation> Parse(byte[] content)
        {
            var lexer = new Lexer(content);
            var parser = new ObjectParser(lexer, null);
            var operands = new List<PdfObject>();
            while (true)
            {
                var obj = parser.Parse(out var keyword);
                if (obj != null)
                {
                    if (operands.Count < MaxOperands)
                    {
                        operands.Add(obj);
                    }

                    continue;
                }

                if (keyword == null)
                {
                    if (lexer.Peek() < 0)
                    {
                        yield break;
                    }

                    // Stray delimiter such as "]" or ">>": skip it.
                    operands.Clear();
                    continue;
                }

                if (keyword == "BI")
                {
                    var image = ReadInlineImage(lexer, parser);
                    if (image != null)
                    {
                        yield return new ContentOperation("BI", new List<PdfObject> { image });
                    }

                    operands = new List<PdfObject>();
                    continue;
                }

                yield return new ContentOperation(keyword, operands);
                operands = new List<PdfObject>();
            }
        }

        private static PdfStream? ReadInlineImage(Lexer lexer, ObjectParser parser)
        {
            var dict = new PdfDictionary();
            while (true)
            {
                var key = parser.Parse(out var keyword);
                if (keyword == "ID" || (key == null && keyword == null))
                {
                    break;
                }

                if (key is PdfName name)
                {
                    var value = parser.Parse(out var kw2);
                    if (value != null)
                    {
                        dict.Set(name.Value, value);
                    }
                    else if (kw2 == "ID")
                    {
                        break;
                    }
                }
            }

            // Exactly one whitespace byte follows ID.
            var data = lexer.Data;
            var start = lexer.Position;
            if (start < lexer.End && Lexer.IsWhitespace(data[start]))
            {
                start++;
            }

            var end = -1;
            if (dict.Get("Length", "L") is PdfNumber len && len.Value > 0 && start + len.Value <= lexer.End)
            {
                end = start + len.IntValue;
            }
            else
            {
                for (var i = start; i + 1 < lexer.End; i++)
                {
                    if (data[i] == 'E' && data[i + 1] == 'I'
                        && (i == start || Lexer.IsWhitespace(data[i - 1]))
                        && (i + 2 >= lexer.End || Lexer.IsWhitespace(data[i + 2]) || Lexer.IsDelimiter(data[i + 2])))
                    {
                        end = i > start && Lexer.IsWhitespace(data[i - 1]) ? i - 1 : i;
                        break;
                    }
                }
            }

            if (end < 0)
            {
                lexer.Position = lexer.End;
                return null;
            }

            var bytes = new byte[end - start];
            System.Buffer.BlockCopy(data, start, bytes, 0, bytes.Length);
            lexer.Position = end;
            lexer.TryKeyword("EI");
            return new PdfStream(dict, bytes);
        }
    }
}

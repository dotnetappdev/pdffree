using System;
using System.Collections.Generic;

namespace FreePdf.Layout.Barcodes
{
    /// <summary>
    /// A Code 128 barcode (ISO/IEC 15417). Printable ASCII is encoded in code set B, and runs of
    /// four or more digits switch to code set C, which packs two digits into each symbol.
    /// </summary>
    public sealed class Code128
    {
        private static readonly string[] Patterns =
        {
            "212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312", "132212", "221213",
            "221312", "231212", "112232", "122132", "122231", "113222", "123122", "123221", "223211", "221132",
            "221231", "213212", "223112", "312131", "311222", "321122", "321221", "312212", "322112", "322211",
            "212123", "212321", "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
            "231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121", "313121", "211331",
            "231131", "213113", "213311", "213131", "311123", "311321", "331121", "312113", "312311", "332111",
            "314111", "221411", "431111", "111224", "111422", "121124", "121421", "141122", "141221", "112214",
            "112412", "122114", "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
            "111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112", "421211", "212141",
            "214121", "412121", "111143", "111341", "131141", "114113", "114311", "411113", "411311", "113141",
            "114131", "311141", "411131", "211412", "211214", "211232", "2331112",
        };

        private const int CodeC = 99;
        private const int CodeB = 100;
        private const int StartB = 104;
        private const int StartC = 105;
        private const int Stop = 106;

        private Code128(string text, int[] symbols, int[] widths)
        {
            Text = text;
            Symbols = symbols;
            Widths = widths;
        }

        /// <summary>The encoded text.</summary>
        public string Text { get; }

        /// <summary>The symbol values, from the start symbol to the check symbol (the stop symbol is not included).</summary>
        public IReadOnlyList<int> Symbols { get; }

        /// <summary>Bar and space widths in modules, starting with a bar and alternating. The quiet zones are not included.</summary>
        public IReadOnlyList<int> Widths { get; }

        /// <summary>The total width in modules, not counting the quiet zones (10 modules each side).</summary>
        public int ModuleCount
        {
            get
            {
                var sum = 0;
                foreach (var w in Widths)
                {
                    sum += w;
                }

                return sum;
            }
        }

        /// <summary>Encodes printable ASCII text (characters 32 to 126).</summary>
        /// <param name="text">The text to encode.</param>
        /// <exception cref="ArgumentException">The text is empty or has characters outside printable ASCII.</exception>
        public static Code128 Encode(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                throw new ArgumentException("A barcode needs some text.", nameof(text));
            }

            foreach (var c in text)
            {
                if (c < 32 || c > 126)
                {
                    throw new ArgumentException($"Code 128 here encodes printable ASCII only; '{c}' (U+{(int)c:X4}) is not.", nameof(text));
                }
            }

            var symbols = new List<int>();
            var i = 0;
            var setC = DigitRun(text, 0) >= 4 || (DigitRun(text, 0) == text.Length && text.Length % 2 == 0);
            symbols.Add(setC ? StartC : StartB);
            while (i < text.Length)
            {
                if (setC)
                {
                    if (DigitRun(text, i) >= 2)
                    {
                        symbols.Add((text[i] - '0') * 10 + (text[i + 1] - '0'));
                        i += 2;
                        continue;
                    }

                    symbols.Add(CodeB);
                    setC = false;
                }

                var run = DigitRun(text, i);
                // Switch to C for runs of four or more digits; an odd run sends its first digit in B.
                if (run >= 4)
                {
                    if (run % 2 == 1)
                    {
                        symbols.Add(text[i] - 32);
                        i++;
                    }

                    symbols.Add(CodeC);
                    setC = true;
                    continue;
                }

                symbols.Add(text[i] - 32);
                i++;
            }

            var check = symbols[0];
            for (var n = 1; n < symbols.Count; n++)
            {
                check += n * symbols[n];
            }

            symbols.Add(check % 103);

            var widths = new List<int>();
            foreach (var s in symbols)
            {
                AddPattern(widths, Patterns[s]);
            }

            AddPattern(widths, Patterns[Stop]);
            return new Code128(text, symbols.ToArray(), widths.ToArray());
        }

        private static void AddPattern(List<int> widths, string pattern)
        {
            foreach (var c in pattern)
            {
                widths.Add(c - '0');
            }
        }

        private static int DigitRun(string text, int start)
        {
            var i = start;
            while (i < text.Length && text[i] >= '0' && text[i] <= '9')
            {
                i++;
            }

            return i - start;
        }
    }
}

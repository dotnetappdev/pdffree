using System.Collections.Generic;

namespace FreePdf.Parsing.Filters
{
    /// <summary>LZW decoder (variable code width 9-12 bits, MSB first).</summary>
    internal static class Lzw
    {
        public static byte[] Decode(byte[] data, int earlyChange)
        {
            var output = new List<byte>(data.Length * 3);
            var table = new List<byte[]>(4096);
            void Reset()
            {
                table.Clear();
                for (var i = 0; i < 256; i++)
                {
                    table.Add(new[] { (byte)i });
                }

                table.Add(new byte[0]); // 256 clear
                table.Add(new byte[0]); // 257 EOD
            }

            Reset();
            var codeLength = 9;
            var bitBuffer = 0;
            var bitCount = 0;
            byte[]? previous = null;
            foreach (var b in data)
            {
                bitBuffer = (bitBuffer << 8) | b;
                bitCount += 8;
                while (bitCount >= codeLength)
                {
                    var code = (bitBuffer >> (bitCount - codeLength)) & ((1 << codeLength) - 1);
                    bitCount -= codeLength;
                    if (code == 256)
                    {
                        Reset();
                        codeLength = 9;
                        previous = null;
                        continue;
                    }

                    if (code == 257)
                    {
                        return output.ToArray();
                    }

                    byte[] entry;
                    if (code < table.Count)
                    {
                        entry = table[code];
                        if (previous != null)
                        {
                            table.Add(Append(previous, entry[0]));
                        }
                    }
                    else if (previous != null)
                    {
                        entry = Append(previous, previous[0]);
                        table.Add(entry);
                    }
                    else
                    {
                        return output.ToArray();
                    }

                    output.AddRange(entry);
                    previous = entry;
                    var limit = (1 << codeLength) - earlyChange;
                    if (table.Count >= limit && codeLength < 12)
                    {
                        codeLength++;
                    }
                }
            }

            return output.ToArray();
        }

        private static byte[] Append(byte[] a, byte b)
        {
            var result = new byte[a.Length + 1];
            a.CopyTo(result, 0);
            result[a.Length] = b;
            return result;
        }
    }
}

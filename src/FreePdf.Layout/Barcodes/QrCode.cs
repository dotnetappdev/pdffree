using System;
using System.Collections.Generic;
using System.Text;

namespace FreePdf.Layout.Barcodes
{
    /// <summary>How much of a QR code can be damaged and still be read. Higher levels make bigger codes.</summary>
    public enum QrErrorCorrection
    {
        /// <summary>About 7% of the code can be restored.</summary>
        Low,

        /// <summary>About 15% of the code can be restored. The usual choice.</summary>
        Medium,

        /// <summary>About 25% of the code can be restored.</summary>
        Quartile,

        /// <summary>About 30% of the code can be restored.</summary>
        High,
    }

    /// <summary>
    /// A QR code (ISO/IEC 18004, model 2, versions 1 to 40). Text is encoded in numeric,
    /// alphanumeric or byte (UTF-8) mode, whichever is smallest for the whole text.
    /// </summary>
    public sealed class QrCode
    {
        private const string Alphanumeric = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

        // Index [level][version]; levels in the order Low, Medium, Quartile, High.
        private static readonly int[][] EccPerBlock =
        {
            new[] { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new[] { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
            new[] { -1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new[] { -1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
        };

        private static readonly int[][] BlockCount =
        {
            new[] { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
            new[] { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
            new[] { -1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
            new[] { -1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 },
        };

        private readonly bool[,] _modules; // [y, x]
        private readonly bool[,] _function;

        private QrCode(int version, QrErrorCorrection level)
        {
            Version = version;
            ErrorCorrection = level;
            Size = version * 4 + 17;
            _modules = new bool[Size, Size];
            _function = new bool[Size, Size];
        }

        /// <summary>The version, 1 to 40. Version n has 4n + 17 modules a side.</summary>
        public int Version { get; }

        /// <summary>The error correction level.</summary>
        public QrErrorCorrection ErrorCorrection { get; }

        /// <summary>The number of modules a side, not counting the quiet zone.</summary>
        public int Size { get; }

        /// <summary>The mask pattern used, 0 to 7.</summary>
        public int Mask { get; private set; }

        /// <summary>Whether the module at column <paramref name="x"/>, row <paramref name="y"/> is dark.</summary>
        /// <param name="x">Column, from 0 at the left.</param>
        /// <param name="y">Row, from 0 at the top.</param>
        public bool this[int x, int y] => x >= 0 && y >= 0 && x < Size && y < Size && _modules[y, x];

        /// <summary>Encodes text in the smallest version that holds it.</summary>
        /// <param name="text">The text. Anything outside the numeric and alphanumeric sets is sent as UTF-8.</param>
        /// <param name="errorCorrection">The error correction level.</param>
        /// <exception cref="ArgumentException">The text is too long for a version 40 code.</exception>
        public static QrCode Encode(string text, QrErrorCorrection errorCorrection = QrErrorCorrection.Medium)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            int mode;
            int count;
            byte[] bytes = Array.Empty<byte>();
            if (IsNumeric(text))
            {
                mode = 1;
                count = text.Length;
            }
            else if (IsAlphanumeric(text))
            {
                mode = 2;
                count = text.Length;
            }
            else
            {
                mode = 4;
                bytes = Encoding.UTF8.GetBytes(text);
                count = bytes.Length;
            }

            var level = (int)errorCorrection;
            for (var version = 1; version <= 40; version++)
            {
                var capacityBits = DataCodewords(version, level) * 8;
                var countBits = CountBits(mode, version);
                if (count >= 1 << countBits)
                {
                    continue;
                }

                var bits = new BitWriter();
                bits.Add(mode, 4);
                bits.Add(count, countBits);
                if (mode == 1)
                {
                    for (var i = 0; i < text.Length; i += 3)
                    {
                        var n = Math.Min(3, text.Length - i);
                        bits.Add(int.Parse(text.Substring(i, n), System.Globalization.CultureInfo.InvariantCulture), n * 3 + 1);
                    }
                }
                else if (mode == 2)
                {
                    for (var i = 0; i < text.Length; i += 2)
                    {
                        if (i + 1 < text.Length)
                        {
                            bits.Add(Alphanumeric.IndexOf(text[i]) * 45 + Alphanumeric.IndexOf(text[i + 1]), 11);
                        }
                        else
                        {
                            bits.Add(Alphanumeric.IndexOf(text[i]), 6);
                        }
                    }
                }
                else
                {
                    foreach (var b in bytes)
                    {
                        bits.Add(b, 8);
                    }
                }

                if (bits.Count > capacityBits)
                {
                    continue;
                }

                bits.Add(0, Math.Min(4, capacityBits - bits.Count));
                bits.Add(0, (8 - bits.Count % 8) % 8);
                for (var pad = 0xEC; bits.Count < capacityBits; pad ^= 0xEC ^ 0x11)
                {
                    bits.Add(pad, 8);
                }

                var qr = new QrCode(version, errorCorrection);
                qr.Build(bits.ToBytes());
                return qr;
            }

            throw new ArgumentException("The text is too long for a QR code at this error correction level.", nameof(text));
        }

        private static bool IsNumeric(string text)
        {
            foreach (var c in text)
            {
                if (c < '0' || c > '9')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsAlphanumeric(string text)
        {
            foreach (var c in text)
            {
                if (Alphanumeric.IndexOf(c) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static int CountBits(int mode, int version)
        {
            var range = version <= 9 ? 0 : version <= 26 ? 1 : 2;
            switch (mode)
            {
                case 1: return new[] { 10, 12, 14 }[range];
                case 2: return new[] { 9, 11, 13 }[range];
                default: return new[] { 8, 16, 16 }[range];
            }
        }

        private static int RawDataModules(int version)
        {
            var result = (16 * version + 128) * version + 64;
            if (version >= 2)
            {
                var align = version / 7 + 2;
                result -= (25 * align - 10) * align - 55;
                if (version >= 7)
                {
                    result -= 36;
                }
            }

            return result;
        }

        private static int DataCodewords(int version, int level) =>
            RawDataModules(version) / 8 - EccPerBlock[level][version] * BlockCount[level][version];

        private void Build(byte[] data)
        {
            DrawFunctionPatterns();
            DrawCodewords(AddErrorCorrection(data));

            var best = -1;
            var bestPenalty = int.MaxValue;
            for (var mask = 0; mask < 8; mask++)
            {
                ApplyMask(mask);
                DrawFormatBits(mask);
                var penalty = Penalty();
                if (penalty < bestPenalty)
                {
                    best = mask;
                    bestPenalty = penalty;
                }

                ApplyMask(mask); // XOR again to undo
            }

            Mask = best;
            ApplyMask(best);
            DrawFormatBits(best);
        }

        private void Set(int x, int y, bool dark)
        {
            _modules[y, x] = dark;
            _function[y, x] = true;
        }

        private void DrawFunctionPatterns()
        {
            for (var i = 0; i < Size; i++)
            {
                Set(6, i, i % 2 == 0);
                Set(i, 6, i % 2 == 0);
            }

            DrawFinder(3, 3);
            DrawFinder(Size - 4, 3);
            DrawFinder(3, Size - 4);

            var positions = AlignmentPositions();
            var last = positions.Length - 1;
            for (var i = 0; i < positions.Length; i++)
            {
                for (var j = 0; j < positions.Length; j++)
                {
                    if ((i == 0 && j == 0) || (i == 0 && j == last) || (i == last && j == 0))
                    {
                        continue;
                    }

                    for (var dy = -2; dy <= 2; dy++)
                    {
                        for (var dx = -2; dx <= 2; dx++)
                        {
                            Set(positions[i] + dx, positions[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                        }
                    }
                }
            }

            DrawFormatBits(0); // reserve the area; redrawn once the mask is chosen

            if (Version >= 7)
            {
                var rem = Version;
                for (var i = 0; i < 12; i++)
                {
                    rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
                }

                var bits = (Version << 12) | rem;
                for (var i = 0; i < 18; i++)
                {
                    var dark = ((bits >> i) & 1) != 0;
                    int a = Size - 11 + i % 3, b = i / 3;
                    Set(a, b, dark);
                    Set(b, a, dark);
                }
            }
        }

        private void DrawFinder(int cx, int cy)
        {
            for (var dy = -4; dy <= 4; dy++)
            {
                for (var dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x >= 0 && y >= 0 && x < Size && y < Size)
                    {
                        var dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        Set(x, y, dist != 2 && dist != 4);
                    }
                }
            }
        }

        private int[] AlignmentPositions()
        {
            if (Version == 1)
            {
                return Array.Empty<int>();
            }

            var count = Version / 7 + 2;
            var step = Version == 32 ? 26 : (Version * 4 + count * 2 + 1) / (count * 2 - 2) * 2;
            var result = new int[count];
            result[0] = 6;
            for (int i = count - 1, pos = Size - 7; i >= 1; i--, pos -= step)
            {
                result[i] = pos;
            }

            return result;
        }

        private void DrawFormatBits(int mask)
        {
            var levelBits = new[] { 1, 0, 3, 2 }[(int)ErrorCorrection];
            var data = (levelBits << 3) | mask;
            var rem = data;
            for (var i = 0; i < 10; i++)
            {
                rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            }

            var bits = ((data << 10) | rem) ^ 0x5412;
            bool Bit(int i) => ((bits >> i) & 1) != 0;

            for (var i = 0; i <= 5; i++)
            {
                Set(8, i, Bit(i));
            }

            Set(8, 7, Bit(6));
            Set(8, 8, Bit(7));
            Set(7, 8, Bit(8));
            for (var i = 9; i < 15; i++)
            {
                Set(14 - i, 8, Bit(i));
            }

            for (var i = 0; i < 8; i++)
            {
                Set(Size - 1 - i, 8, Bit(i));
            }

            for (var i = 8; i < 15; i++)
            {
                Set(8, Size - 15 + i, Bit(i));
            }

            Set(8, Size - 8, true); // the dark module
        }

        private byte[] AddErrorCorrection(byte[] data)
        {
            var level = (int)ErrorCorrection;
            var blocks = BlockCount[level][Version];
            var eccLength = EccPerBlock[level][Version];
            var raw = RawDataModules(Version) / 8;
            var shortBlocks = blocks - raw % blocks;
            var shortLength = raw / blocks;
            var divisor = ReedSolomonDivisor(eccLength);

            var all = new List<byte[]>();
            for (int i = 0, k = 0; i < blocks; i++)
            {
                var dataLength = shortLength - eccLength + (i < shortBlocks ? 0 : 1);
                var block = new byte[shortLength + 1];
                Array.Copy(data, k, block, 0, dataLength);
                var ecc = ReedSolomonRemainder(data, k, dataLength, divisor);
                k += dataLength;
                // Short blocks leave a gap at shortLength - eccLength so every block lines up.
                Array.Copy(ecc, 0, block, shortLength + 1 - eccLength, eccLength);
                all.Add(block);
            }

            var result = new List<byte>(raw);
            for (var i = 0; i <= shortLength; i++)
            {
                for (var j = 0; j < all.Count; j++)
                {
                    if (i != shortLength - eccLength || j >= shortBlocks)
                    {
                        result.Add(all[j][i]);
                    }
                }
            }

            return result.ToArray();
        }

        private static byte[] ReedSolomonDivisor(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            var root = 1;
            for (var i = 0; i < degree; i++)
            {
                for (var j = 0; j < result.Length; j++)
                {
                    result[j] = Multiply(result[j], root);
                    if (j + 1 < result.Length)
                    {
                        result[j] ^= result[j + 1];
                    }
                }

                root = Multiply(root, 2);
            }

            return result;
        }

        private static byte[] ReedSolomonRemainder(byte[] data, int offset, int length, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            for (var n = 0; n < length; n++)
            {
                var factor = data[offset + n] ^ result[0];
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (var i = 0; i < result.Length; i++)
                {
                    result[i] ^= Multiply(divisor[i], factor);
                }
            }

            return result;
        }

        private static byte Multiply(int x, int y)
        {
            var z = 0;
            for (var i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }

            return (byte)z;
        }

        private void DrawCodewords(byte[] data)
        {
            var i = 0;
            for (var right = Size - 1; right >= 1; right -= 2)
            {
                if (right == 6)
                {
                    right = 5;
                }

                for (var vert = 0; vert < Size; vert++)
                {
                    for (var j = 0; j < 2; j++)
                    {
                        var x = right - j;
                        var upward = ((right + 1) & 2) == 0;
                        var y = upward ? Size - 1 - vert : vert;
                        if (!_function[y, x] && i < data.Length * 8)
                        {
                            _modules[y, x] = ((data[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                            i++;
                        }
                    }
                }
            }
        }

        private void ApplyMask(int mask)
        {
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    bool invert;
                    switch (mask)
                    {
                        case 0: invert = (x + y) % 2 == 0; break;
                        case 1: invert = y % 2 == 0; break;
                        case 2: invert = x % 3 == 0; break;
                        case 3: invert = (x + y) % 3 == 0; break;
                        case 4: invert = (x / 3 + y / 2) % 2 == 0; break;
                        case 5: invert = x * y % 2 + x * y % 3 == 0; break;
                        case 6: invert = (x * y % 2 + x * y % 3) % 2 == 0; break;
                        default: invert = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                    }

                    if (invert && !_function[y, x])
                    {
                        _modules[y, x] = !_modules[y, x];
                    }
                }
            }
        }

        private int Penalty()
        {
            var penalty = 0;
            var dark = 0;

            for (var pass = 0; pass < 2; pass++)
            {
                for (var a = 0; a < Size; a++)
                {
                    var run = 0;
                    var color = false;
                    var history = 0; // last 11 modules, newest in bit 0
                    for (var b = 0; b < Size; b++)
                    {
                        var m = pass == 0 ? _modules[a, b] : _modules[b, a];
                        if (b == 0 || m != color)
                        {
                            color = m;
                            run = 1;
                        }
                        else if (++run == 5)
                        {
                            penalty += 3;
                        }
                        else if (run > 5)
                        {
                            penalty++;
                        }

                        history = ((history << 1) | (m ? 1 : 0)) & 0x7FF;
                        if (b >= 10 && (history == 0x5D0 || history == 0x05D))
                        {
                            penalty += 40; // 1:1:3:1:1 finder-like pattern next to four light modules
                        }
                    }
                }
            }

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    if (_modules[y, x])
                    {
                        dark++;
                    }

                    if (x + 1 < Size && y + 1 < Size)
                    {
                        var c = _modules[y, x];
                        if (c == _modules[y, x + 1] && c == _modules[y + 1, x] && c == _modules[y + 1, x + 1])
                        {
                            penalty += 3;
                        }
                    }
                }
            }

            var total = Size * Size;
            var k = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
            return penalty + k * 10;
        }

        private sealed class BitWriter
        {
            private readonly List<bool> _bits = new List<bool>();

            public int Count => _bits.Count;

            public void Add(int value, int length)
            {
                for (var i = length - 1; i >= 0; i--)
                {
                    _bits.Add(((value >> i) & 1) != 0);
                }
            }

            public byte[] ToBytes()
            {
                var result = new byte[_bits.Count / 8];
                for (var i = 0; i < result.Length * 8; i++)
                {
                    if (_bits[i])
                    {
                        result[i >> 3] |= (byte)(0x80 >> (i & 7));
                    }
                }

                return result;
            }
        }
    }
}

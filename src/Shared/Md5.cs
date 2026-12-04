using System;
using System.Security.Cryptography;

namespace FreePdf.Internal
{
    /// <summary>
    /// MD5 (RFC 1321) in managed code. PDF needs MD5 for file IDs and the RC4/AES-128 security
    /// handlers, and the platform's MD5 is missing in some runtimes, such as .NET in the browser.
    /// Not for security purposes.
    /// </summary>
    internal sealed class Md5 : HashAlgorithm
    {
        private static readonly int[] Shifts =
        {
            7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22,
            5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20,
            4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23,
            6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21,
        };

        private static readonly uint[] K =
        {
            0xd76aa478, 0xe8c7b756, 0x242070db, 0xc1bdceee, 0xf57c0faf, 0x4787c62a, 0xa8304613, 0xfd469501,
            0x698098d8, 0x8b44f7af, 0xffff5bb1, 0x895cd7be, 0x6b901122, 0xfd987193, 0xa679438e, 0x49b40821,
            0xf61e2562, 0xc040b340, 0x265e5a51, 0xe9b6c7aa, 0xd62f105d, 0x02441453, 0xd8a1e681, 0xe7d3fbc8,
            0x21e1cde6, 0xc33707d6, 0xf4d50d87, 0x455a14ed, 0xa9e3e905, 0xfcefa3f8, 0x676f02d9, 0x8d2a4c8a,
            0xfffa3942, 0x8771f681, 0x6d9d6122, 0xfde5380c, 0xa4beea44, 0x4bdecfa9, 0xf6bb4b60, 0xbebfbc70,
            0x289b7ec6, 0xeaa127fa, 0xd4ef3085, 0x04881d05, 0xd9d4d039, 0xe6db99e5, 0x1fa27cf8, 0xc4ac5665,
            0xf4292244, 0x432aff97, 0xab9423a7, 0xfc93a039, 0x655b59c3, 0x8f0ccc92, 0xffeff47d, 0x85845dd1,
            0x6fa87e4f, 0xfe2ce6e0, 0xa3014314, 0x4e0811a1, 0xf7537e82, 0xbd3af235, 0x2ad7d2bb, 0xeb86d391,
        };

        private readonly byte[] _block = new byte[64];
        private readonly uint[] _words = new uint[16];
        private uint _a, _b, _c, _d;
        private int _blockLength;
        private long _totalLength;

        public Md5()
        {
            HashSizeValue = 128;
            Initialize();
        }

        public override void Initialize()
        {
            _a = 0x67452301;
            _b = 0xefcdab89;
            _c = 0x98badcfe;
            _d = 0x10325476;
            _blockLength = 0;
            _totalLength = 0;
        }

        protected override void HashCore(byte[] array, int ibStart, int cbSize)
        {
            _totalLength += cbSize;
            while (cbSize > 0)
            {
                var n = Math.Min(64 - _blockLength, cbSize);
                Buffer.BlockCopy(array, ibStart, _block, _blockLength, n);
                _blockLength += n;
                ibStart += n;
                cbSize -= n;
                if (_blockLength == 64)
                {
                    ProcessBlock();
                    _blockLength = 0;
                }
            }
        }

        protected override byte[] HashFinal()
        {
            var bits = _totalLength * 8;
            var padLength = (_blockLength < 56 ? 56 : 120) - _blockLength;
            var padding = new byte[padLength + 8];
            padding[0] = 0x80;
            for (var i = 0; i < 8; i++)
            {
                padding[padLength + i] = (byte)(bits >> (8 * i));
            }

            var total = _totalLength;
            HashCore(padding, 0, padding.Length);
            _totalLength = total;

            var result = new byte[16];
            var state = new[] { _a, _b, _c, _d };
            for (var i = 0; i < 4; i++)
            {
                for (var j = 0; j < 4; j++)
                {
                    result[i * 4 + j] = (byte)(state[i] >> (8 * j));
                }
            }

            return result;
        }

        private void ProcessBlock()
        {
            for (var i = 0; i < 16; i++)
            {
                _words[i] = (uint)(_block[i * 4] | _block[i * 4 + 1] << 8 | _block[i * 4 + 2] << 16 | _block[i * 4 + 3] << 24);
            }

            uint a = _a, b = _b, c = _c, d = _d;
            for (var i = 0; i < 64; i++)
            {
                uint f;
                int g;
                if (i < 16)
                {
                    f = (b & c) | (~b & d);
                    g = i;
                }
                else if (i < 32)
                {
                    f = (d & b) | (~d & c);
                    g = (5 * i + 1) % 16;
                }
                else if (i < 48)
                {
                    f = b ^ c ^ d;
                    g = (3 * i + 5) % 16;
                }
                else
                {
                    f = c ^ (b | ~d);
                    g = (7 * i) % 16;
                }

                var temp = d;
                d = c;
                c = b;
                var sum = a + f + K[i] + _words[g];
                b += (sum << Shifts[i]) | (sum >> (32 - Shifts[i]));
                a = temp;
            }

            _a += a;
            _b += b;
            _c += c;
            _d += d;
        }
    }
}

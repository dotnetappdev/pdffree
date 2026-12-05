using System;
using System.Security.Cryptography;

namespace FreePdf.Internal
{
    /// <summary>
    /// AES-CBC (FIPS 197) for the PDF security handlers. It uses the platform's AES where there is one, and
    /// managed code where there is not, such as .NET in the browser (Blazor WebAssembly).
    /// </summary>
    internal static class AesCipher
    {
        private static readonly byte[] SBox = BuildSBox();
        private static readonly byte[] InverseSBox = Invert(SBox);
        private static readonly Lazy<bool> PlatformWorks = new Lazy<bool>(ProbePlatform);

        /// <summary>Uses the managed code even where the platform has AES (for tests: both give the same bytes).</summary>
        internal static bool ForceManaged { get; set; }

        private static bool Platform => !ForceManaged && PlatformWorks.Value;

        /// <summary>Encrypts with AES-CBC; <paramref name="pad"/> adds PKCS#7 padding, otherwise the data must be whole blocks.</summary>
        public static byte[] EncryptCbc(byte[] key, byte[] iv, byte[] data, bool pad)
            => Platform ? PlatformEncrypt(key, iv, data, pad) : ManagedEncryptCbc(key, iv, data, pad);

        /// <summary>Decrypts whole blocks of AES-CBC from <paramref name="offset"/>, leaving any padding in place.</summary>
        public static byte[] DecryptCbc(byte[] key, byte[] iv, byte[] data, int offset, int count)
            => Platform ? PlatformDecrypt(key, iv, data, offset, count) : ManagedDecryptCbc(key, iv, data, offset, count);

        internal static byte[] ManagedEncryptCbc(byte[] key, byte[] iv, byte[] data, bool pad)
        {
            var padding = pad ? 16 - (data.Length % 16) : 0;
            if (!pad && data.Length % 16 != 0)
            {
                throw new ArgumentException("Without padding the data must be a whole number of 16-byte blocks.", nameof(data));
            }

            var output = new byte[data.Length + padding];
            Buffer.BlockCopy(data, 0, output, 0, data.Length);
            for (var i = data.Length; i < output.Length; i++)
            {
                output[i] = (byte)padding;
            }

            var roundKeys = ExpandKey(key);
            var previous = (byte[])iv.Clone();
            var block = new byte[16];
            for (var offset = 0; offset < output.Length; offset += 16)
            {
                for (var i = 0; i < 16; i++)
                {
                    block[i] = (byte)(output[offset + i] ^ previous[i]);
                }

                EncryptBlock(block, roundKeys);
                Buffer.BlockCopy(block, 0, output, offset, 16);
                Buffer.BlockCopy(block, 0, previous, 0, 16);
            }

            return output;
        }

        internal static byte[] ManagedDecryptCbc(byte[] key, byte[] iv, byte[] data, int offset, int count)
        {
            count &= ~15;
            var roundKeys = ExpandKey(key);
            var output = new byte[count];
            var previous = (byte[])iv.Clone();
            var block = new byte[16];
            for (var n = 0; n < count; n += 16)
            {
                Buffer.BlockCopy(data, offset + n, block, 0, 16);
                DecryptBlock(block, roundKeys);
                for (var i = 0; i < 16; i++)
                {
                    output[n + i] = (byte)(block[i] ^ previous[i]);
                }

                Buffer.BlockCopy(data, offset + n, previous, 0, 16);
            }

            return output;
        }

        private static bool ProbePlatform()
        {
            try
            {
                PlatformEncrypt(new byte[16], new byte[16], new byte[16], pad: false);
                return true;
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is CryptographicException)
            {
                return false;
            }
        }

        private static byte[] PlatformEncrypt(byte[] key, byte[] iv, byte[] data, bool pad)
        {
            using var aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = pad ? PaddingMode.PKCS7 : PaddingMode.None;
            aes.Key = key;
            aes.IV = iv;
            using var encryptor = aes.CreateEncryptor();
            return encryptor.TransformFinalBlock(data, 0, data.Length);
        }

        private static byte[] PlatformDecrypt(byte[] key, byte[] iv, byte[] data, int offset, int count)
        {
            using var aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.None;
            aes.Key = key;
            aes.IV = iv;
            using var decryptor = aes.CreateDecryptor();
            return decryptor.TransformFinalBlock(data, offset, count & ~15);
        }

        private static byte[][] ExpandKey(byte[] key)
        {
            if (key.Length != 16 && key.Length != 24 && key.Length != 32)
            {
                throw new ArgumentException("An AES key is 16, 24 or 32 bytes.", nameof(key));
            }

            var nk = key.Length / 4;
            var rounds = nk + 6;
            var words = new byte[4 * (rounds + 1) * 4];
            Buffer.BlockCopy(key, 0, words, 0, key.Length);
            byte rcon = 1;
            var temp = new byte[4];
            for (var i = nk; i < 4 * (rounds + 1); i++)
            {
                Buffer.BlockCopy(words, (i - 1) * 4, temp, 0, 4);
                if (i % nk == 0)
                {
                    var t = temp[0];
                    temp[0] = (byte)(SBox[temp[1]] ^ rcon);
                    temp[1] = SBox[temp[2]];
                    temp[2] = SBox[temp[3]];
                    temp[3] = SBox[t];
                    rcon = XTime(rcon);
                }
                else if (nk > 6 && i % nk == 4)
                {
                    for (var j = 0; j < 4; j++)
                    {
                        temp[j] = SBox[temp[j]];
                    }
                }

                for (var j = 0; j < 4; j++)
                {
                    words[(i * 4) + j] = (byte)(words[((i - nk) * 4) + j] ^ temp[j]);
                }
            }

            var roundKeys = new byte[rounds + 1][];
            for (var r = 0; r <= rounds; r++)
            {
                roundKeys[r] = new byte[16];
                Buffer.BlockCopy(words, r * 16, roundKeys[r], 0, 16);
            }

            return roundKeys;
        }

        private static void EncryptBlock(byte[] s, byte[][] roundKeys)
        {
            var rounds = roundKeys.Length - 1;
            AddRoundKey(s, roundKeys[0]);
            for (var round = 1; round <= rounds; round++)
            {
                for (var i = 0; i < 16; i++)
                {
                    s[i] = SBox[s[i]];
                }

                ShiftRows(s);
                if (round != rounds)
                {
                    MixColumns(s);
                }

                AddRoundKey(s, roundKeys[round]);
            }
        }

        private static void DecryptBlock(byte[] s, byte[][] roundKeys)
        {
            var rounds = roundKeys.Length - 1;
            AddRoundKey(s, roundKeys[rounds]);
            for (var round = rounds - 1; round >= 0; round--)
            {
                InverseShiftRows(s);
                for (var i = 0; i < 16; i++)
                {
                    s[i] = InverseSBox[s[i]];
                }

                AddRoundKey(s, roundKeys[round]);
                if (round != 0)
                {
                    InverseMixColumns(s);
                }
            }
        }

        private static void AddRoundKey(byte[] s, byte[] k)
        {
            for (var i = 0; i < 16; i++)
            {
                s[i] ^= k[i];
            }
        }

        // The state is column-major: byte (row r, column c) is s[4c + r].
        private static void ShiftRows(byte[] s)
        {
            byte t = s[1];
            s[1] = s[5]; s[5] = s[9]; s[9] = s[13]; s[13] = t;
            t = s[2]; s[2] = s[10]; s[10] = t;
            t = s[6]; s[6] = s[14]; s[14] = t;
            t = s[15]; s[15] = s[11]; s[11] = s[7]; s[7] = s[3]; s[3] = t;
        }

        private static void InverseShiftRows(byte[] s)
        {
            byte t = s[13];
            s[13] = s[9]; s[9] = s[5]; s[5] = s[1]; s[1] = t;
            t = s[2]; s[2] = s[10]; s[10] = t;
            t = s[6]; s[6] = s[14]; s[14] = t;
            t = s[3]; s[3] = s[7]; s[7] = s[11]; s[11] = s[15]; s[15] = t;
        }

        private static void MixColumns(byte[] s)
        {
            for (var c = 0; c < 16; c += 4)
            {
                byte a0 = s[c], a1 = s[c + 1], a2 = s[c + 2], a3 = s[c + 3];
                var all = (byte)(a0 ^ a1 ^ a2 ^ a3);
                s[c] ^= (byte)(all ^ XTime((byte)(a0 ^ a1)));
                s[c + 1] ^= (byte)(all ^ XTime((byte)(a1 ^ a2)));
                s[c + 2] ^= (byte)(all ^ XTime((byte)(a2 ^ a3)));
                s[c + 3] ^= (byte)(all ^ XTime((byte)(a3 ^ a0)));
            }
        }

        private static void InverseMixColumns(byte[] s)
        {
            for (var c = 0; c < 16; c += 4)
            {
                byte a0 = s[c], a1 = s[c + 1], a2 = s[c + 2], a3 = s[c + 3];
                s[c] = (byte)(Mul(a0, 14) ^ Mul(a1, 11) ^ Mul(a2, 13) ^ Mul(a3, 9));
                s[c + 1] = (byte)(Mul(a0, 9) ^ Mul(a1, 14) ^ Mul(a2, 11) ^ Mul(a3, 13));
                s[c + 2] = (byte)(Mul(a0, 13) ^ Mul(a1, 9) ^ Mul(a2, 14) ^ Mul(a3, 11));
                s[c + 3] = (byte)(Mul(a0, 11) ^ Mul(a1, 13) ^ Mul(a2, 9) ^ Mul(a3, 14));
            }
        }

        private static byte XTime(byte x) => (byte)((x << 1) ^ ((x & 0x80) != 0 ? 0x1B : 0));

        private static byte Mul(byte a, int b)
        {
            byte result = 0;
            while (b != 0)
            {
                if ((b & 1) != 0)
                {
                    result ^= a;
                }

                a = XTime(a);
                b >>= 1;
            }

            return result;
        }

        private static byte[] BuildSBox()
        {
            // The multiplicative inverse in GF(2^8) followed by the affine transform (FIPS 197, 5.1.1).
            var box = new byte[256];
            for (var i = 0; i < 256; i++)
            {
                byte inverse = 0;
                if (i != 0)
                {
                    for (var j = 1; j < 256; j++)
                    {
                        if (Mul((byte)i, j) == 1)
                        {
                            inverse = (byte)j;
                            break;
                        }
                    }
                }

                var x = inverse;
                var y = x;
                for (var n = 0; n < 4; n++)
                {
                    x = (byte)((x << 1) | (x >> 7));
                    y ^= x;
                }

                box[i] = (byte)(y ^ 0x63);
            }

            return box;
        }

        private static byte[] Invert(byte[] box)
        {
            var inverse = new byte[256];
            for (var i = 0; i < 256; i++)
            {
                inverse[box[i]] = (byte)i;
            }

            return inverse;
        }
    }
}

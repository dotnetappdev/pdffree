using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FreePdf.Internal;

namespace FreePdf.Layout.Writing
{
    /// <summary>
    /// The writing side of the PDF standard security handler (ISO 32000-2, 7.6.4): AES-256 (revision 6) or
    /// AES-128 (revision 4). Strings and streams are encrypted per object; the encryption dictionary and the
    /// file identifier are written in the clear.
    /// </summary>
    internal sealed class PdfEncryptor
    {
        private static readonly byte[] PasswordPadding =
        {
            0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
            0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A,
        };

        private readonly RandomNumberGenerator _random;
        private readonly byte[] _fileKey;
        private readonly bool _aes256;

        public PdfEncryptor(EncryptionSettings settings)
        {
            _random = RandomNumberGenerator.Create();
            _aes256 = settings.Algorithm == PdfEncryption.Aes256;
            Id = Random(16);

            // Bits 7-8 and 13-32 must be set; bits 1-2 must be clear.
            var p = unchecked((int)0xFFFFF0C0) | (int)settings.Permissions;
            var owner = settings.OwnerPassword ?? Convert.ToBase64String(Random(24));

            if (_aes256)
            {
                _fileKey = Random(32);
                Dictionary = Aes256Dictionary(Utf8(settings.UserPassword), Utf8(owner), p);
            }
            else
            {
                Dictionary = Aes128Dictionary(Latin1(settings.UserPassword), Latin1(owner), p, out _fileKey);
            }
        }

        /// <summary>The first and second parts of the trailer's /ID (the file key depends on it in revision 4).</summary>
        public byte[] Id { get; }

        /// <summary>The /Encrypt dictionary.</summary>
        public string Dictionary { get; }

        public byte[] Encrypt(byte[] data, int objectNumber)
        {
            var key = _aes256 ? _fileKey : ObjectKey(objectNumber);
            var iv = Random(16);
            var cipher = AesCipher.EncryptCbc(key, iv, data, pad: true);
            var result = new byte[16 + cipher.Length];
            Buffer.BlockCopy(iv, 0, result, 0, 16);
            Buffer.BlockCopy(cipher, 0, result, 16, cipher.Length);
            return result;
        }

        /// <summary>
        /// Replaces every string in an object's source (literal <c>(...)</c> or hex <c>&lt;...&gt;</c>) with its
        /// encrypted form as a hex string. Names, numbers, dictionaries and arrays are copied as they are.
        /// </summary>
        public string EncryptStrings(string body, int objectNumber)
        {
            var sb = new StringBuilder(body.Length + 64);
            var i = 0;
            while (i < body.Length)
            {
                var c = body[i];
                if (c == '(')
                {
                    var bytes = ReadLiteral(body, ref i);
                    sb.Append(PdfOutput.HexString(Encrypt(bytes, objectNumber)));
                }
                else if (c == '<' && i + 1 < body.Length && body[i + 1] == '<')
                {
                    sb.Append("<<");
                    i += 2;
                }
                else if (c == '<')
                {
                    var end = body.IndexOf('>', i);
                    if (end < 0)
                    {
                        throw new InvalidOperationException("Unterminated hex string in a PDF object.");
                    }

                    var bytes = ParseHex(body.Substring(i + 1, end - i - 1));
                    sb.Append(PdfOutput.HexString(Encrypt(bytes, objectNumber)));
                    i = end + 1;
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
            }

            return sb.ToString();
        }

        // Algorithms 8, 9 and 10 (revision 6): U, UE, O, OE and Perms.
        private string Aes256Dictionary(byte[] user, byte[] owner, int p)
        {
            var userValidationSalt = Random(8);
            var userKeySalt = Random(8);
            var u = Concat(Hash(user, userValidationSalt, null), userValidationSalt, userKeySalt);
            var ue = AesNoPadding(Hash(user, userKeySalt, null), _fileKey);

            var ownerValidationSalt = Random(8);
            var ownerKeySalt = Random(8);
            var o = Concat(Hash(owner, ownerValidationSalt, u), ownerValidationSalt, ownerKeySalt);
            var oe = AesNoPadding(Hash(owner, ownerKeySalt, u), _fileKey);

            var perms = new byte[16];
            perms[0] = (byte)p;
            perms[1] = (byte)(p >> 8);
            perms[2] = (byte)(p >> 16);
            perms[3] = (byte)(p >> 24);
            perms[4] = perms[5] = perms[6] = perms[7] = 0xFF;
            perms[8] = (byte)'T'; // metadata is encrypted
            perms[9] = (byte)'a';
            perms[10] = (byte)'d';
            perms[11] = (byte)'b';
            Buffer.BlockCopy(Random(4), 0, perms, 12, 4);
            var encryptedPerms = AesCipher.EncryptCbc(_fileKey, new byte[16], perms, pad: false); // one block: the same as ECB

            return "<</Filter /Standard /V 5 /R 6 /Length 256 /CF <</StdCF <</AuthEvent /DocOpen /CFM /AESV3 /Length 32>>>>" +
                   " /StmF /StdCF /StrF /StdCF /EncryptMetadata true" +
                   $" /O {PdfOutput.HexString(o)} /U {PdfOutput.HexString(u)} /OE {PdfOutput.HexString(oe)} /UE {PdfOutput.HexString(ue)}" +
                   $" /P {p.ToString(CultureInfo.InvariantCulture)} /Perms {PdfOutput.HexString(encryptedPerms)}>>";
        }

        // Algorithms 2, 3 and 5 (revision 4): the file key, O and U.
        private string Aes128Dictionary(byte[] user, byte[] owner, int p, out byte[] fileKey)
        {
            byte[] o;
            using (var md5 = new FreePdf.Internal.Md5())
            {
                var hash = md5.ComputeHash(Pad(owner));
                for (var i = 0; i < 50; i++)
                {
                    hash = md5.ComputeHash(hash);
                }

                o = Rc4Rounds(hash, Pad(user));
            }

            using (var md5 = new FreePdf.Internal.Md5())
            {
                var input = Concat(Pad(user), o, new[] { (byte)p, (byte)(p >> 8), (byte)(p >> 16), (byte)(p >> 24) }, Id);
                var hash = md5.ComputeHash(input);
                for (var i = 0; i < 50; i++)
                {
                    hash = md5.ComputeHash(hash, 0, 16);
                }

                fileKey = Slice(hash, 0, 16);
            }

            byte[] u;
            using (var md5 = new FreePdf.Internal.Md5())
            {
                u = Concat(Rc4Rounds(fileKey, md5.ComputeHash(Concat(PasswordPadding, Id))), Random(16));
            }

            return "<</Filter /Standard /V 4 /R 4 /Length 128 /CF <</StdCF <</AuthEvent /DocOpen /CFM /AESV2 /Length 16>>>>" +
                   " /StmF /StdCF /StrF /StdCF" +
                   $" /O {PdfOutput.HexString(o)} /U {PdfOutput.HexString(u)} /P {p.ToString(CultureInfo.InvariantCulture)}>>";
        }

        // Algorithm 1: the per-object key for AESV2.
        private byte[] ObjectKey(int objectNumber)
        {
            var input = new byte[_fileKey.Length + 9];
            Buffer.BlockCopy(_fileKey, 0, input, 0, _fileKey.Length);
            var k = _fileKey.Length;
            input[k] = (byte)objectNumber;
            input[k + 1] = (byte)(objectNumber >> 8);
            input[k + 2] = (byte)(objectNumber >> 16);
            input[k + 3] = 0; // generation 0
            input[k + 4] = 0;
            input[k + 5] = 0x73; // "sAlT"
            input[k + 6] = 0x41;
            input[k + 7] = 0x6C;
            input[k + 8] = 0x54;
            using var md5 = new FreePdf.Internal.Md5();
            return Slice(md5.ComputeHash(input), 0, 16);
        }

        // Algorithm 2.B: the revision 6 password hash.
        private static byte[] Hash(byte[] password, byte[] salt, byte[]? userKey)
        {
            var extra = userKey ?? Array.Empty<byte>();
            byte[] k;
            using (var sha = SHA256.Create())
            {
                k = sha.ComputeHash(Concat(password, salt, extra));
            }

            for (var round = 0; ; round++)
            {
                var block = Concat(password, k, extra);
                var k1 = new byte[block.Length * 64];
                for (var i = 0; i < 64; i++)
                {
                    Buffer.BlockCopy(block, 0, k1, i * block.Length, block.Length);
                }

                var e = AesCipher.EncryptCbc(Slice(k, 0, 16), Slice(k, 16, 16), k1, pad: false);

                var sum = 0;
                for (var i = 0; i < 16; i++)
                {
                    sum += e[i];
                }

                using (HashAlgorithm sha = (sum % 3) switch { 0 => SHA256.Create(), 1 => SHA384.Create(), _ => SHA512.Create() })
                {
                    k = sha.ComputeHash(e);
                }

                if (round >= 63 && e[e.Length - 1] <= round + 1 - 32)
                {
                    return Slice(k, 0, 32);
                }
            }
        }

        private static byte[] AesNoPadding(byte[] key, byte[] data) => AesCipher.EncryptCbc(key, new byte[16], data, pad: false);

        /// <summary>RC4 with the key, then 19 more passes with the key XORed with 1 to 19 (revisions 3 and 4).</summary>
        private static byte[] Rc4Rounds(byte[] key, byte[] data)
        {
            var result = Rc4(key, data);
            var xored = new byte[key.Length];
            for (var round = 1; round <= 19; round++)
            {
                for (var j = 0; j < key.Length; j++)
                {
                    xored[j] = (byte)(key[j] ^ round);
                }

                result = Rc4(xored, result);
            }

            return result;
        }

        private static byte[] Rc4(byte[] key, byte[] data)
        {
            var s = new byte[256];
            for (var i = 0; i < 256; i++)
            {
                s[i] = (byte)i;
            }

            for (int i = 0, j = 0; i < 256; i++)
            {
                j = (j + s[i] + key[i % key.Length]) & 0xFF;
                (s[i], s[j]) = (s[j], s[i]);
            }

            var output = new byte[data.Length];
            for (int n = 0, i = 0, j = 0; n < data.Length; n++)
            {
                i = (i + 1) & 0xFF;
                j = (j + s[i]) & 0xFF;
                (s[i], s[j]) = (s[j], s[i]);
                output[n] = (byte)(data[n] ^ s[(s[i] + s[j]) & 0xFF]);
            }

            return output;
        }

        /// <summary>Reads a literal string starting at <paramref name="i"/> (on its opening parenthesis) into bytes.</summary>
        private static byte[] ReadLiteral(string body, ref int i)
        {
            var bytes = new System.Collections.Generic.List<byte>();
            var depth = 1;
            i++;
            while (i < body.Length)
            {
                var c = body[i++];
                if (c == '\\')
                {
                    if (i >= body.Length)
                    {
                        break;
                    }

                    var e = body[i++];
                    switch (e)
                    {
                        case 'n': bytes.Add((byte)'\n'); break;
                        case 'r': bytes.Add((byte)'\r'); break;
                        case 't': bytes.Add((byte)'\t'); break;
                        case 'b': bytes.Add((byte)'\b'); break;
                        case 'f': bytes.Add((byte)'\f'); break;
                        case '\r':
                            if (i < body.Length && body[i] == '\n')
                            {
                                i++;
                            }

                            break;
                        case '\n':
                            break;
                        default:
                            if (e >= '0' && e <= '7')
                            {
                                var value = e - '0';
                                for (var n = 0; n < 2 && i < body.Length && body[i] >= '0' && body[i] <= '7'; n++)
                                {
                                    value = (value * 8) + (body[i++] - '0');
                                }

                                bytes.Add((byte)value);
                            }
                            else
                            {
                                bytes.Add((byte)e); // \( \) \\ and any other escaped character
                            }

                            break;
                    }
                }
                else if (c == '(')
                {
                    depth++;
                    bytes.Add((byte)c);
                }
                else if (c == ')')
                {
                    if (--depth == 0)
                    {
                        return bytes.ToArray();
                    }

                    bytes.Add((byte)c);
                }
                else
                {
                    bytes.Add((byte)c);
                }
            }

            throw new InvalidOperationException("Unterminated literal string in a PDF object.");
        }

        private static byte[] ParseHex(string hex)
        {
            var digits = new StringBuilder(hex.Length);
            foreach (var c in hex)
            {
                if (!char.IsWhiteSpace(c))
                {
                    digits.Append(c);
                }
            }

            if (digits.Length % 2 == 1)
            {
                digits.Append('0');
            }

            var bytes = new byte[digits.Length / 2];
            for (var i = 0; i < bytes.Length; i++)
            {
                bytes[i] = byte.Parse(digits.ToString(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }

            return bytes;
        }

        private byte[] Random(int count)
        {
            var bytes = new byte[count];
            _random.GetBytes(bytes);
            return bytes;
        }

        private static byte[] Pad(byte[] password)
        {
            var result = new byte[32];
            var n = Math.Min(32, password.Length);
            Buffer.BlockCopy(password, 0, result, 0, n);
            Buffer.BlockCopy(PasswordPadding, 0, result, n, 32 - n);
            return result;
        }

        private static byte[] Utf8(string password)
        {
            // SASLprep is not applied; passwords are used as typed (NFC is what most viewers send).
            var bytes = Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormKC));
            return bytes.Length > 127 ? Slice(bytes, 0, 127) : bytes;
        }

        private static byte[] Latin1(string password)
        {
            var bytes = new byte[password.Length];
            for (var i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (byte)password[i];
            }

            return bytes;
        }

        private static byte[] Slice(byte[] data, int offset, int count)
        {
            var result = new byte[count];
            Buffer.BlockCopy(data, offset, result, 0, count);
            return result;
        }

        private static byte[] Concat(params byte[][] parts)
        {
            var length = 0;
            foreach (var part in parts)
            {
                length += part.Length;
            }

            var result = new byte[length];
            var offset = 0;
            foreach (var part in parts)
            {
                Buffer.BlockCopy(part, 0, result, offset, part.Length);
                offset += part.Length;
            }

            return result;
        }
    }
}

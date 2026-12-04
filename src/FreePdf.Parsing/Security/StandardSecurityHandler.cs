using System;
using System.Security.Cryptography;
using System.Text;

namespace FreePdf.Parsing.Security
{
    internal enum CryptMethod
    {
        None,
        Rc4,
        AesV2,
        AesV3,
    }

    /// <summary>
    /// The PDF standard security handler (ISO 32000-2, 7.6.4): revisions 2-6, RC4 40-128 bit, AES-128 and AES-256.
    /// </summary>
    internal sealed class StandardSecurityHandler
    {
        private static readonly byte[] Padding =
        {
            0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
            0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A,
        };

        private readonly byte[] _fileKey;
        private readonly CryptMethod _streamMethod;
        private readonly CryptMethod _stringMethod;

        private StandardSecurityHandler(byte[] fileKey, CryptMethod streamMethod, CryptMethod stringMethod, bool encryptMetadata)
        {
            _fileKey = fileKey;
            _streamMethod = streamMethod;
            _stringMethod = stringMethod;
            EncryptMetadata = encryptMetadata;
        }

        public bool EncryptMetadata { get; }

        /// <summary>Creates a handler, authenticating <paramref name="password"/> as user or owner password.</summary>
        /// <exception cref="PdfPasswordException">The password is wrong (or missing).</exception>
        /// <exception cref="PdfFormatException">Unsupported security handler.</exception>
        public static StandardSecurityHandler Create(PdfDictionary encrypt, byte[] firstId, string? password)
        {
            var filter = encrypt.GetName("Filter");
            if (filter != "Standard")
            {
                throw new PdfFormatException($"The document uses an unsupported security handler ({filter ?? "none"}).");
            }

            var v = encrypt.GetInt("V");
            var r = encrypt.GetInt("R");
            var lengthBits = encrypt.GetInt("Length", 40);
            var o = (encrypt.Get("O") as PdfString)?.Bytes ?? Array.Empty<byte>();
            var u = (encrypt.Get("U") as PdfString)?.Bytes ?? Array.Empty<byte>();
            // /P is a 32-bit field; some writers store it unsigned (4294967292 for -4).
            var p = encrypt.Get("P") is PdfNumber pNumber ? unchecked((int)(uint)(long)pNumber.Value) : 0;
            var encryptMetadata = encrypt.GetBool("EncryptMetadata", true);

            var streamMethod = CryptMethod.Rc4;
            var stringMethod = CryptMethod.Rc4;
            if (v >= 4)
            {
                streamMethod = MethodOf(encrypt, encrypt.GetName("StmF") ?? "Identity", ref lengthBits);
                stringMethod = MethodOf(encrypt, encrypt.GetName("StrF") ?? "Identity", ref lengthBits);
            }

            byte[]? key;
            if (r >= 5)
            {
                var oe = (encrypt.Get("OE") as PdfString)?.Bytes ?? Array.Empty<byte>();
                var ue = (encrypt.Get("UE") as PdfString)?.Bytes ?? Array.Empty<byte>();
                var pw = Utf8Password(password);
                key = AuthenticateAes256(r, pw, o, u, oe, ue);
            }
            else
            {
                if (v < 1 || v > 4 || r < 2)
                {
                    throw new PdfFormatException($"Unsupported encryption (V={v}, R={r}).");
                }

                var keyLength = r == 2 ? 5 : Math.Max(5, Math.Min(16, lengthBits / 8));
                var pw = Latin1Password(password);
                key = TryUserPassword(pw, o, u, p, firstId, r, keyLength, encryptMetadata);
                if (key == null)
                {
                    var userPassword = RecoverUserPasswordFromOwner(pw, o, r, keyLength);
                    key = TryUserPassword(userPassword, o, u, p, firstId, r, keyLength, encryptMetadata);
                }
            }

            if (key == null)
            {
                throw new PdfPasswordException(string.IsNullOrEmpty(password)
                    ? "The document is encrypted and needs a password."
                    : "The password is incorrect.");
            }

            return new StandardSecurityHandler(key, streamMethod, stringMethod, encryptMetadata);
        }

        public byte[] DecryptString(byte[] data, int objectNumber, int generation)
            => Decrypt(_stringMethod, data, objectNumber, generation);

        public byte[] DecryptStream(byte[] data, int objectNumber, int generation)
            => Decrypt(_streamMethod, data, objectNumber, generation);

        private byte[] Decrypt(CryptMethod method, byte[] data, int objectNumber, int generation)
        {
            switch (method)
            {
                case CryptMethod.None:
                    return data;
                case CryptMethod.AesV3:
                    return AesCbcDecrypt(_fileKey, data);
                default:
                    var aes = method == CryptMethod.AesV2;
                    var input = new byte[_fileKey.Length + 5 + (aes ? 4 : 0)];
                    Buffer.BlockCopy(_fileKey, 0, input, 0, _fileKey.Length);
                    var k = _fileKey.Length;
                    input[k] = (byte)objectNumber;
                    input[k + 1] = (byte)(objectNumber >> 8);
                    input[k + 2] = (byte)(objectNumber >> 16);
                    input[k + 3] = (byte)generation;
                    input[k + 4] = (byte)(generation >> 8);
                    if (aes)
                    {
                        input[k + 5] = 0x73;
                        input[k + 6] = 0x41;
                        input[k + 7] = 0x6C;
                        input[k + 8] = 0x54;
                    }

                    byte[] hash;
                    using (var md5 = new FreePdf.Internal.Md5())
                    {
                        hash = md5.ComputeHash(input);
                    }

                    var objectKey = new byte[Math.Min(_fileKey.Length + 5, 16)];
                    Buffer.BlockCopy(hash, 0, objectKey, 0, objectKey.Length);
                    return aes ? AesCbcDecrypt(objectKey, data) : Rc4.Apply(objectKey, data);
            }
        }

        private static CryptMethod MethodOf(PdfDictionary encrypt, string filterName, ref int lengthBits)
        {
            if (filterName == "Identity")
            {
                return CryptMethod.None;
            }

            var cf = encrypt.GetDictionary("CF")?.GetDictionary(filterName);
            switch (cf?.GetName("CFM"))
            {
                case "V2":
                    var len = cf.GetInt("Length", 0);
                    if (len > 0)
                    {
                        // Length is in bytes here (some writers use bits).
                        lengthBits = len <= 16 ? len * 8 : len;
                    }

                    return CryptMethod.Rc4;
                case "AESV2":
                    lengthBits = 128;
                    return CryptMethod.AesV2;
                case "AESV3":
                    return CryptMethod.AesV3;
                case "None":
                    return CryptMethod.None;
                default:
                    return CryptMethod.Rc4;
            }
        }

        // Algorithm 2: computing the file key (revisions 2-4).
        private static byte[] ComputeKey(byte[] password, byte[] o, int p, byte[] id, int r, int keyLength, bool encryptMetadata)
        {
            using var md5 = new FreePdf.Internal.Md5();
            var buffer = new System.IO.MemoryStream();
            buffer.Write(Pad(password), 0, 32);
            buffer.Write(o, 0, Math.Min(32, o.Length));
            buffer.WriteByte((byte)p);
            buffer.WriteByte((byte)(p >> 8));
            buffer.WriteByte((byte)(p >> 16));
            buffer.WriteByte((byte)(p >> 24));
            buffer.Write(id, 0, id.Length);
            if (r >= 4 && !encryptMetadata)
            {
                buffer.Write(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }, 0, 4);
            }

            var hash = md5.ComputeHash(buffer.ToArray());
            if (r >= 3)
            {
                for (var i = 0; i < 50; i++)
                {
                    hash = md5.ComputeHash(hash, 0, keyLength);
                }
            }

            var key = new byte[keyLength];
            Buffer.BlockCopy(hash, 0, key, 0, keyLength);
            return key;
        }

        // Algorithms 4/5/6: check a user password, returning the key when it matches.
        private static byte[]? TryUserPassword(byte[] password, byte[] o, byte[] u, int p, byte[] id, int r, int keyLength, bool encryptMetadata)
        {
            var key = ComputeKey(password, o, p, id, r, keyLength, encryptMetadata);
            if (r == 2)
            {
                var expected = Rc4.Apply(key, Padding);
                return StartsWith(u, expected, 32) ? key : null;
            }

            byte[] hash;
            using (var md5 = new FreePdf.Internal.Md5())
            {
                var input = new byte[32 + id.Length];
                Buffer.BlockCopy(Padding, 0, input, 0, 32);
                Buffer.BlockCopy(id, 0, input, 32, id.Length);
                hash = md5.ComputeHash(input);
            }

            var x = Rc4.Apply(key, hash);
            for (var i = 1; i <= 19; i++)
            {
                x = Rc4.Apply(XorKey(key, i), x);
            }

            return StartsWith(u, x, 16) ? key : null;
        }

        // Algorithm 7: get the user password from the owner password.
        private static byte[] RecoverUserPasswordFromOwner(byte[] ownerPassword, byte[] o, int r, int keyLength)
        {
            byte[] hash;
            using (var md5 = new FreePdf.Internal.Md5())
            {
                hash = md5.ComputeHash(Pad(ownerPassword));
                if (r >= 3)
                {
                    for (var i = 0; i < 50; i++)
                    {
                        hash = md5.ComputeHash(hash);
                    }
                }
            }

            var key = new byte[keyLength];
            Buffer.BlockCopy(hash, 0, key, 0, keyLength);
            var data = new byte[Math.Min(32, o.Length)];
            Buffer.BlockCopy(o, 0, data, 0, data.Length);
            if (r == 2)
            {
                return Rc4.Apply(key, data);
            }

            for (var i = 19; i >= 0; i--)
            {
                data = Rc4.Apply(XorKey(key, i), data);
            }

            return data;
        }

        // Revision 5/6 (AES-256): algorithms 2.A and 2.B.
        private static byte[]? AuthenticateAes256(int r, byte[] password, byte[] o, byte[] u, byte[] oe, byte[] ue)
        {
            if (o.Length < 48 || u.Length < 48)
            {
                throw new PdfFormatException("Malformed AES-256 encryption dictionary.");
            }

            var u48 = Slice(u, 0, 48);

            // Owner password first, then user.
            if (Equal(Hash(r, password, Slice(o, 32, 8), u48), Slice(o, 0, 32)))
            {
                return AesNoPadDecrypt(Hash(r, password, Slice(o, 40, 8), u48), oe);
            }

            if (Equal(Hash(r, password, Slice(u, 32, 8), null), Slice(u, 0, 32)))
            {
                return AesNoPadDecrypt(Hash(r, password, Slice(u, 40, 8), null), ue);
            }

            return null;
        }

        private static byte[] Hash(int r, byte[] password, byte[] salt, byte[]? userKey)
        {
            var input = Concat(password, salt, userKey ?? Array.Empty<byte>());
            byte[] k;
            using (var sha = SHA256.Create())
            {
                k = sha.ComputeHash(input);
            }

            if (r == 5)
            {
                return k;
            }

            var round = 0;
            while (true)
            {
                var block = Concat(password, k, userKey ?? Array.Empty<byte>());
                var k1 = new byte[block.Length * 64];
                for (var i = 0; i < 64; i++)
                {
                    Buffer.BlockCopy(block, 0, k1, i * block.Length, block.Length);
                }

                byte[] e;
                using (var aes = Aes.Create())
                {
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.None;
                    aes.Key = Slice(k, 0, 16);
                    aes.IV = Slice(k, 16, 16);
                    using var enc = aes.CreateEncryptor();
                    e = enc.TransformFinalBlock(k1, 0, k1.Length);
                }

                var mod = 0;
                for (var i = 0; i < 16; i++)
                {
                    mod += e[i];
                }

                switch (mod % 3)
                {
                    case 0:
                        using (var sha = SHA256.Create())
                        {
                            k = sha.ComputeHash(e);
                        }

                        break;
                    case 1:
                        using (var sha = SHA384.Create())
                        {
                            k = sha.ComputeHash(e);
                        }

                        break;
                    default:
                        using (var sha = SHA512.Create())
                        {
                            k = sha.ComputeHash(e);
                        }

                        break;
                }

                round++;
                if (round >= 64 && e[e.Length - 1] <= round - 32)
                {
                    break;
                }
            }

            return Slice(k, 0, 32);
        }

        private static byte[] AesNoPadDecrypt(byte[] key, byte[] data)
        {
            using var aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.None;
            aes.Key = key;
            aes.IV = new byte[16];
            using var dec = aes.CreateDecryptor();
            var length = data.Length & ~15;
            return dec.TransformFinalBlock(data, 0, length);
        }

        /// <summary>AES-CBC with the IV in the first 16 bytes and PKCS#5 padding (tolerating bad padding).</summary>
        private static byte[] AesCbcDecrypt(byte[] key, byte[] data)
        {
            if (data.Length < 32)
            {
                return Array.Empty<byte>();
            }

            using var aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.None;
            aes.Key = key;
            aes.IV = Slice(data, 0, 16);
            using var dec = aes.CreateDecryptor();
            var length = (data.Length - 16) & ~15;
            var plain = dec.TransformFinalBlock(data, 16, length);
            var pad = plain.Length > 0 ? plain[plain.Length - 1] : 0;
            if (pad >= 1 && pad <= 16 && pad <= plain.Length)
            {
                var ok = true;
                for (var i = plain.Length - pad; i < plain.Length; i++)
                {
                    ok &= plain[i] == pad;
                }

                if (ok)
                {
                    return Slice(plain, 0, plain.Length - pad);
                }
            }

            return plain;
        }

        private static byte[] Pad(byte[] password)
        {
            var result = new byte[32];
            var n = Math.Min(32, password.Length);
            Buffer.BlockCopy(password, 0, result, 0, n);
            Buffer.BlockCopy(Padding, 0, result, n, 32 - n);
            return result;
        }

        private static byte[] XorKey(byte[] key, int value)
        {
            var result = new byte[key.Length];
            for (var j = 0; j < key.Length; j++)
            {
                result[j] = (byte)(key[j] ^ value);
            }

            return result;
        }

        private static byte[] Latin1Password(string? password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return Array.Empty<byte>();
            }

            var bytes = new byte[password!.Length];
            for (var i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (byte)(password[i] <= 0xFF ? password[i] : '?');
            }

            return bytes;
        }

        private static byte[] Utf8Password(string? password)
        {
            var bytes = Encoding.UTF8.GetBytes(password ?? string.Empty);
            return bytes.Length > 127 ? Slice(bytes, 0, 127) : bytes;
        }

        private static bool StartsWith(byte[] actual, byte[] expected, int count)
        {
            if (actual.Length < count || expected.Length < count)
            {
                return false;
            }

            for (var i = 0; i < count; i++)
            {
                if (actual[i] != expected[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Equal(byte[] a, byte[] b) => a.Length == b.Length && StartsWith(a, b, a.Length);

        private static byte[] Slice(byte[] data, int offset, int count)
        {
            var result = new byte[Math.Max(0, Math.Min(count, data.Length - offset))];
            Buffer.BlockCopy(data, offset, result, 0, result.Length);
            return result;
        }

        private static byte[] Concat(params byte[][] parts)
        {
            var length = 0;
            foreach (var p in parts)
            {
                length += p.Length;
            }

            var result = new byte[length];
            var offset = 0;
            foreach (var p in parts)
            {
                Buffer.BlockCopy(p, 0, result, offset, p.Length);
                offset += p.Length;
            }

            return result;
        }
    }
}

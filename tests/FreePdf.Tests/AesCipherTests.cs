using System;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using FluentAssertions;
using FreePdf.Layout;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>
    /// The managed AES used where the platform has none (such as .NET in the browser), checked against
    /// FIPS 197 and the platform's AES, and used end to end to write and read an encrypted PDF.
    /// </summary>
    [Collection(nameof(AesCipherTests))] // changes a static switch, so keep these tests apart
    public class AesCipherTests
    {
        // Parsing and Layout both compile the shared file; call the copy in each by name.
        private static readonly Type[] Copies =
        {
            typeof(Parsing.PdfReader).Assembly.GetType("FreePdf.Internal.AesCipher", throwOnError: true)!,
            typeof(Document).Assembly.GetType("FreePdf.Internal.AesCipher", throwOnError: true)!,
        };

        private static byte[] Encrypt(Type t, byte[] key, byte[] iv, byte[] data, bool pad) =>
            (byte[])t.GetMethod("ManagedEncryptCbc", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { key, iv, data, pad })!;

        private static byte[] Decrypt(Type t, byte[] key, byte[] iv, byte[] data) =>
            (byte[])t.GetMethod("ManagedDecryptCbc", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { key, iv, data, 0, data.Length })!;

        private static byte[] Hex(string hex) => Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray();

        [Theory]
        [InlineData("000102030405060708090a0b0c0d0e0f", "69c4e0d86a7b0430d8cdb78070b4c55a")] // FIPS 197, C.1
        [InlineData("000102030405060708090a0b0c0d0e0f1011121314151617", "dda97ca4864cdfe06eaf70a0ec0d7191")] // C.2
        [InlineData("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f", "8ea2b7ca516745bfeafc49904b496089")] // C.3
        public void Managed_MatchesFips197(string key, string expected)
        {
            var plain = Hex("00112233445566778899aabbccddeeff");
            foreach (var t in Copies)
            {
                Encrypt(t, Hex(key), new byte[16], plain, false).Should().Equal(Hex(expected));
                Decrypt(t, Hex(key), new byte[16], Hex(expected)).Should().Equal(plain);
            }
        }

        [Theory]
        [InlineData(16)]
        [InlineData(32)]
        public void Managed_MatchesThePlatform_InCbcWithPadding(int keyLength)
        {
            var random = new Random(keyLength);
            foreach (var length in new[] { 0, 1, 15, 16, 17, 100, 4096 })
            {
                var key = new byte[keyLength];
                var iv = new byte[16];
                var data = new byte[length];
                random.NextBytes(key);
                random.NextBytes(iv);
                random.NextBytes(data);

                using var aes = Aes.Create();
                aes.Key = key;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using var encryptor = aes.CreateEncryptor();
                var expected = encryptor.TransformFinalBlock(data, 0, data.Length);

                foreach (var t in Copies)
                {
                    var actual = Encrypt(t, key, iv, data, true);
                    actual.Should().Equal(expected);
                    Decrypt(t, key, iv, actual).Take(length).Should().Equal(data);
                }
            }
        }

        [Theory]
        [InlineData(PdfEncryption.Aes256)]
        [InlineData(PdfEncryption.Aes128)]
        public void EncryptedPdf_WrittenAndReadWithManagedAes_AsInTheBrowser(PdfEncryption algorithm)
        {
            var force = Copies.Select(t => t.GetProperty("ForceManaged", BindingFlags.Static | BindingFlags.NonPublic)!).ToList();
            force.ForEach(p => p.SetValue(null, true));
            try
            {
                var pdf = Document.Create(d => d.Encrypt("pw", "owner", algorithm: algorithm).Title("Managed (AES)")
                    .Page(p => p.Content().Text("Written and read without the platform's AES"))).GeneratePdf();

                using var doc = PdfFile.Load(pdf, new PdfLoadOptions { Password = "pw" });
                doc.GetPage(0).ExtractText().Should().Contain("Written and read without the platform's AES");
                doc.Metadata.Title.Should().Be("Managed (AES)");
                using var owner = PdfFile.Load(pdf, new PdfLoadOptions { Password = "owner" });
                owner.PageCount.Should().Be(1);
            }
            finally
            {
                force.ForEach(p => p.SetValue(null, false));
            }
        }
    }
}

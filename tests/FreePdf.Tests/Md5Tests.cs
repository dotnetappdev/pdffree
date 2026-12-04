using System;
using System.Security.Cryptography;
using FluentAssertions;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>The managed MD5 used where the platform has none (such as .NET in the browser).</summary>
    public class Md5Tests
    {
        // Parsing and Layout both compile the shared file, so load it from one assembly by name.
        private static HashAlgorithm Create() => (HashAlgorithm)Activator.CreateInstance(
            typeof(Parsing.PdfReader).Assembly.GetType("FreePdf.Internal.Md5", throwOnError: true)!)!;

        [Fact]
        public void MatchesRfc1321TestVectors()
        {
            using var md5 = Create();
            Hex(md5.ComputeHash(System.Text.Encoding.ASCII.GetBytes(""))).Should().Be("d41d8cd98f00b204e9800998ecf8427e");
            Hex(md5.ComputeHash(System.Text.Encoding.ASCII.GetBytes("abc"))).Should().Be("900150983cd24fb0d6963f7d28e17f72");
            Hex(md5.ComputeHash(System.Text.Encoding.ASCII.GetBytes("12345678901234567890123456789012345678901234567890123456789012345678901234567890")))
                .Should().Be("57edf4a22be3c955ac49da2e2107b67a");
        }

        [Fact]
        public void MatchesThePlatformForAllLengthsAndChunkings()
        {
            var random = new Random(7);
            using var reference = MD5.Create();
            for (var length = 0; length < 300; length += 7)
            {
                var data = new byte[length];
                random.NextBytes(data);
                using var md5 = Create();
                var split = length / 3;
                md5.TransformBlock(data, 0, split, null, 0);
                md5.TransformFinalBlock(data, split, length - split);
                Hex(md5.Hash!).Should().Be(Hex(reference.ComputeHash(data)), $"length {length}");
            }
        }

        private static string Hex(byte[] b) => BitConverter.ToString(b).Replace("-", string.Empty).ToLowerInvariant();
    }
}

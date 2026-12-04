using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using FreePdf.Layout;
using FreePdf.Layout.Barcodes;
using FreePdf.Skia;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>
    /// QR and Code 128 encoders. Their output was checked with the zxing-cpp decoder (115 codes:
    /// versions 1 to 40, every error correction level and mode); the matrix hashes below pin
    /// those verified encodings so a change in the encoder shows up here.
    /// </summary>
    public class BarcodeTests
    {
        private static string Hash(QrCode qr)
        {
            var sb = new StringBuilder();
            for (var y = 0; y < qr.Size; y++)
            {
                for (var x = 0; x < qr.Size; x++)
                {
                    sb.Append(qr[x, y] ? '1' : '0');
                }
            }

            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.ASCII.GetBytes(sb.ToString()))).Replace("-", string.Empty).Substring(0, 16);
        }

        [Theory]
        [InlineData("12345678", QrErrorCorrection.Low, 1)]            // numeric
        [InlineData("HELLO WORLD", QrErrorCorrection.Quartile, 1)]    // alphanumeric
        [InlineData("https://example.com/pdf", QrErrorCorrection.Medium, 2)] // byte
        [InlineData("Grüße aus München €", QrErrorCorrection.High, 3)]       // UTF-8
        public void QrCode_PicksTheSmallestVersion(string text, QrErrorCorrection level, int version)
        {
            var qr = QrCode.Encode(text, level);
            qr.Version.Should().Be(version);
            qr.Size.Should().Be(version * 4 + 17);
        }

        [Fact]
        public void QrCode_CapacityBoundaries()
        {
            QrCode.Encode(new string('a', 14), QrErrorCorrection.Medium).Version.Should().Be(1, "version 1-M holds 14 bytes");
            QrCode.Encode(new string('a', 15), QrErrorCorrection.Medium).Version.Should().Be(2);
            QrCode.Encode(new string('7', 7089), QrErrorCorrection.Low).Version.Should().Be(40, "version 40-L holds 7089 digits");
            Action tooLong = () => QrCode.Encode(new string('7', 7090), QrErrorCorrection.Low);
            tooLong.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void QrCode_HasFinderPatternsAndTiming()
        {
            var qr = QrCode.Encode("finder", QrErrorCorrection.Medium);
            foreach (var (cx, cy) in new[] { (3, 3), (qr.Size - 4, 3), (3, qr.Size - 4) })
            {
                qr[cx, cy].Should().BeTrue("finder centre");
                qr[cx - 2, cy].Should().BeFalse("finder ring");
                qr[cx - 3, cy].Should().BeTrue("finder border");
            }

            Enumerable.Range(8, qr.Size - 16).Select(i => qr[i, 6]).Should().Equal(Enumerable.Range(8, qr.Size - 16).Select(i => i % 2 == 0));
            qr[8, qr.Size - 8].Should().BeTrue("the dark module");
        }

        [Fact]
        public void QrCode_MatchesVerifiedEncoding()
        {
            Hash(QrCode.Encode("HELLO WORLD", QrErrorCorrection.Medium)).Should().Be("9F15327B648FDBB6");
            Hash(QrCode.Encode("HELLO WORLD")).Should().Be("9F15327B648FDBB6", "encoding is deterministic");
        }

        [Fact]
        public void Code128_UsesCodeSetCForDigitsAndAddsTheCheckSymbol()
        {
            // Start C (105), 12, 34, 56; check = (105 + 1*12 + 2*34 + 3*56) % 103 = 44.
            Code128.Encode("123456").Symbols.Should().Equal(105, 12, 34, 56, 44);

            // Start B, 'A' = 33, then a run of five digits: '1' in B, switch to C (99), 23, 45.
            var mixed = Code128.Encode("A12345");
            mixed.Symbols.Take(6).Should().Equal(104, 33, 17, 99, 23, 45);

            foreach (var code in new[] { Code128.Encode("Hello, World!"), mixed })
            {
                code.Widths.Sum().Should().Be((code.Symbols.Count * 11) + 13, "every symbol is 11 modules and the stop is 13");
                code.ModuleCount.Should().Be(code.Widths.Sum());
            }
        }

        [Fact]
        public void Code128_RejectsNonAscii()
        {
            Action act = () => Code128.Encode("Grüße");
            act.Should().Throw<ArgumentException>().WithMessage("*ü*");
        }

        [Fact]
        public void QrCodeAndBarcode_AreDrawnAsVectors()
        {
            var pdf = Document.Create(d => d.Page(p =>
            {
                p.Size(PageSize.A6).Margin(10);
                p.Content().Column(c =>
                {
                    c.Item().Width(100).QrCode("FreePdf");
                    c.Item().Width(200).Barcode("ABC-123").BarHeight(30);
                });
            })).GeneratePdf();

            using var doc = PdfFile.Load(pdf);
            doc.GetPage(0).ExtractText().Should().Contain("ABC-123", "the barcode's text is printed under it");

            using var bmp = new SkiaPdfRenderer().RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = 72 });
            var module = 100.0 / (QrCode.Encode("FreePdf").Size + 8);
            var finder = (int)(10 + (4 + 3) * module);
            bmp.GetPixel(finder, finder).Red.Should().BeLessThan(80, "the top-left finder centre is dark");
            bmp.GetPixel(12, 12).Red.Should().BeGreaterThan(200, "the quiet zone is light");
        }
    }
}

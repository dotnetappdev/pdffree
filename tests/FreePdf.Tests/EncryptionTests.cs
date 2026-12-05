using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using FluentAssertions;
using FreePdf.Documents;
using FreePdf.Layout;
using FreePdf.Parsing;
using FreePdf.Skia;
using SkiaSharp;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>
    /// Password-protected PDFs from the generator: written with AES-256 or AES-128 and read back with
    /// FreePdf's own reader, with the right password, the wrong one and none.
    /// </summary>
    public class EncryptionTests
    {
        private const string Secret = "Quarterly figures: confidential";

        private static byte[] Pdf(Action<DocumentDescriptor> protect, string title = "Board pack (draft) \\ Q4") =>
            Document.Create(d =>
            {
                d.Title(title).Author("Finance team");
                protect(d);
                d.Page(p =>
                {
                    p.Size(PageSize.A5).Margin(30);
                    p.Content().Column(c =>
                    {
                        c.Item().Text(Secret).FontSize(14).Bold();
                        c.Item().Hyperlink("https://example.com/report(2026)").Text("Full report");
                        c.Item().Text("Ünïcödé – £1,234.50 · 東京");
                    });
                });
            }).GeneratePdf();

        private static string Text(byte[] pdf, string? password)
        {
            using var doc = PdfFile.Load(pdf, new PdfLoadOptions { Password = password });
            return doc.GetPage(0).ExtractText();
        }

        private static string Latin1(byte[] pdf) => Encoding.GetEncoding(28591).GetString(pdf);

        public static TheoryData<PdfEncryption> Algorithms => new TheoryData<PdfEncryption> { PdfEncryption.Aes256, PdfEncryption.Aes128 };

        [Theory]
        [MemberData(nameof(Algorithms))]
        public void UserPassword_OpensTheDocument(PdfEncryption algorithm)
        {
            var pdf = Pdf(d => d.Encrypt("open-sesame", "owner-secret", algorithm: algorithm));

            var text = Text(pdf, "open-sesame");
            text.Should().Contain(Secret).And.Contain("Full report").And.Contain("Ünïcödé – £1,234.50");

            using var doc = PdfFile.Load(pdf, new PdfLoadOptions { Password = "open-sesame" });
            doc.Metadata.Title.Should().Be("Board pack (draft) \\ Q4", "strings with brackets and backslashes are encrypted and decrypted intact");
            doc.Metadata.Author.Should().Be("Finance team");
        }

        [Theory]
        [MemberData(nameof(Algorithms))]
        public void OwnerPassword_AlsoOpensTheDocument(PdfEncryption algorithm)
        {
            var pdf = Pdf(d => d.Encrypt("open-sesame", "owner-secret", algorithm: algorithm));

            Text(pdf, "owner-secret").Should().Contain(Secret);
        }

        [Theory]
        [MemberData(nameof(Algorithms))]
        public void NoPasswordOrTheWrongOne_IsRefused(PdfEncryption algorithm)
        {
            var pdf = Pdf(d => d.Encrypt("open-sesame", "owner-secret", algorithm: algorithm));

            Action none = () => Text(pdf, null);
            Action wrong = () => Text(pdf, "Open-Sesame");
            none.Should().Throw<PdfPasswordException>();
            wrong.Should().Throw<PdfPasswordException>();
        }

        [Theory]
        [MemberData(nameof(Algorithms))]
        public void NothingReadable_IsLeftInTheFile(PdfEncryption algorithm)
        {
            var raw = Latin1(Pdf(d => d.Encrypt("pw", algorithm: algorithm)));

            raw.Should().NotContain("Board pack", "the document information strings are encrypted");
            raw.Should().NotContain("Finance team");
            raw.Should().NotContain("example.com", "link targets are encrypted");
            raw.Should().NotContain("Adobe", "font dictionary strings are encrypted");
            raw.Should().Contain("/Encrypt ").And.Contain("/Filter /Standard");
            raw.Should().Contain(algorithm == PdfEncryption.Aes256 ? "/V 5 /R 6" : "/V 4 /R 4");
            raw.Should().Contain(algorithm == PdfEncryption.Aes256 ? "/CFM /AESV3" : "/CFM /AESV2");
        }

        [Theory]
        [MemberData(nameof(Algorithms))]
        public void EncryptedPages_RenderTheSameAsUnencryptedOnes(PdfEncryption algorithm)
        {
            byte[] Png(SKColor color)
            {
                using var bitmap = new SKBitmap(20, 20, SKColorType.Rgba8888, SKAlphaType.Unpremul);
                bitmap.Erase(SKColors.Transparent);
                using (var canvas = new SKCanvas(bitmap))
                using (var paint = new SKPaint { Color = color })
                {
                    canvas.DrawRect(0, 0, 10, 20, paint);
                }

                using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
                return data.ToArray();
            }

            var image = Png(new SKColor(0, 120, 200));
            byte[] Build(bool encrypt) => Document.Create(d =>
            {
                if (encrypt)
                {
                    d.Encrypt("pw", algorithm: algorithm);
                }

                d.Page(p =>
                {
                    p.Size(300, 200).Margin(20);
                    p.Content().Row(r =>
                    {
                        r.ConstantItem(80).Image(image); // an image stream and its soft mask
                        r.RelativeItem().Text("Fonts, images and colours").FontSize(16);
                    });
                });
            }).GeneratePdf();

            SKBitmap Render(byte[] pdf, string? password)
            {
                using var doc = PdfFile.Load(pdf, new PdfLoadOptions { Password = password });
                return new SkiaPdfRenderer().RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = 72 });
            }

            using var plain = Render(Build(false), null);
            using var encrypted = Render(Build(true), "pw");
            encrypted.Width.Should().Be(plain.Width);
            encrypted.Height.Should().Be(plain.Height);
            encrypted.Bytes.Should().Equal(plain.Bytes, "every stream (content, font, image, soft mask) decrypts to the same bytes");
        }

        [Fact]
        public void EmptyUserPassword_OpensWithoutOne_AndRecordsThePermissions()
        {
            var pdf = Pdf(d => d.Encrypt(string.Empty, "owner-secret", PdfPermissions.Print | PdfPermissions.PrintHighQuality));

            Text(pdf, null).Should().Contain(Secret, "anyone may open it");
            var p = int.Parse(Regex.Match(Latin1(pdf), @"/P (-?\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            (p & 4).Should().NotBe(0, "printing is allowed");
            (p & 2048).Should().NotBe(0, "high-quality printing is allowed");
            (p & 8).Should().Be(0, "changing the document is not");
            (p & 16).Should().Be(0, "copying text is not");
            (p & 32).Should().Be(0, "annotating is not");
            (p & 3).Should().Be(0, "bits 1 and 2 must be clear");
            (p & unchecked((int)0xFFFFF0C0)).Should().Be(unchecked((int)0xFFFFF0C0), "the reserved bits must be set");
        }

        [Fact]
        public void Aes256_TakesUnicodePasswords()
        {
            var pdf = Pdf(d => d.Encrypt("pässwörd € 東京", "ówner"));

            Text(pdf, "pässwörd € 東京").Should().Contain(Secret);
            Text(pdf, "ówner").Should().Contain(Secret);
        }

        [Fact]
        public void Aes256_Perms_DecryptToTheSamePermissions()
        {
            var raw = Latin1(Pdf(d => d.Encrypt("pw", "owner", PdfPermissions.Print)));
            var p = int.Parse(Regex.Match(raw, @"/P (-?\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            p.Should().Be(unchecked((int)0xFFFFF0C4));
            Regex.Match(raw, @"/Perms <([0-9A-F]{32})>").Success.Should().BeTrue();
            Regex.Match(raw, @"/U <([0-9A-F]{96})>").Success.Should().BeTrue("U is 48 bytes in revision 6");
            Regex.Match(raw, @"/UE <([0-9A-F]{64})>").Success.Should().BeTrue("UE is 32 bytes");
        }

        [Fact]
        public void Attachments_AreEncryptedToo()
        {
            var csv = Encoding.UTF8.GetBytes("account,balance\nsavings,1234.50\n");
            var pdf = Document.Create(d => d.Encrypt("pw").Attach("balances.csv", csv, "text/csv")
                .Page(p => p.Content().Text("See the attachment"))).GeneratePdf();

            Latin1(pdf).Should().NotContain("balances.csv");
            var reader = PdfReader.Open(pdf, "pw");
            reader.IsEncrypted.Should().BeTrue();
            var names = reader.Catalog.GetDictionary("Names")!.GetDictionary("EmbeddedFiles")!.GetArray("Names")!;
            ((PdfString)names[0]).ToText().Should().Be("balances.csv");
            var spec = (PdfDictionary)names[1];
            ((PdfStream)spec.GetDictionary("EF")!.Get("F")!).GetData().Should().Equal(csv);
        }

        [Fact]
        public void EveryFile_GetsItsOwnKey()
        {
            var fixedDate = new DateTimeOffset(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);
            byte[] Build() => Document.Create(d => d.CreationDate(fixedDate).Encrypt("pw").Page(p => p.Content().Text("Same input"))).GeneratePdf();

            Build().Should().NotEqual(Build(), "a new key, salts and IVs every time");
            Text(Build(), "pw").Should().Contain("Same input");
        }

        [Fact]
        public void PdfA_AndEncryption_CannotBeCombined()
        {
            Action both = () => Document.Create(d => d.PdfA().Encrypt("pw").Page(p => p.Content().Text("x"))).GeneratePdf();
            both.Should().Throw<DocumentLayoutException>().WithMessage("*PDF/A*encryption*");
        }

        [Fact]
        public void Arguments_AreChecked()
        {
            Action nullUser = () => Document.Create(d => d.Encrypt(null!));
            Action emptyOwner = () => Document.Create(d => d.Encrypt("pw", string.Empty));
            Action unknownFlag = () => Document.Create(d => d.Encrypt("pw", permissions: (PdfPermissions)1));
            Action unicodeAes128 = () => Document.Create(d => d.Encrypt("東京", algorithm: PdfEncryption.Aes128));

            nullUser.Should().Throw<ArgumentNullException>();
            emptyOwner.Should().Throw<ArgumentException>();
            unknownFlag.Should().Throw<ArgumentOutOfRangeException>();
            unicodeAes128.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void Invoice_CanBePasswordProtected()
        {
            var invoice = Invoice.Create("INV-2026-0099").Currency("GBP", CultureInfo.GetCultureInfo("en-GB")).TaxRate(20)
                .Seller(s => s.Name("Northwind Studio Ltd")).Buyer(b => b.Name("Contoso Ltd"))
                .Items(new LineItem("Consulting", 8, 120m) { Unit = "hrs" })
                .Encrypt("INV-2026-0099", permissions: PdfPermissions.Print | PdfPermissions.PrintHighQuality);
            var pdf = invoice.GeneratePdf();

            Latin1(pdf).Should().NotContain("Northwind");
            Text(pdf, "INV-2026-0099").Should().Contain("Total £1,152.00");
            Action none = () => Text(pdf, null);
            none.Should().Throw<PdfPasswordException>();
        }

        [Fact]
        public void EInvoice_CannotBeEncrypted()
        {
            var invoice = Invoice.Create("1").Encrypt("pw").EInvoice();
            Action generate = () => invoice.GeneratePdf();
            generate.Should().Throw<InvalidOperationException>().WithMessage("*PDF/A*");
        }

        [Fact]
        public void Letter_CanBePasswordProtected()
        {
            var pdf = Letter.Create()
                .From(f => f.Name("Dr A. Patel").Address("Riverside Surgery", "Leeds LS1 4AP"))
                .To(t => t.Name("Mr J. Smith").Address("12 Park Lane", "Leeds LS6 2QE"))
                .Subject("Your test results")
                .Paragraph("Your blood test results are normal.")
                .Encrypt("1965-03-14", algorithm: PdfEncryption.Aes128)
                .GeneratePdf();

            Text(pdf, "1965-03-14").Should().Contain("Your blood test results are normal.");
            Latin1(pdf).Should().NotContain("Patel");
        }

        [Fact]
        public void Encrypt_IsCheckedWhenCalled_NotWhenGenerating()
        {
            Action invoice = () => Invoice.Create("1").Encrypt("pw", string.Empty);
            Action letter = () => Letter.Create().Encrypt(null!);
            invoice.Should().Throw<ArgumentException>();
            letter.Should().Throw<ArgumentNullException>();
        }
    }
}

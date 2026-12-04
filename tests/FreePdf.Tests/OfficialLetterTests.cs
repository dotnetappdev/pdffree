using System;
using System.Linq;
using FluentAssertions;
using FreePdf.Documents;
using FreePdf.Layout;
using FreePdf.Skia;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>The letter building blocks used by official letters: summaries, callouts, markings and payment slips.</summary>
    public class OfficialLetterTests
    {
        private static string[] PageTexts(byte[] pdf)
        {
            using var doc = PdfFile.Load(pdf);
            return Enumerable.Range(0, doc.PageCount).Select(i => doc.GetPage(i).ExtractText()).ToArray();
        }

        private static Letter Notice() => Letter.Create()
            .From(s => s.Name("Kingsbridge Borough Council").Address("Civic Centre", "Kingsbridge KB1 2AA"))
            .To(r => r.Name("Ms Dana Whitfield").Address("17 Orchard Lane", "Kingsbridge KB4 7QT"))
            .Date(new DateTime(2027, 3, 8)).Culture("en-GB")
            .Subject("Council Tax bill");

        [Fact]
        public void BuildingBlocks_AllAppearInTheText()
        {
            var text = string.Join("\n", PageTexts(Notice()
                .Heading("When to pay")
                .Bullets("First point", "Second point")
                .Summary(s => s.Title("Your Council Tax").Row("Annual charge", "£2,148.60").Total("To pay", "£1,611.45"))
                .Callout("Has anything changed?", "Tell us within 21 days.")
                .GeneratePdf()));

            foreach (var part in new[] { "When to pay", "First point", "Second point", "Your Council Tax", "Annual charge", "£2,148.60",
                "To pay", "£1,611.45", "Has anything changed?", "Tell us within 21 days." })
            {
                text.Should().Contain(part);
            }
        }

        [Theory]
        [InlineData(LetterLayout.Standard)]
        [InlineData(LetterLayout.Din5008B)]
        public void Marking_IsOnEveryPage_AtTheTopAndBottom(LetterLayout layout)
        {
            var letter = Notice().Layout(layout).Marking("OFFICIAL-SENSITIVE");
            for (var i = 0; i < 40; i++)
            {
                letter.Paragraph($"Paragraph {i}. " + string.Concat(Enumerable.Repeat("Some words to fill the line. ", 8)));
            }

            var pdf = letter.GeneratePdf();
            var pages = PageTexts(pdf);
            pages.Length.Should().BeGreaterThan(1);
            foreach (var page in pages)
            {
                (page.Length - page.Replace("OFFICIAL-SENSITIVE", string.Empty).Length).Should().Be(2 * "OFFICIAL-SENSITIVE".Length);
            }

            // The marking sits in the top and bottom 10 mm, centred.
            using var doc = PdfFile.Load(pdf);
            using var bmp = new SkiaPdfRenderer().RenderToBitmap(doc.GetPage(1), new RenderOptions { Dpi = 72 });
            double mm = 72 / 25.4;
            bool Dark(int y0, int y1) => Enumerable.Range(y0, y1 - y0).Any(y => Enumerable.Range(bmp.Width / 2 - 20, 40).Any(x => bmp.GetPixel(x, y).Red < 128));
            Dark(0, (int)(10 * mm)).Should().BeTrue();
            Dark(bmp.Height - (int)(10 * mm), bmp.Height).Should().BeTrue();
        }

        [Fact]
        public void PaymentSlip_HasCutLineDetailsBarcodeAndQrCode()
        {
            var pdf = Notice()
                .Paragraph("Please pay.")
                .PaymentSlip(p => p.Title("Payment slip").Line("Account number", "40091827").Amount("Amount", "£161.25")
                    .Barcode("40091827").QrCode("https://pay.example/40091827", "Pay online").Instructions("Pay at any Post Office."))
                .GeneratePdf();

            var text = string.Join("\n", PageTexts(pdf));
            foreach (var part in new[] { "Detach and return this part with your payment", "Payment slip", "Ms Dana Whitfield", "Account number",
                "40091827", "£161.25", "Pay online", "Pay at any Post Office." })
            {
                text.Should().Contain(part);
            }

            // The barcode's caption is printed once under the bars, besides the account number line.
            (text.Split(new[] { "40091827" }, StringSplitOptions.None).Length - 1).Should().Be(2);
        }

        [Fact]
        public void PaymentSlip_UsesTheLetterLabels()
        {
            var text = string.Join("\n", PageTexts(Notice().Labels(DocumentLabels.German)
                .PaymentSlip(p => p.Amount("Betrag", "305,00 €")).GeneratePdf()));
            text.Should().Contain("Bitte abtrennen und mit Ihrer Zahlung zurücksenden");
        }

        [Fact]
        public void PaymentSlip_RejectsBarcodeTextCode128CannotEncode()
        {
            Action act = () => Notice().PaymentSlip(p => p.Barcode("Grüße"));
            act.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void Din5008_LabelsPhoneEmailAndWebsite()
        {
            var text = PageTexts(Letter.Create().Layout(LetterLayout.Din5008A).Labels(DocumentLabels.German)
                .From(s => s.Name("Stadt Musterstadt").Address("Rathausplatz 1", "12345 Musterstadt").Phone("01234 567-0").Email("amt@musterstadt.example").Website("musterstadt.example"))
                .To(r => r.Name("Max Mustermann"))
                .Paragraph("Text.")
                .GeneratePdf())[0];

            text.Should().Contain("Telefon").And.Contain("E-Mail").And.Contain("Internet");
        }

        [Fact]
        public void DashedLine_LeavesGaps()
        {
            var pdf = Document.Create(d => d.Page(p =>
            {
                p.Size(200, 40);
                p.Margin(10);
                p.Content().PaddingTop(10).LineHorizontal(2).Dashed(6, 4);
            })).GeneratePdf();

            using var doc = PdfFile.Load(pdf);
            using var bmp = new SkiaPdfRenderer().RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = 72 });
            var row = Enumerable.Range(10, 180).Select(x => bmp.GetPixel(x, 21).Red < 128).ToArray();
            row.Count(b => b).Should().BeInRange(100, 116, "6 of every 10 points are inked");
            row.Count(b => !b).Should().BeGreaterThan(60);
        }
    }
}

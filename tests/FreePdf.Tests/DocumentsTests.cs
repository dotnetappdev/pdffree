using System;
using System.Globalization;
using System.Linq;
using FluentAssertions;
using FreePdf.Documents;
using FreePdf.Skia;
using SkiaSharp;
using Xunit;

namespace FreePdf.Tests
{
    public class DocumentsTests
    {
        private static readonly CultureInfo EnGb = CultureInfo.GetCultureInfo("en-GB");

        private static string[] PageTexts(byte[] pdf)
        {
            using var doc = PdfFile.Load(pdf);
            return Enumerable.Range(0, doc.PageCount).Select(i => doc.GetPage(i).ExtractText()).ToArray();
        }

        private static Invoice SampleInvoice() => Invoice.Create("INV-0042")
            .Issued(new DateTime(2026, 12, 3)).DueInDays(30)
            .Seller(s => s.Name("Acme Ltd").Address("1 High Street", "London").TaxId("GB123"))
            .Buyer(b => b.Name("Globex Corporation").Address("42 Market Street", "Springfield"))
            .Currency("GBP", EnGb).TaxRate(20)
            .Item("Design", 1, 4500m)
            .Item(i => i.Description("Hosting").Quantity(12, "months").UnitPrice(25m))
            .Item(i => i.Description("Support").Quantity(10.5m, "hrs").UnitPrice(80m).Discount(10))
            .Item(i => i.Description("Brochures").Quantity(500).UnitPrice(0.9m).TaxRate(0))
            .Shipping(15m, taxRate: 20)
            .Paid(1000m);

        [Fact]
        public void Totals_LinesDiscountsShippingAndTaxPerRate()
        {
            var t = SampleInvoice().CalculateTotals();

            t.Lines.Select(l => l.Net).Should().Equal(4500m, 300m, 756m, 450m);
            t.Subtotal.Should().Be(6006m);
            t.Shipping.Should().Be(15m);
            t.Taxes.Should().ContainSingle();
            t.Taxes[0].Rate.Should().Be(20m);
            t.Taxes[0].TaxableAmount.Should().Be(5571m); // 4500 + 300 + 756 + shipping 15; the 0% line is excluded
            t.Taxes[0].Amount.Should().Be(1114.20m);
            t.Total.Should().Be(7135.20m);
            t.BalanceDue.Should().Be(6135.20m);
        }

        [Fact]
        public void Totals_DocumentDiscountReducesTheTaxBase()
        {
            var t = Invoice.Create("1").Currency("EUR", EnGb).TaxRate(19)
                .Item("A", 1, 100m).Item("B", 1, 100m, taxRate: 7)
                .Discount(10)
                .CalculateTotals();

            t.Discount.Should().Be(20m);
            t.Taxes.Select(x => (x.Rate, x.TaxableAmount, x.Amount)).Should().Equal((7m, 90m, 6.30m), (19m, 90m, 17.10m));
            t.Total.Should().Be(200m - 20m + 6.30m + 17.10m);
        }

        [Fact]
        public void Totals_RoundEachLineToTheCurrency()
        {
            var t = Invoice.Create("1").Currency("USD", EnGb).Item("Third", 1, 0.333m).Item("Third", 1, 0.333m).Item("Third", 1, 0.333m).CalculateTotals();
            t.Lines.Should().OnlyContain(l => l.Net == 0.33m);
            t.Total.Should().Be(0.99m);

            var yen = Invoice.Create("1").Currency("JPY", CultureInfo.GetCultureInfo("ja-JP")).Item("Tea", 3, 333.5m).CalculateTotals();
            yen.Total.Should().Be(1001m, "yen has no minor unit, so 1000.5 rounds away from zero");
        }

        [Theory]
        [InlineData("GBP", "en-GB", "£1,234.50")]
        [InlineData("EUR", "de-DE", "1.234,50 €")]
        [InlineData("USD", "en-US", "$1,234.50")]
        [InlineData("JPY", "en-US", "¥1,235")]
        public void Money_FollowsCultureAndCurrency(string currency, string culture, string expected) =>
            new Money(currency, CultureInfo.GetCultureInfo(culture)).Format(1234.5m).Replace(' ', ' ').Should().Be(expected);

        [Fact]
        public void Invoice_Pdf_ShowsPartiesItemsAndTotals()
        {
            var text = string.Join("\n", PageTexts(SampleInvoice().GeneratePdf()));
            text.Should().Contain("INVOICE")
                .And.Contain("INV-0042")
                .And.Contain("2 January 2027")
                .And.Contain("Globex Corporation")
                .And.Contain("10.5 hrs")
                .And.Contain("Tax 20% £1,114.20")
                .And.Contain("£7,135.20")
                .And.Contain("Balance due £6,135.20")
                .And.Contain("Page 1 of 1");
        }

        [Fact]
        public void LongInvoice_PaginatesWithRepeatedHeaderAndTotalsAtTheEnd()
        {
            var invoice = Invoice.Create("BIG").Currency("USD", EnGb)
                .Items(Enumerable.Range(1, 120), (n, i) => i.Description($"Item {n}").UnitPrice(1m));
            var pages = PageTexts(invoice.GeneratePdf());

            pages.Length.Should().BeGreaterThan(2);
            pages.Should().OnlyContain(p => p.Contains("Description Qty Unit price Amount"));
            pages.Last().Should().Contain("Item 120").And.Contain("Total $120.00");
            pages[0].Should().Contain($"Page 1 of {pages.Length}");
        }

        [Fact]
        public void Quote_ShowsValidityAndNoBalance()
        {
            var text = PageTexts(Quote.Create("Q-7").Currency("USD", EnGb).Issued(new DateTime(2026, 12, 3)).ValidUntil(new DateTime(2026, 12, 31))
                .Item("Work", 2, 50m).Paid(10m).GeneratePdf())[0];
            text.Should().Contain("QUOTE").And.Contain("Valid until 31 December 2026").And.NotContain("Balance due");
        }

        [Fact]
        public void Receipt_CountsTheTotalAsPaid()
        {
            var receipt = Receipt.Create("R-1").Currency("EUR", CultureInfo.GetCultureInfo("fr-FR")).Labels(DocumentLabels.French)
                .TaxRate(10).Item("Café", 2, 3.2m).PaymentMethod("Carte");
            receipt.CalculateTotals().BalanceDue.Should().Be(0m);
            var text = PageTexts(receipt.GeneratePdf())[0];
            text.Should().Contain("REÇU").And.Contain("Mode de paiement Carte").And.Contain("Solde dû");
        }

        [Fact]
        public void CreditNote_ReferencesTheOriginalInvoice() =>
            PageTexts(CreditNote.Create("CN-1").OriginalInvoice("INV-0042").Currency("USD", EnGb).Item("Refund", 1, 10m).GeneratePdf())[0]
                .Should().Contain("CREDIT NOTE").And.Contain("Original invoice INV-0042");

        [Fact]
        public void Labels_CanBeTranslatedAndOverridden()
        {
            var text = PageTexts(Invoice.Create("1").Labels(DocumentLabels.German).Labels(l => l.Tax = "USt.")
                .Currency("EUR", CultureInfo.GetCultureInfo("de-DE")).TaxRate(19).Item("Beratung", 1, 100m).GeneratePdf())[0];
            text.Should().Contain("RECHNUNG").And.Contain("Beschreibung").And.Contain("USt. 19%").And.Contain("Seite 1 von 1");
        }

        [Fact]
        public void Letter_Standard_ContainsAllParts()
        {
            var text = string.Join("\n", PageTexts(Letter.Create()
                .From(s => s.Name("Acme Ltd").Address("1 High Street"))
                .To(r => r.Name("Ms Jane Doe").Address("42 Market Street"))
                .Date(new DateTime(2026, 12, 3)).Culture("en-GB")
                .Reference("Our ref", "JS/1")
                .Subject("Your account").Salutation("Dear Ms Doe,")
                .Paragraph("Thank you for your letter.")
                .Closing("Yours sincerely,").Signatory("John Smith", "Manager")
                .Enclosures("Statement").CarbonCopy("Accounts")
                .GeneratePdf()));

            foreach (var part in new[] { "Acme Ltd", "Ms Jane Doe", "3 December 2026", "Our ref: JS/1", "Your account", "Dear Ms Doe,",
                "Thank you for your letter.", "Yours sincerely,", "John Smith", "Manager", "Enclosures", "Statement", "cc: Accounts" })
            {
                text.Should().Contain(part);
            }
        }

        [Fact]
        public void Letter_LongBody_FlowsOntoMorePages()
        {
            var letter = Letter.Create().Subject("Long").PageNumbers();
            for (var i = 0; i < 40; i++)
            {
                letter.Paragraph($"Paragraph {i}. " + string.Concat(Enumerable.Repeat("Some words to fill the line. ", 8)));
            }

            var pages = PageTexts(letter.GeneratePdf());
            pages.Length.Should().BeGreaterThan(1);
            string.Join("\n", pages).Should().Contain("Paragraph 39");
            pages[0].Should().Contain($"Page 1 of {pages.Length}");
        }

        [Theory]
        [InlineData(LetterLayout.Din5008A, 27 + 17.7)]
        [InlineData(LetterLayout.Din5008B, 45 + 17.7)]
        public void Letter_Din5008_PutsTheRecipientInTheWindow(LetterLayout layout, double recipientTopMm)
        {
            var pdf = Letter.Create().Layout(layout)
                .From(s => s.Name("Sender GmbH").Address("Hauptstraße 1", "10115 Berlin"))
                .To(r => r.Name("RECIPIENT LINE").Address("Marktplatz 42", "80331 München"))
                .Subject("Betreff").Paragraph("Text.")
                .GeneratePdf();

            using var doc = PdfFile.Load(pdf);
            doc.GetPage(0).ExtractText().Should().Contain("Sender GmbH · Hauptstraße 1 · 10115 Berlin");
            using var bmp = new SkiaPdfRenderer().RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = 72 });

            // The first dark pixel in the address column below the return-address zone is the recipient's name.
            double mm = 72 / 25.4;
            int x0 = (int)(25 * mm), x1 = (int)(100 * mm);
            var top = Enumerable.Range((int)(recipientTopMm * mm), 60)
                .First(y => Enumerable.Range(x0, x1 - x0).Any(x => bmp.GetPixel(x, y).Red < 128));
            (top / mm).Should().BeInRange(recipientTopMm, recipientTopMm + 4);

            // Fold mark at the left edge.
            var fold = (layout == LetterLayout.Din5008A ? 87 : 105) * mm;
            Enumerable.Range((int)fold - 1, 3).Any(y => bmp.GetPixel((int)(5 * mm), y) != SKColors.White).Should().BeTrue();
        }
    }
}

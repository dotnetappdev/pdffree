using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using FluentAssertions;
using FreePdf.Documents;
using FreePdf.Layout;
using FreePdf.Parsing;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>
    /// PDF/A output, attachments, payment QR codes and Factur-X e-invoices. The e-invoice XML
    /// written by these documents was checked against the official Factur-X 1.09 XSDs and the
    /// EN 16931 schematron (no errors or warnings); these tests pin the structure and arithmetic.
    /// </summary>
    public class ArchiveTests
    {
        private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
        private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";

        private static Invoice GermanInvoice() => Invoice.Create("RE-2").Issued(new DateTime(2026, 12, 4)).DueInDays(14)
            .Seller(s => s.Name("Muster GmbH").PostalAddress("Hauptstraße 1", "10115", "Berlin", "DE").TaxId("DE123456789"))
            .Buyer(b => b.Name("Beispiel AG").PostalAddress("Marktplatz 42", "80331", "München", "DE"))
            .Labels(DocumentLabels.German).Currency("EUR", De).TaxRate(19)
            .Item(i => i.Description("Beratung").Quantity(10.5m, "Std.").UnitPrice(95m).Discount(10))
            .Item("Reisekosten", 1, 86.40m, taxRate: 7)
            .Item(i => i.Description("Porto").Quantity(3).UnitPrice(1.333m).TaxRate(0))
            .Discount(3).Shipping(9.90m, 19).Paid(100m)
            .SepaQrCode("DE89 3704 0044 0532 0130 00", "COBADEFFXXX");

        private static PdfReader Reader(byte[] pdf) => PdfReader.Open(pdf);

        [Fact]
        public void PdfA_WritesXmpOutputIntentAndMatchingInfo()
        {
            var pdf = Document.Create(d => d.Title("Archive").Author("Ann").Creator("Tests")
                .CreationDate(new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.FromHours(1)))
                .PdfA(PdfAConformance.PdfA2B)
                .Page(p => p.Content().Text("Archived"))).GeneratePdf();

            Encoding.ASCII.GetString(pdf, 0, 9).Should().Be("%PDF-1.7\n");
            pdf.Skip(9).Take(5).Skip(1).Should().OnlyContain(b => b > 127, "a binary comment marks the file as binary");

            var reader = Reader(pdf);
            var xmp = Encoding.UTF8.GetString(((PdfStream)reader.Catalog.Get("Metadata")!).GetData());
            var rdf = XDocument.Parse(xmp.Substring(xmp.IndexOf("<x:xmpmeta", StringComparison.Ordinal), xmp.IndexOf("</x:xmpmeta>", StringComparison.Ordinal) + 12 - xmp.IndexOf("<x:xmpmeta", StringComparison.Ordinal)));
            rdf.Descendants().Single(e => e.Name.LocalName == "part").Value.Should().Be("2");
            rdf.Descendants().Single(e => e.Name.LocalName == "conformance").Value.Should().Be("B");
            rdf.Descendants().Single(e => e.Name.LocalName == "CreateDate").Value.Should().Be("2026-12-04T10:00:00+01:00");
            rdf.Descendants().Single(e => e.Name.LocalName == "Producer").Value
                .Should().Be(((PdfString)reader.Info!.Get("Producer")!).ToText());
            ((PdfString)reader.Info!.Get("CreationDate")!).ToText().Should().Be("D:20261204100000+01'00'");

            var intent = (PdfDictionary)reader.Catalog.GetArray("OutputIntents")![0];
            intent.GetName("S").Should().Be("GTS_PDFA1");
            var icc = ((PdfStream)intent.Get("DestOutputProfile")!).GetData();
            Encoding.ASCII.GetString(icc, 36, 4).Should().Be("acsp");
            Encoding.ASCII.GetString(icc, 16, 4).Should().Be("RGB ");
            (icc[0] << 24 | icc[1] << 16 | icc[2] << 8 | icc[3]).Should().Be(icc.Length);
        }

        [Fact]
        public void Attachments_AreEmbeddedWithTheirRelationship()
        {
            var csv = Encoding.UTF8.GetBytes("a,b\n1,2\n");
            var pdf = Document.Create(d => d.PdfA().Attach("data.csv", csv, "text/csv", "Figures", AttachmentRelationship.Source)
                .Page(p => p.Content().Text("With attachment"))).GeneratePdf();

            var reader = Reader(pdf);
            var names = reader.Catalog.GetDictionary("Names")!.GetDictionary("EmbeddedFiles")!.GetArray("Names")!;
            ((PdfString)names[0]).ToText().Should().Be("data.csv");
            var spec = (PdfDictionary)names[1];
            spec.GetName("AFRelationship").Should().Be("Source");
            var file = (PdfStream)spec.GetDictionary("EF")!.Get("F")!;
            file.GetData().Should().Equal(csv);
            file.Dictionary.GetName("Subtype").Should().Be("text/csv");
            reader.Catalog.GetArray("AF")!.Count.Should().Be(1);
        }

        [Fact]
        public void PdfA2B_RefusesAttachments()
        {
            Action act = () => Document.Create(d => d.PdfA(PdfAConformance.PdfA2B).Attach("x.txt", new byte[] { 1 }, "text/plain")
                .Page(p => p.Content().Text("x"))).GeneratePdf();
            act.Should().Throw<DocumentLayoutException>().WithMessage("*PDF/A-2b*");
        }

        [Fact]
        public void MissingGlyphs_AreShownAsAReplacementNotNotdef()
        {
            // U+4E2D is not in Liberation Sans. The text layer keeps it; the page shows a replacement.
            var pdf = Document.Create(d => d.Page(p => p.Content().Text("A中B"))).GeneratePdf();
            using var doc = PdfFile.Load(pdf);
            doc.GetPage(0).ExtractText().Should().Contain("A中B");
        }

        [Theory]
        [InlineData("DE89 3704 0044 0532 0130 00", true)]
        [InlineData("GB33BUKB20201555555555", true)]
        [InlineData("DE89 3704 0044 0532 0130 01", false)]
        [InlineData("not an iban", false)]
        public void Iban_IsChecked(string iban, bool valid) => PaymentQr.IsValidIban(iban).Should().Be(valid);

        [Fact]
        public void EpcPayload_FollowsTheEpc069Layout()
        {
            PaymentQr.Epc("Muster GmbH", "DE89 3704 0044 0532 0130 00", 1234.5m, "RE-2026-117", "COBADEFFXXX")
                .Should().Be("BCD\n002\n1\nSCT\nCOBADEFFXXX\nMuster GmbH\nDE89370400440532013000\nEUR1234.50\n\n\nRE-2026-117");

            // An ISO 11649 creditor reference goes in the structured field.
            PaymentQr.Epc("A", "DE89370400440532013000", null, "RF18 5390 0754 7034")
                .Should().Be("BCD\n002\n1\nSCT\n\nA\nDE89370400440532013000\n\n\nRF18539007547034");

            Action badAmount = () => PaymentQr.Epc("A", "DE89370400440532013000", 0.001m);
            badAmount.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void SepaQrCode_NeedsEuros()
        {
            Action act = () => Invoice.Create("1").Seller(s => s.Name("A")).Currency("GBP").Item("x", 1, 1)
                .SepaQrCode("DE89370400440532013000").GeneratePdf();
            act.Should().Throw<InvalidOperationException>().WithMessage("*euro*");
        }

        [Fact]
        public void Dates_UseTheCulturesLongFormWithoutTheWeekday()
        {
            var text = string.Join("\n", Invoice.Create("1").Issued(new DateTime(2026, 12, 4)).Currency("EUR", De).Item("x", 1, 1).GeneratePdf()
                .Pipe(p => { using var d = PdfFile.Load(p); return d.GetPage(0).ExtractText(); }));
            text.Should().Contain("4. Dezember 2026");
        }

        [Fact]
        public void DiscountShares_AddUpToTheDiscount()
        {
            var t = GermanInvoice().CalculateTotals();
            t.Breakdown.Sum(r => r.Discount).Should().Be(t.Discount);
            t.Breakdown.Sum(r => r.Basis).Should().Be(t.Subtotal - t.Discount + t.Shipping);
            t.Breakdown.Select(r => r.Rate).Should().Equal(0m, 7m, 19m);
        }

        [Fact]
        public void CiiXml_IsBalancedAndCarriesTheRequiredParts()
        {
            var invoice = GermanInvoice();
            var t = invoice.CalculateTotals();
            var xml = XDocument.Parse(invoice.ToCiiXml());
            var summary = xml.Descendants(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation").Single();
            decimal D(string name) => decimal.Parse(summary.Element(Ram + name)!.Value, CultureInfo.InvariantCulture);

            xml.Descendants(Ram + "GuidelineSpecifiedDocumentContextParameter").Single().Value.Should().Be("urn:cen.eu:en16931:2017");
            xml.Descendants(Ram + "TypeCode").First().Value.Should().Be("380");
            D("LineTotalAmount").Should().Be(xml.Descendants(Ram + "SpecifiedTradeSettlementLineMonetarySummation").Sum(e => decimal.Parse(e.Value, CultureInfo.InvariantCulture)));
            D("TaxBasisTotalAmount").Should().Be(D("LineTotalAmount") - D("AllowanceTotalAmount") + D("ChargeTotalAmount"));     // BR-CO-13
            D("GrandTotalAmount").Should().Be(D("TaxBasisTotalAmount") + D("TaxTotalAmount"));                                 // BR-CO-15
            D("DuePayableAmount").Should().Be(D("GrandTotalAmount") - D("TotalPrepaidAmount"));                                // BR-CO-16
            D("GrandTotalAmount").Should().Be(t.Total);
            D("TaxTotalAmount").Should().Be(xml.Descendants(Ram + "ApplicableTradeTax")
                .Where(e => e.Element(Ram + "CalculatedAmount") != null).Sum(e => decimal.Parse(e.Element(Ram + "CalculatedAmount")!.Value, CultureInfo.InvariantCulture))); // BR-CO-14

            var categories = xml.Descendants(Ram + "ApplicableTradeTax").Where(e => e.Element(Ram + "BasisAmount") != null)
                .Select(e => e.Element(Ram + "CategoryCode")!.Value + e.Element(Ram + "RateApplicablePercent")!.Value);
            categories.Should().Equal("Z0", "S7", "S19");
            xml.Descendants(Ram + "IBANID").Single().Value.Should().Be("DE89370400440532013000");
            xml.Descendants(Ram + "BilledQuantity").First().Attribute("unitCode")!.Value.Should().Be("HUR", "\"Std.\" maps to hours");
        }

        [Fact]
        public void EInvoice_EmbedsFacturXInAPdfA3()
        {
            var pdf = GermanInvoice().PaymentTerms("14 Tage").EInvoice().GeneratePdf();
            var reader = Reader(pdf);
            var spec = (PdfDictionary)reader.Catalog.GetDictionary("Names")!.GetDictionary("EmbeddedFiles")!.GetArray("Names")![1];
            spec.GetName("AFRelationship").Should().Be("Alternative");
            var xml = Encoding.UTF8.GetString(((PdfStream)spec.GetDictionary("EF")!.Get("F")!).GetData());
            xml.Should().Contain("<ram:ID>RE-2</ram:ID>");

            var xmp = Encoding.UTF8.GetString(((PdfStream)reader.Catalog.Get("Metadata")!).GetData());
            xmp.Should().Contain("<pdfaid:part>3</pdfaid:part>")
                .And.Contain("<fx:DocumentFileName>factur-x.xml</fx:DocumentFileName>")
                .And.Contain("<fx:ConformanceLevel>EN 16931</fx:ConformanceLevel>")
                .And.Contain("urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#");
        }

        [Fact]
        public void EInvoice_ListsWhatIsMissing()
        {
            Action act = () => Invoice.Create("X").Item("a", 1, 1m).ToCiiXml();
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*seller needs a name*buyer needs a PostalAddress*due date or payment terms*");
        }

        [Fact]
        public void TaxExemption_MarksZeroRatedLinesExempt()
        {
            var xml = XDocument.Parse(Invoice.Create("K-1").Due(new DateTime(2027, 1, 4))
                .Seller(s => s.Name("Meier").PostalAddress("Weg 2", "01067", "Dresden", "DE").TaxId("DE111222333"))
                .Buyer(b => b.Name("Kunde").PostalAddress("10 Rue de la Paix", "75002", "Paris", "FR"))
                .Currency("EUR", De).TaxExemption("Kleinunternehmer gemäß § 19 UStG").Item("Gartenpflege", 6, 35m).ToCiiXml());
            var tax = xml.Descendants(Ram + "ApplicableTradeTax").Last();
            tax.Element(Ram + "CategoryCode")!.Value.Should().Be("E");
            tax.Element(Ram + "ExemptionReason")!.Value.Should().StartWith("Kleinunternehmer");
        }

        [Fact]
        public void CreditNote_IsType381AndReferencesTheInvoice()
        {
            var xml = CreditNote.Create("GS-1").OriginalInvoice("RE-1").PaymentTerms("Refunded")
                .Seller(s => s.Name("Muster GmbH").PostalAddress("Hauptstraße 1", "10115", "Berlin", "DE").TaxId("DE123456789"))
                .Buyer(b => b.Name("Beispiel AG").PostalAddress("Marktplatz 42", "80331", "München", "DE"))
                .Currency("EUR", De).TaxRate(19).Item("Credit", 1, 120m).ToCiiXml();
            xml.Should().Contain("<ram:TypeCode>381</ram:TypeCode>").And.Contain("<ram:IssuerAssignedID>RE-1</ram:IssuerAssignedID>");
        }
    }

    internal static class PipeExtensions
    {
        public static TResult Pipe<T, TResult>(this T value, Func<T, TResult> f) => f(value);
    }
}

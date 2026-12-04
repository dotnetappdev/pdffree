using System.Globalization;
using FreePdf.Documents;

namespace FreePdf.Demo.Samples;

public sealed class EInvoiceOptions
{
    public EInvoiceProfile Profile { get; set; } = EInvoiceProfile.EN16931;
    public bool PaymentQr { get; set; } = true;
    public bool SmallBusiness { get; set; }
}

public static class EInvoiceSample
{
    /// <summary>
    /// A ZUGFeRD 2 / Factur-X invoice: a PDF/A-3b that people read, with the same invoice as
    /// CII XML inside it for accounting software. The companies are made up.
    /// </summary>
    public static Invoice Create(EInvoiceOptions o)
    {
        var invoice = Invoice.Create("INV-2026-117")
            .Issued(new DateTime(2026, 12, 4)).DueInDays(14).DeliveryDate(new DateTime(2026, 11, 30))
            .Seller(s => s
                .Name("Liffey Software Ltd")
                .PostalAddress("1 Grand Canal Square", "D02 X285", "Dublin", "IE")
                .Email("accounts@liffey-software.example")
                .TaxId("IE1234567T", "VAT no.")
                .RegistrationNumber("654321", "Company no."))
            .Buyer(b => b
                .Name("Shannon Logistics Ltd")
                .Contact("Aoife Byrne")
                .PostalAddress("Dock Road", "V94 E7F2", "Limerick", "IE")
                .TaxId("IE7654321W", "VAT no."))
            .Reference("PO-58213")
            .Labels(DocumentLabels.English)
            .Currency("EUR", CultureInfo.GetCultureInfo("en-IE"));

        if (o.SmallBusiness)
        {
            invoice.TaxRate(0).TaxExemption("VAT not charged: the supplier is below the VAT registration threshold.");
        }
        else
        {
            invoice.TaxRate(23);
        }

        // The lines as a list; each one becomes a line in the PDF and in the embedded XML.
        var lines = new List<LineItem>
        {
            new("Software development", 32, 95m) { Detail = "November 2026", Unit = "hrs" },
            new("FreePdf Pro licence", 12, 19.90m) { Unit = "months" },
            new("Training day", 1, 390m) { Detail = "Reduced rate", Unit = "day", TaxRate = o.SmallBusiness ? 0 : 13.5m },
        };

        invoice
            .Items(lines)
            .PaymentTerms("Payment due within 14 days of the invoice date.");

        if (o.PaymentQr)
        {
            invoice.SepaQrCode("IE29 AIBK 9311 5212 3456 78", "AIBKIE2D");
        }
        else
        {
            invoice.PaymentAccount("IE29 AIBK 9311 5212 3456 78", "AIBKIE2D");
        }

        return invoice.EInvoice(o.Profile);
    }

    public static byte[] Build(EInvoiceOptions o) => Create(o).GeneratePdf();

    public static string Xml(EInvoiceOptions o) => Create(o).ToCiiXml(o.Profile);
}

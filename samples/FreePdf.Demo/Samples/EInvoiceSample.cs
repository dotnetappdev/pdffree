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
    /// CII XML inside it for accounting software.
    /// </summary>
    public static Invoice Create(EInvoiceOptions o)
    {
        var invoice = Invoice.Create("RE-2026-117")
            .Issued(new DateTime(2026, 12, 4)).DueInDays(14).DeliveryDate(new DateTime(2026, 11, 30))
            .Seller(s => s
                .Name("Muster Software GmbH")
                .PostalAddress("Hauptstraße 1", "10115", "Berlin", "DE")
                .Email("rechnung@muster.example")
                .TaxId("DE123456789", "USt-IdNr.")
                .RegistrationNumber("HRB 12345 B", "Handelsregister"))
            .Buyer(b => b
                .Name("Beispiel AG")
                .Contact("Erika Mustermann")
                .PostalAddress("Marktplatz 42", "80331", "München", "DE")
                .TaxId("DE987654321", "USt-IdNr."))
            .Reference("04011000-12345-34")
            .Labels(DocumentLabels.German)
            .Currency("EUR", CultureInfo.GetCultureInfo("de-DE"));

        if (o.SmallBusiness)
        {
            invoice.TaxRate(0).TaxExemption("Gemäß § 19 UStG wird keine Umsatzsteuer berechnet.");
        }
        else
        {
            invoice.TaxRate(19);
        }

        invoice
            .Item(i => i.Description("Softwareentwicklung").Detail("November 2026").Quantity(32, "Std.").UnitPrice(95m))
            .Item(i => i.Description("Lizenz FreePdf Pro").Quantity(12, "Monate").UnitPrice(19.90m))
            .Item(i => i.Description("Fachbuch").Quantity(1, "Stk").UnitPrice(39.90m).TaxRate(o.SmallBusiness ? 0 : 7))
            .PaymentTerms("Zahlbar innerhalb von 14 Tagen ohne Abzug.");

        if (o.PaymentQr)
        {
            invoice.SepaQrCode("DE89 3704 0044 0532 0130 00", "COBADEFFXXX");
        }
        else
        {
            invoice.PaymentAccount("DE89 3704 0044 0532 0130 00", "COBADEFFXXX");
        }

        return invoice.EInvoice(o.Profile);
    }

    public static byte[] Build(EInvoiceOptions o) => Create(o).GeneratePdf();

    public static string Xml(EInvoiceOptions o) => Create(o).ToCiiXml(o.Profile);
}

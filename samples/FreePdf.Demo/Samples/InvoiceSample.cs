using System.Globalization;
using FreePdf.Documents;

namespace FreePdf.Demo.Samples;

public sealed class InvoiceOptions
{
    public string Language { get; set; } = "en-GB";
    public string Currency { get; set; } = "GBP";
    public string Accent { get; set; } = "#1F4E79";
    public decimal TaxRate { get; set; } = 20;
    public decimal Discount { get; set; }
    public bool PaymentQr { get; set; }
    public byte[]? Logo { get; set; }
    // The lines you edit on the page: a plain list of FreePdf's LineItem, passed to the invoice in one call.
    public List<LineItem> Lines { get; } = new()
    {
        new("Website redesign", 1, 4500m) { Detail = "Design and build, 6 pages" },
        new("Hosting", 12, 25m) { Detail = "January to December", Unit = "months" },
        new("Support", 10.5m, 80m) { Detail = "Priority support", Unit = "hrs" },
    };
}

public static class InvoiceSample
{
    public static byte[] Build(InvoiceOptions o)
    {
        var invoice = Invoice.Create("INV-2026-0042")
            .Issued(new DateTime(2026, 12, 4)).DueInDays(30)
            .Seller(s => s
                .Name("Northwind Studio Ltd")
                .Address("12 Harbour Road", "Bristol BS1 5TT", "United Kingdom")
                .Email("accounts@northwind.example")
                .TaxId("GB 123 4567 89"))
            .Buyer(b => b
                .Name("Contoso Pharmaceuticals")
                .Contact("Attn: Dana Whitfield")
                .Address("400 Science Park", "Cambridge CB4 0WS"))
            .Reference("PO-88213")
            .Labels(DocumentLabels.English)
            .Currency(o.Currency, CultureInfo.GetCultureInfo(o.Language))
            .TaxRate(o.TaxRate)
            .Items(o.Lines) // every line in the list, in order
            .Theme(t => t.Accent(o.Accent));

        if (o.Discount > 0)
        {
            invoice.Discount(o.Discount);
        }

        if (o.Logo != null)
        {
            invoice.Logo(o.Logo, height: 40);
        }

        invoice
            .Notes("Thank you for your business.")
            .PaymentTerms("Payment within 30 days of the invoice date.")
            .Footer("Northwind Studio Ltd · Registered in England and Wales no. 01234567");

        if (o.PaymentQr && o.Currency == "EUR")
        {
            // An EPC (GiroCode) QR code: euro-area banking apps scan it to pre-fill the transfer.
            invoice.SepaQrCode("IE29 AIBK 9311 5212 3456 78", "AIBKIE2D");
        }
        else
        {
            invoice.PaymentDetail("Bank", "Barclays").PaymentDetail("Sort code", "20-00-00").PaymentDetail("Account", "55779911");
        }

        return invoice.GeneratePdf();
    }
}

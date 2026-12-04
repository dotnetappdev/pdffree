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
    public List<InvoiceLine> Lines { get; } = new()
    {
        new("Website redesign", "Design and build, 6 pages", 1, "", 4500m),
        new("Hosting", "January to December", 12, "months", 25m),
        new("Support", "Priority support", 10.5m, "hrs", 80m),
    };
}

public sealed record InvoiceLine(string Description, string Detail, decimal Quantity, string Unit, decimal UnitPrice)
{
    public string Description { get; set; } = Description;
    public decimal Quantity { get; set; } = Quantity;
    public decimal UnitPrice { get; set; } = UnitPrice;
}

public static class InvoiceSample
{
    public static byte[] Build(InvoiceOptions o)
    {
        var labels = o.Language switch
        {
            "de-DE" => DocumentLabels.German,
            "fr-FR" => DocumentLabels.French,
            "es-ES" => DocumentLabels.Spanish,
            _ => DocumentLabels.English,
        };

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
            .Labels(labels)
            .Currency(o.Currency, CultureInfo.GetCultureInfo(o.Language))
            .TaxRate(o.TaxRate)
            .Theme(t => t.Accent(o.Accent));

        foreach (var line in o.Lines)
        {
            invoice.Item(i => i
                .Description(line.Description)
                .Detail(line.Detail)
                .Quantity(line.Quantity, line.Unit)
                .UnitPrice(line.UnitPrice));
        }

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
            invoice.SepaQrCode("DE89 3704 0044 0532 0130 00", "COBADEFFXXX");
        }
        else
        {
            invoice.PaymentDetail("Bank", "Barclays").PaymentDetail("Sort code", "20-00-00").PaymentDetail("Account", "55779911");
        }

        return invoice.GeneratePdf();
    }
}

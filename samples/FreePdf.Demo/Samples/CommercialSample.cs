using System.Globalization;
using FreePdf.Documents;

namespace FreePdf.Demo.Samples;

public sealed class CommercialOptions
{
    public string Kind { get; set; } = "Quote";
    public string Accent { get; set; } = "#2E7D32";
}

public static class CommercialSample
{
    public static byte[] Build(CommercialOptions o) => o.Kind switch
    {
        "Receipt" => ReceiptDocument(o),
        "Credit note" => CreditNoteDocument(o),
        _ => QuoteDocument(o),
    };

    // A quote: a validity date, a delivery address, a discount and payment terms.
    private static byte[] QuoteDocument(CommercialOptions o)
    {
        var usd = CultureInfo.GetCultureInfo("en-US");
        return Quote.Create("Q-2026-019")
            .Issued(new DateTime(2026, 12, 4)).ValidUntil(new DateTime(2027, 1, 4))
            .Seller(s => s.Name("Brightside Solar Inc.").Address("1200 Sunset Blvd", "Los Angeles, CA 90026").Phone("(213) 555-0147"))
            .Buyer(b => b.Name("Pat Morgan").Address("77 Ocean View Dr", "Santa Monica, CA 90401"))
            .ShipTo(s => s.Name("Pat Morgan").Address("Site: 3 Canyon Rd", "Topanga, CA 90290"))
            .Currency("USD", usd).TaxRate(9.5m)
            .Item(i => i.Description("Solar panel 420 W").Detail("Monocrystalline, 25-year warranty").Quantity(16).UnitPrice(289m))
            .Item(i => i.Description("Hybrid inverter 10 kW").UnitPrice(2150m))
            .Item(i => i.Description("Battery 13.5 kWh").UnitPrice(8900m))
            .Item(i => i.Description("Installation").Quantity(3, "days").UnitPrice(1450m).TaxRate(0))
            .Discount(5)
            .PaymentTerms("30% deposit on acceptance, balance on completion.")
            .Theme(t => t.Accent(o.Accent))
            .GeneratePdf();
    }

    // A receipt on A5: the total counts as paid, with the payment method.
    private static byte[] ReceiptDocument(CommercialOptions o)
    {
        var usd = CultureInfo.GetCultureInfo("en-US");
        return Receipt.Create("R-10087")
            .Issued(new DateTime(2026, 12, 4)).PaidOn(new DateTime(2026, 12, 4)).PaymentMethod("Visa •••• 4242")
            .Seller(s => s.Name("Blue Bottle Books").Address("88 Mission St", "San Francisco, CA 94105"))
            .Currency("USD", usd).TaxRate(8.625m)
            .Item("The Pragmatic Programmer", 1, 49.95m)
            .Item("Clean Architecture", 1, 37.99m)
            .Item(i => i.Description("Gift wrapping").Quantity(2).UnitPrice(3.50m).TaxRate(0))
            .Notes("Returns accepted within 30 days with this receipt.")
            .Theme(t => t.Accent(o.Accent).PageSize(FreePdf.Layout.PageSize.A5))
            .GeneratePdf();
    }

    // A credit note that refers to the invoice it corrects.
    private static byte[] CreditNoteDocument(CommercialOptions o)
    {
        return CreditNote.Create("CN-0007").OriginalInvoice("INV-2026-0042")
            .Issued(new DateTime(2026, 12, 4))
            .Seller(s => s.Name("Northwind Studio Ltd").Address("12 Harbour Road", "Bristol BS1 5TT"))
            .Buyer(b => b.Name("Contoso Pharmaceuticals").Address("400 Science Park", "Cambridge CB4 0WS"))
            .Currency("GBP", CultureInfo.GetCultureInfo("en-GB")).TaxRate(20)
            .Item("Hosting: unused months refunded", 3, 25m)
            .Notes("The credit will be applied to your next invoice.")
            .Theme(t => t.Accent(o.Accent))
            .GeneratePdf();
    }
}

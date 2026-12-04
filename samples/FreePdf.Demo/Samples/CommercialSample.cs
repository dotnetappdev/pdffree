using System.Globalization;
using FreePdf.Documents;

namespace FreePdf.Demo.Samples;

public sealed class CommercialOptions
{
    public string Kind { get; set; } = "Quote";
    public string Accent { get; set; } = "#2E7D32";
}

// Quotes, receipts, credit notes and purchase orders, each built from a list of lines in one Items(...) call:
// a List<LineItem>, or your own rows turned into LineItems. All the businesses are made up.
public static class CommercialSample
{
    public static byte[] Build(CommercialOptions o) => o.Kind switch
    {
        "Receipt" => ReceiptDocument(o),
        "Credit note" => CreditNoteDocument(o),
        "Purchase order" => PurchaseOrderDocument(o),
        _ => QuoteDocument(o),
    };

    // A quote: a validity date, a delivery address, a discount and payment terms. The lines are a List<LineItem>.
    private static byte[] QuoteDocument(CommercialOptions o)
    {
        var lines = new List<LineItem>
        {
            new("Solar panel 420 W", 16, 289m) { Detail = "Monocrystalline, 25-year warranty" },
            new("Hybrid inverter 10 kW", 1, 2150m),
            new("Battery 13.5 kWh", 1, 8900m),
            new("Installation", 3, 1450m) { Unit = "days", TaxRate = 0 },
        };

        return Quote.Create("Q-2026-019")
            .Issued(new DateTime(2026, 12, 4)).ValidUntil(new DateTime(2027, 1, 4))
            .Seller(s => s.Name("Brightside Solar Inc.").Address("1200 Sunset Blvd", "Los Angeles, CA 90026").Phone("(213) 555-0147"))
            .Buyer(b => b.Name("Pat Morgan").Address("77 Ocean View Dr", "Santa Monica, CA 90401"))
            .ShipTo(s => s.Name("Pat Morgan").Address("Site: 3 Canyon Rd", "Topanga, CA 90290"))
            .Currency("USD", CultureInfo.GetCultureInfo("en-US")).TaxRate(9.5m)
            .Items(lines)
            .Discount(5)
            .PaymentTerms("30% deposit on acceptance, balance on completion.")
            .Theme(t => t.Accent(o.Accent))
            .GeneratePdf();
    }

    // A receipt on A5 from a shop's basket: your own rows, turned into LineItems as they are added.
    private static byte[] ReceiptDocument(CommercialOptions o)
    {
        var basket = new[]
        {
            (Title: "The Pragmatic Programmer", Isbn: "978-0135957059", Price: 49.95m, Copies: 1),
            (Title: "Clean Architecture", Isbn: "978-0134494166", Price: 37.99m, Copies: 1),
            (Title: "Refactoring", Isbn: "978-0134757599", Price: 47.99m, Copies: 2),
        };

        return Receipt.Create("R-10087")
            .Issued(new DateTime(2026, 12, 4)).PaidOn(new DateTime(2026, 12, 4)).PaymentMethod("Visa •••• 4242")
            .Seller(s => s.Name("Blue Bottle Books").Address("88 Mission St", "San Francisco, CA 94105"))
            .Currency("USD", CultureInfo.GetCultureInfo("en-US")).TaxRate(8.625m)
            .Items(basket, b => new LineItem(b.Title, b.Copies, b.Price) { Detail = "ISBN " + b.Isbn })
            .Item(i => i.Description("Gift wrapping").Quantity(2).UnitPrice(3.50m).TaxRate(0))
            .Notes("Returns accepted within 30 days with this receipt.")
            .Theme(t => t.Accent(o.Accent).PageSize(FreePdf.Layout.PageSize.A5))
            .GeneratePdf();
    }

    // A credit note that refers to the invoice it corrects, for the lines being refunded.
    private static byte[] CreditNoteDocument(CommercialOptions o)
    {
        var refunded = new List<LineItem>
        {
            new("Hosting: unused months refunded", 3, 25m) { Unit = "months" },
            new("Domain renewal cancelled", 1, 14.99m),
        };

        return CreditNote.Create("CN-0007").OriginalInvoice("INV-2026-0042")
            .Issued(new DateTime(2026, 12, 4))
            .Seller(s => s.Name("Northwind Studio Ltd").Address("12 Harbour Road", "Bristol BS1 5TT"))
            .Buyer(b => b.Name("Contoso Pharmaceuticals").Address("400 Science Park", "Cambridge CB4 0WS"))
            .Currency("GBP", CultureInfo.GetCultureInfo("en-GB")).TaxRate(20)
            .Items(refunded)
            .Notes("The credit will be applied to your next invoice.")
            .Theme(t => t.Accent(o.Accent))
            .GeneratePdf();
    }

    // A purchase order to a supplier: you are the issuer, the supplier receives it, and the goods go to the warehouse.
    // Its 14 lines show the table running on with every line from the list.
    private static byte[] PurchaseOrderDocument(CommercialOptions o)
    {
        var order = new List<LineItem>
        {
            new("A4 copier paper, 80 gsm", 40, 3.85m) { Unit = "reams", Detail = "SKU PAP-A4-80" },
            new("Ballpoint pens, blue", 20, 2.10m) { Unit = "boxes", Detail = "Box of 12 · SKU PEN-BLU-12" },
            new("Ballpoint pens, black", 20, 2.10m) { Unit = "boxes", Detail = "Box of 12 · SKU PEN-BLK-12" },
            new("Sticky notes, 76 × 76 mm", 30, 1.45m) { Unit = "packs", Detail = "SKU NOT-76" },
            new("Lever arch files", 50, 1.95m) { Detail = "SKU FIL-LA" },
            new("Desk organiser", 12, 8.50m) { Detail = "SKU ORG-DSK" },
            new("Whiteboard markers, assorted", 15, 4.20m) { Unit = "packs", Detail = "Pack of 4 · SKU MRK-WB4" },
            new("Laser toner, black", 6, 64.00m) { Detail = "SKU TNR-BK-26A" },
            new("Stapler, heavy duty", 4, 18.75m) { Detail = "SKU STP-HD" },
            new("Staples 26/6", 10, 0.95m) { Unit = "boxes", Detail = "Box of 5,000 · SKU STA-266" },
            new("Envelopes, DL, white", 8, 6.40m) { Unit = "boxes", Detail = "Box of 500 · SKU ENV-DL" },
            new("Notebooks, A5, ruled", 60, 1.20m) { Detail = "SKU NBK-A5" },
            new("Monitor stand", 6, 24.00m) { Detail = "SKU MON-STD" },
            new("Delivery to site", 1, 15.00m) { Detail = "Before 10am, Gate B" },
        };

        return PurchaseOrder.Create("PO-2026-0318")
            .Issued(new DateTime(2026, 12, 4)).DeliverBy(new DateTime(2026, 12, 18))
            .From(f => f.Name("Contoso Ltd").Address("1 High Street", "Leeds LS1 4AP").Email("purchasing@contoso.example"))
            .Supplier(s => s.Name("Fabrikam Office Supplies").Address("Unit 4, Mill Lane", "Bradford BD1 2QQ"))
            .DeliverTo(d => d.Name("Contoso warehouse").Address("Gate B, Ring Road", "Leeds LS12 6EP"))
            .Reference("Budget code OPS-2027-04")
            .Currency("GBP", CultureInfo.GetCultureInfo("en-GB")).TaxRate(20)
            .Items(order)
            .Notes("Please quote the order number on your delivery note and invoice. Part deliveries are not accepted.")
            .Theme(t => t.Accent(o.Accent))
            .GeneratePdf();
    }
}

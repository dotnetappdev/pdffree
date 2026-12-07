# FreePdf

Open, view, convert **and create** PDFs from **.NET 10**, **.NET 8**, **.NET Framework 4.6.2+** (including **ASP.NET Web Forms** and **MVC 5**), **Razor Pages/MVC** and **Blazor**.

- **Its own PDF engine.** FreePdf reads and draws PDFs with its own code (`FreePdf.Parsing`). It uses no other PDF library, managed or native.
- **[SkiaSharp](https://github.com/mono/SkiaSharp) for drawing.** SkiaSharp is a 2D graphics library. FreePdf uses it to fill paths, draw glyph outlines and images, encode PNG/JPEG/WebP, and write image-only PDFs.

**[Live demo](https://dotnetappdev.github.io/pdffree/)**: every sample runs in your browser. FreePdf generates the PDF there and draws the preview with its own renderer (see [Demo site](#demo-site)).

![The demo site's invoice page: options on the left, the generated invoice drawn by FreePdf on the right](docs/images/demo-invoice.png)

> Status: **0.1.0, pre-release.** The API may still change before 1.0 (see [VERSIONING.md](VERSIONING.md)).

## Install

```bash
dotnet add package FreePdf --prerelease
```

`FreePdf` brings in everything. Reference a single package below if you only need part of it, such as `FreePdf.Documents` for invoices and letters. Releases are published from version tags (see [VERSIONING.md](VERSIONING.md#releasing-to-nuget)).

## Packages

| Package | Targets | What it is |
|---|---|---|
| `FreePdf` | netstandard2.0, net462, net8.0, net10.0 | **Start here.** `PdfFile`, `PdfConverter`, and everything below wired up |
| `FreePdf.Core` | netstandard2.0, net462, net8.0, net10.0 | API and abstractions only (`PdfDocument`, `PdfPage`, `IPdfRenderer`, `IPdfEngine`); no dependencies |
| `FreePdf.Parsing` | netstandard2.0, net462, net8.0, net10.0 | The PDF reader: objects, filters, encryption, fonts, content streams, text extraction. Fully managed; no SkiaSharp |
| `FreePdf.Skia` | netstandard2.0, net462, net8.0, net10.0 | `FreePdfEngine` (draws pages with SkiaSharp), `SkiaPdfRenderer` (PNG/JPEG/WebP/`SKBitmap`), `SkiaPdfWriter` (images to PDF) |
| `FreePdf.Layout` | netstandard2.0, net462, net8.0, net10.0 | Create PDFs from code with a fluent layout API: text, columns, rows, tables, images, shapes and charts, headers, footers, page numbers |
| `FreePdf.Documents` | netstandard2.0, net462, net8.0, net10.0 | Fluent invoices, quotes, credit notes, receipts and letters (including DIN 5008), built on `FreePdf.Layout` |
| `FreePdf.AspNetCore` | net8.0, net10.0 | `AddFreePdf()`, `MapFreePdf()` page-image endpoints, and tag helpers for Razor Pages and MVC: `<pdf-viewer>` (scrolling viewer with page and zoom controls) and `<pdf-page>` (one page as an image) |
| `FreePdf.Blazor` | net8.0, net10.0 | `<PdfViewer>` component (a Razor class library), for server and WebAssembly apps |
| `FreePdf.WinForms` | net462, net8.0-windows, net10.0-windows | `PdfViewer` Windows Forms control (scrolling, zoom, printing, password prompt) and `PdfPage.ToBitmap()` |

**Which framework gets which build:** .NET 10 apps get `net10.0`, .NET 8 and 9 apps get `net8.0`, and .NET Framework 4.6.2–4.8.1 apps get `net462`. That covers ASP.NET Web Forms, MVC 5, WinForms, WPF and console apps on .NET Framework. Other `netstandard2.0` platforms, such as Mono and Unity, get `netstandard2.0`. `FreePdf.AspNetCore` and `FreePdf.Blazor` need ASP.NET Core, so they are .NET 8 and 10 only. `FreePdf.WinForms` runs on Windows, on .NET Framework 4.6.2+ and .NET 8 and 10. On Web Forms, use `FreePdf` directly, as [`samples/FreePdf.WebForms`](samples/FreePdf.WebForms) does.

## Quick start

```csharp
using FreePdf;
using FreePdf.Skia;

using var doc = PdfFile.Load("report.pdf");
Console.WriteLine($"{doc.PageCount} pages, title: {doc.Metadata.Title}");

var renderer = new SkiaPdfRenderer();
using var png = File.Create("page1.png");
renderer.RenderPage(doc.GetPage(0), png, new RenderOptions { Dpi = 150 });

string text = doc.GetPage(0).ExtractText();

// One-liners
byte[] jpeg = PdfConverter.PageToImage(File.OpenRead("report.pdf"), 0, new RenderOptions { Format = ImageFormat.Jpeg });
PdfConverter.ImagesToPdf(new[] { "scan1.png", "scan2.png" }, "scans.pdf");
```

## Creating PDFs

`FreePdf.Layout` describes a document as nested containers, and FreePdf lays it out and splits it into pages. Every container holds one thing. Decorators such as `Padding`, `Background`, `Border` and `AlignRight` return a new container for their content. `Text`, `Column`, `Row`, `Table`, `Image`, `Canvas` and `LineHorizontal` fill a container.

```csharp
using FreePdf.Layout;

byte[] pdf = Document.Create(doc => doc
    .Title("Quarterly report")
    .Page(page =>
    {
        page.Size(PageSize.A4).Margin(2, Unit.Centimetre);
        page.DefaultTextStyle(s => s.FontSize(10));

        page.Header().BorderBottom(1, "#1E88E5").PaddingBottom(4).Row(row =>
        {
            row.RelativeItem().Text("Quarterly report").FontSize(18).Bold();
            row.ConstantItem(80).Image(logoBytes);
        });

        page.Content().Column(col =>
        {
            col.Spacing(10);
            col.Item().Text(t =>
            {
                t.Span("Revenue grew ");
                t.Span("12%").Bold().FontColor("#2E7D32");
                t.Span(" on the previous quarter.");
            });
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c => c.RelativeColumn().ConstantColumn(80));
                table.Header(h =>
                {
                    h.Cell().Background("#EEEEEE").Padding(4).Text("Region").Bold();
                    h.Cell().Background("#EEEEEE").Padding(4).Text("Sales").Bold().AlignRight();
                });
                foreach (var r in regions)
                {
                    table.Cell().Padding(4).Text(r.Name);
                    table.Cell().Padding(4).Text(r.Sales.ToString("N0")).AlignRight();
                }
            });
            col.Item().PageBreak();
            col.Item().Hyperlink("https://example.com").Text("Full figures online").Underline();
        });

        page.Footer().AlignCenter().Text(t => { t.Span("Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages(); });
    }))
    .GeneratePdf();
```

Text wraps and justifies, uses the fonts' kerning, and splits between lines across pages. Columns split between and within items. Tables repeat their header rows on every page and keep rows whole unless a row is taller than a page. `KeepTogether()` and `EnsureSpace()` control page breaks. Reusable parts implement `IComponent`.

Fonts: `FontManager.Sans`, `Serif` and `Mono` are built in. `FontManager.Register(ttfBytes)` adds your own TrueType fonts. Only the glyphs a document uses are embedded, with a ToUnicode map so text can be searched and copied. Images can be JPEG or PNG, including transparency and interlacing.

Not supported yet in layout:
- complex-script shaping (Arabic, Hebrew, Indic) and right-to-left text;
- ligatures and GPOS kerning (only the `kern` table is read);
- CFF-based `.otf` fonts and font fallback (characters missing from a font are drawn as a replacement mark);
- row spans.

### QR codes and barcodes

```csharp
row.ConstantItem(90).QrCode("https://example.com");                   // QR, versions 1–40, any error correction level
col.Item().Width(220).Barcode("FREEPDF-0042").BarHeight(40);         // Code 128, text printed underneath
```

Both encoders are FreePdf's own, and the codes are drawn as vector shapes, so they print sharply at any size. `QrCode.Encode` and `Code128.Encode` (in `FreePdf.Layout.Barcodes`) give the raw modules and bars if you need them elsewhere. The encoders were checked by decoding 115 generated codes with the zxing-cpp reader. These cover every QR version, error correction level and encoding mode.

### PDF/A and attachments

```csharp
Document.Create(doc => doc
    .PdfA()                                                        // PDF/A-3b; PdfAConformance.PdfA2B for 2b
    .Attach("data.csv", csvBytes, "text/csv", relationship: AttachmentRelationship.Source)
    .Page(page => ...));
```

PDF/A mode writes the XMP metadata (kept in step with the document info) and an sRGB ICC output intent. It refuses content that PDF/A forbids, such as CMYK JPEGs with an RGB intent. A validator such as veraPDF has not yet been run against this output; see [Verification](#verification).

### Password protection

```csharp
Document.Create(doc => doc
    .Encrypt("open-sesame",                                        // the user password opens it ("" opens without one)
        "owner-secret",                                            // the owner password lifts every restriction (null: random)
        PdfPermissions.Print | PdfPermissions.PrintHighQuality)    // what user-password readers may do (default: All)
    .Page(page => ...));

Invoice.Create("INV-2026-0042")./* ... */.Encrypt("INV-2026-0042").GeneratePdf();   // invoices, quotes, receipts, letters too
```

`Encrypt` uses the standard security handler, so the file opens in Adobe Reader, browsers and other viewers:
- **Cipher:** AES-256 (PDF 2.0, revision 6) is the default. `PdfEncryption.Aes128` (PDF 1.6, revision 4) is there for older readers.
- **What is encrypted:** every string and stream in the file is encrypted with a fresh key each time, including the text, fonts, images, document info, link targets and attachments.
- **Permissions:** the `PdfPermissions` flags are printing, high-quality printing, copying, changing, annotating, filling in forms, accessibility and assembling pages. Viewers enforce these flags themselves: they are a request to the viewer, not a lock.
- **Limits:** PDF/A does not allow encryption, so `Encrypt` cannot be combined with `PdfA()` or an e-invoice. Encrypted output differs on every run, even with a fixed `CreationDate`.
- **Verification:** the tests read the files back with FreePdf's own reader. The output also opens in poppler (`pdfinfo`, `pdftotext`) and pypdf with the right password and is refused with the wrong one.
- **In the browser:** in Blazor WebAssembly, where .NET has no AES, FreePdf falls back to its own AES implementation.

![QR codes and barcodes in the demo](docs/images/demo-barcodes.png)

### Shapes and charts

`Canvas` gives you a drawing surface inside the layout. `Canvas(height, ...)` makes it as wide as its container; `Canvas(width, height, ...)` gives it a fixed size. Coordinates are in points from the canvas's top-left corner, and angles are degrees clockwise from 12 o'clock. A canvas moves to the next page if it doesn't fit, but it is never split.

```csharp
col.Item().Canvas(160, c =>
{
    // A doughnut chart: one ring segment per value, starting at 12 o'clock.
    double angle = 0;
    foreach (var (value, colour) in new[] { (46.0, "#1E88E5"), (21.0, "#43A047"), (33.0, "#FB8C00") })
    {
        var sweep = 360 * value / 100;
        c.RingSegment(80, 80, 70, 40, angle, sweep).Fill(colour).Stroke("#FFFFFF", 1.5);
        angle += sweep;
    }
    c.Text(80, 80, "12.4k", TextAnchor.Center).FontSize(14).Bold();

    // A line chart with a translucent area underneath (8-digit hex = transparency).
    var points = new[] { (180.0, 120.0), (230.0, 90.0), (280.0, 100.0), (330.0, 40.0) };
    c.Polygon(points.Append((330, 150)).Append((180, 150))).Fill("#1E88E533");
    c.Polyline(points).Stroke("#1E88E5", 2.5).Join(LineJoin.Round);
    foreach (var (x, y) in points) c.Circle(x, y, 3).Fill("#FFFFFF").Stroke("#1E88E5", 1.5);
});
```

| Shape | Method |
|---|---|
| Line, polyline, polygon | `Line(x1, y1, x2, y2)`, `Polyline(points)`, `Polygon(points)` |
| Rectangle, rounded rectangle | `Rectangle(x, y, width, height, cornerRadius)` |
| Circle, ellipse | `Circle(cx, cy, r)`, `Ellipse(cx, cy, rx, ry)` |
| Triangle, hexagon, any regular polygon | `RegularPolygon(cx, cy, r, sides, rotation)` |
| Star | `Star(cx, cy, outerRadius, innerRadius, points)` |
| Arc, pie slice, doughnut slice or ring | `Arc(...)`, `Pie(...)`, `RingSegment(...)` |
| Anything else | `Path(p => p.MoveTo(...).LineTo(...).CurveTo(...).QuadraticCurveTo(...).ArcTo(...).Close())` |
| Labels and images | `Text(x, y, text, anchor)` (styled like any text), `Image(bytes, x, y, width, height)` |

Every shape takes `Fill(colour)` and `Stroke(colour, width)`, plus `Dashed(dash, gap)`, `Cap(LineCap.Round)`, `Join(LineJoin.Round)` and `EvenOdd()`. `EvenOdd()` turns an inner shape into a hole. A shape with no style is outlined in black.

The demo's [Shapes and charts](https://dotnetappdev.github.io/pdffree/shapes) page has every shape. It also has pie, doughnut, line, area, gauge and radar charts built from them; the source is [`ShapesSample.cs`](samples/FreePdf.Demo/Samples/ShapesSample.cs).

![Every canvas shape, and pie, doughnut, line, gauge and radar charts drawn with them](docs/images/shapes-and-charts.png)

## Complex PDFs

`FreePdf.Layout` handles real-world documents, not just simple pages. The demo's [Complex PDFs](https://dotnetappdev.github.io/pdffree/complex-pdfs) page has ten of them. Each one has its own sample file, and you can change its brand colour and how much data it holds.

![Ten complex documents generated by FreePdf: bank statement, annual report, product catalogue, event tickets, shipping labels, certificate, payslip, lab report, contract and rota calendar](docs/images/complex-pdfs-gallery.png)

| Document | What it shows | Source |
|---|---|---|
| Bank statement | A transactions table that runs over several pages with a running balance, column headings and a letterhead that repeat on every page, a summary panel, and "Page x of y" | [`ScenarioBankStatement.cs`](samples/FreePdf.Demo/Samples/ScenarioBankStatement.cs) |
| Annual report | A cover page with no margins and a page colour (two `Page()` sections), KPI tiles, a bar-and-line chart and a doughnut chart drawn on canvases, two-column justified text, and a table with subtotals | [`ScenarioAnnualReport.cs`](samples/FreePdf.Demo/Samples/ScenarioAnnualReport.cs) |
| Product catalogue | A three-column grid of cards that flows across pages, with photos scaled to fit, "NEW" badges, stock status, Code 128 SKUs and QR links | [`ScenarioCatalogue.cs`](samples/FreePdf.Demo/Samples/ScenarioCatalogue.cs) |
| Event tickets | Three tickets per page, a tear-off stub behind a dashed vertical line, a QR code for the gate, and `KeepTogether` so a ticket never splits | [`ScenarioTickets.cs`](samples/FreePdf.Demo/Samples/ScenarioTickets.cs) |
| Shipping labels | Four labels on each A4 sheet, sized in millimetres so exactly two rows fit, with a service band, a routing box and a tracking barcode | [`ScenarioShippingLabels.cs`](samples/FreePdf.Demo/Samples/ScenarioShippingLabels.cs) |
| Certificates | Landscape A4, one certificate per page (`PageBreak`), a double border made from nested borders, serif fonts, signature lines and a QR code to verify it | [`ScenarioCertificates.cs`](samples/FreePdf.Demo/Samples/ScenarioCertificates.cs) |
| Payslip | A grid of employee details, earnings and deductions side by side, net pay in a highlighted box, and year-to-date totals | [`ScenarioPayslip.cs`](samples/FreePdf.Demo/Samples/ScenarioPayslip.cs) |
| Lab report | Results grouped by panel, each kept together, with reference ranges and out-of-range values flagged H or L in red on a tinted row | [`ScenarioLabReport.cs`](samples/FreePdf.Demo/Samples/ScenarioLabReport.cs) |
| Contract | Numbered clauses with hanging indents, a fee schedule, a signature block that is never split, and space in the footer for initials on every page | [`ScenarioContract.cs`](samples/FreePdf.Demo/Samples/ScenarioContract.cs) |
| Rota calendar | A landscape month grid with days from the next month greyed out, shaded weekends, shifts as coloured chips, and a legend | [`ScenarioCalendar.cs`](samples/FreePdf.Demo/Samples/ScenarioCalendar.cs) |

![The Complex PDFs page in the demo](docs/images/demo-complex-pdfs.png)

## Invoices, quotes, receipts and letters

`FreePdf.Documents` builds complete business documents with a fluent API.

```csharp
using FreePdf.Documents;

var invoice = Invoice.Create("INV-2026-0042")
    .Issued(new DateTime(2026, 12, 3)).DueInDays(30)
    .Seller(s => s.Name("Acme Studio Ltd").Address("1 High Street", "London EC1A 1AA").TaxId("GB 123 4567 89"))
    .Buyer(b => b.Name("Globex Corporation").Contact("Attn: Jane Doe").Address("42 Market Street", "Springfield"))
    .Currency("GBP", CultureInfo.GetCultureInfo("en-GB")).TaxRate(20)
    .Logo(logoBytes)
    .Item("Website design", 1, 4500m)
    .Item(i => i.Description("Support").Detail("December").Quantity(10.5m, "hrs").UnitPrice(80m).Discount(10))
    .Item(i => i.Description("Brochures").Quantity(500).UnitPrice(0.90m).TaxRate(0))
    .Shipping(15m, taxRate: 20)
    .Paid(1000m)
    .PaymentTerms("Payment within 30 days.")
    .PaymentDetail("Sort code", "12-34-56").PaymentDetail("Account no.", "12345678");

byte[] pdf = invoice.GeneratePdf();
DocumentTotals totals = invoice.CalculateTotals();   // the same figures the PDF shows
```

- **`Invoice`, `Quote`, `CreditNote`, `Receipt` and `PurchaseOrder`** share one builder. Each line is rounded to the currency (yen has no decimals). Tax is calculated per rate after any document discount, and shipping is taxed at its own rate.
- **Lists of lines:** pass a whole collection with `.Items(...)` instead of calling `.Item` once per line. It takes `LineItem` objects, or maps your own rows (a basket, an order's lines, database results). `Items` can be mixed with `Item` and called more than once; lines keep their order.

  ```csharp
  var lines = new List<LineItem>
  {
      new LineItem("Website design", 1, 4500m),
      new LineItem("Support", 10.5m, 80m) { Unit = "hrs", Detail = "December", Discount = 10 },
      new LineItem("Brochures", 500, 0.90m) { TaxRate = 0 },
  };
  Invoice.Create("INV-2026-0043").Items(lines);

  // or straight from your own data
  Receipt.Create("R-1001").Items(order.Lines, l => new LineItem(l.Name, l.Quantity, l.Price) { Detail = l.Sku });
  ```
- **`PurchaseOrder`** is the buyer's side: `.From(...)` (you), `.Supplier(...)`, `.DeliverTo(...)` and `.DeliverBy(date)`, with no balance due.
- **Amounts and dates** follow the culture you choose, for example "£1,234.50" in en-GB or "1.234,50 €" in de-DE.
- **Labels** come in English, German, French and Spanish, and you can change any of them: `.Labels(l => l.Tax = "GST")`.
- **`Theme`** sets the accent colour, font, page size and margins.
- **`Letter`** produces standard business letters or DIN 5008 forms A and B. The DIN forms put the address in the window-envelope position and add fold and punch marks.
- **`ToDocument()`** returns the underlying `FreePdf.Layout` document if you need more control.

`samples/FreePdf.Samples` generates an example of each (see [Samples and demos](#samples-and-demos) for how to run it).

| | |
|---|---|
| ![A quote with its own accent colour](docs/images/demo-quotes-receipts.png) | ![A standard business letter](docs/images/demo-letter-standard.png) |

### Payment QR codes

```csharp
invoice.Currency("EUR").SepaQrCode("IE29 AIBK 9311 5212 3456 78", "AIBKIE2D");
```

This prints an EPC QR code (a SEPA transfer code, also called GiroCode) for the balance due next to the payment details. Banking apps across the euro area scan it to pre-fill the transfer. The IBAN's check digits are verified. `PaymentQrCode(text)` prints any other QR code, such as a payment link, and `PaymentQr.Epc(...)` builds the EPC text on its own.

### E-invoices: ZUGFeRD 2 and Factur-X

```csharp
var invoice = Invoice.Create("INV-2026-117").Issued(new DateTime(2026, 12, 4)).DueInDays(14)
    .Seller(s => s.Name("Liffey Software Ltd").PostalAddress("1 Grand Canal Square", "D02 X285", "Dublin", "IE").TaxId("IE1234567T"))
    .Buyer(b => b.Name("Shannon Logistics Ltd").PostalAddress("Dock Road", "V94 E7F2", "Limerick", "IE"))
    .Currency("EUR", CultureInfo.GetCultureInfo("en-IE")).TaxRate(23)
    .Item(i => i.Description("Consulting").Quantity(8, "hrs").UnitPrice(120m))
    .PaymentAccount("IE29 AIBK 9311 5212 3456 78")
    .EInvoice();                                   // EInvoiceProfile.EN16931 (default) or Basic

byte[] pdf = invoice.GeneratePdf();                // PDF/A-3b with factur-x.xml embedded
string xml = invoice.ToCiiXml();                   // the CII XML on its own
```

`EInvoice()` works on `Invoice` and `CreditNote`. It turns the PDF into PDF/A-3b and embeds the invoice as UN/CEFACT Cross Industry Invoice XML. The file is named `factur-x.xml`, with the Factur-X XMP schema, which is the format of ZUGFeRD 2.x and Factur-X 1.0.
- **Required data:** seller and buyer need `PostalAddress` (with a country) and the seller needs a VAT number. If anything is missing, the exception lists all of it.
- **Tax categories:** 0% lines are zero-rated (Z), or exempt (E) with `TaxExemption("…")`.
- **Delivery date:** set it with `DeliveryDate`; it defaults to the issue date.
- **Units of measure:** they come from the unit names ("hrs" becomes `HUR`, "kg" becomes `KGM`) or from `UnitCode`.

The XML passes the official Factur-X 1.09 XSDs and the EN 16931 schematron with no errors or warnings; see [Verification](#verification). XRechnung (the German public-sector CIUS) and Peppol UBL are not produced.

![The e-invoice sample](docs/images/demo-e-invoice.png)

### English letters

British letters use A4, `en-GB` dates ("18 January 2027") and *Yours sincerely* or *Yours faithfully*. American letters use US Letter paper, `en-US` dates ("June 7, 2027"), a colon after the salutation and *Sincerely*.

```csharp
Letter.Create()
    .From(s => s.Name("Northwind Studio Ltd").Address("12 Harbour Road", "Bristol BS1 5TT").Phone("0117 496 0123"))
    .To(r => r.Name("Ms Dana Whitfield").Address("Contoso Pharmaceuticals", "400 Science Park", "Cambridge CB4 0WS"))
    .Date(new DateTime(2027, 1, 18)).Culture("en-GB")
    .Reference("Invoice", "INV-2026-0042")
    .Subject("Reminder: invoice INV-2026-0042 is overdue")
    .Salutation("Dear Ms Whitfield,")
    .Paragraph("According to our records, the invoice below has not yet been paid.")
    .Summary(s => s.Title("Amount outstanding").Row("Invoice INV-2026-0042", "£6,182.40")
        .Row("Paid on account", "−£1,000.00").Total("Balance due", "£5,182.40"))
    .Callout("Please pay by 1 February 2027", "Sort code 12-34-56, account 12345678.", "#B42318")
    .Closing("Yours sincerely,")
    .Signatory("Sam Patel", "Credit Controller")
    .GeneratePdf();

// American English: US Letter paper and US dates.
Letter.Create().Culture("en-US").Theme(t => t.PageSize(PageSize.Letter)) /* ... */ .Closing("Sincerely,");
```

The demo's [English letters](https://dotnetappdev.github.io/pdffree/english-letters) page has six of them. Five are British: a payment reminder, a job offer, a reply to a complaint, a rent increase notice and a reference ("To whom it may concern"). The sixth is an American business letter. The source is in [`EnglishLetterSample.cs`](samples/FreePdf.Demo/Samples/EnglishLetterSample.cs).

![A payment reminder in British English](docs/images/demo-english-letters.png)

| | |
|---|---|
| ![A job offer with its main terms in a summary panel](docs/images/demo-english-job-offer.png) | ![An American business letter on US Letter paper](docs/images/demo-english-us-letter.png) |
| ![A reply to a customer complaint](docs/images/demo-english-complaint.png) | ![A rent increase notice](docs/images/demo-english-rent-increase.png) |

### Official and government letters

`Letter` has the building blocks that bills, notices and decision letters need:

```csharp
Letter.Create()
    .From(s => s.Name("Kingsbridge Borough Council").Address("Civic Centre", "Kingsbridge KB1 2AA").Phone("0300 123 4567"))
    .To(r => r.Name("Ms Dana Whitfield").Address("17 Orchard Lane", "Kingsbridge KB4 7QT"))
    .Reference("Account number", "40091827")
    .Subject("Council Tax bill for 2027/28")
    .Marking("OFFICIAL")                                                   // top and bottom of every page
    .Summary(s => s.Title("Your Council Tax").Row("Band D charge", "£2,148.60")
        .Row("Single person discount", "−£537.15").Total("To pay", "£1,611.45"))
    .Heading("Help with paying")
    .Bullets("Council Tax Support for people on a low income", "Discounts for students and carers")
    .Callout("Has anything changed?", "Tell us within 21 days if you move.")
    .PaymentSlip(p => p.Title("Payment slip").Line("Account number", "40091827")
        .Amount("Amount", "£161.25").Barcode("40091827").QrCode("https://pay.example/40091827", "Pay online"))
    .GeneratePdf();
```

- **`Summary`** is a shaded panel of figures with a bold total.
- **`Callout`** is a boxed notice for deadlines and appeal rights, with an optional edge colour.
- **`Heading`** keeps itself on the same page as the text that follows it.
- **`Marking`** prints a protective marking such as OFFICIAL-SENSITIVE.
- **`PaymentSlip`** adds a tear-off slip under a dashed cut line. It can hold a Code 128 barcode, a QR code (for example `PaymentQr.Epc(...)` for a SEPA transfer) and instructions.
- **DIN 5008 letters** label the sender's phone, email and website in the information block, in the letter's language.

The demo has four examples: a council tax bill, a US tax notice on Letter paper, a benefit decision and a council licence fee notice in the window-envelope layout (DIN 5008 form B) with a SEPA payment QR code.

![Government letters in the demo](docs/images/demo-government.png)

### Medical letters

The same blocks make healthcare letters: a `CONFIDENTIAL` marking on every page, a summary of the patient's figures, a medicines table, safety-netting advice in a red callout and a copy to the patient:

```csharp
Letter.Create()
    .From(s => s.Name("Riverside General Hospital").Address("Diabetes Outpatients", "Ashford Vale AV2 9RG"))
    .To(r => r.Name("Dr Priya Raman").Address("Northgate Medical Practice", "Ashford Vale AV1 3NP"))
    .Reference("Hospital no.", "RGH 0457 2291")
    .Subject("Re: Mrs Eleanor Hughes, born 3 May 1961")
    .Marking("CONFIDENTIAL: PATIENT INFORMATION", "#B42318")
    .Summary(s => s.Title("Seen today").Row("HbA1c", "58 mmol/mol").Row("Blood pressure", "142/86 mmHg"))
    .Heading("Medication changes")
    .Body(c => c.Table(/* medicine, dose, change */))
    .Callout("Advice given to the patient", "Call 999 if you have chest pain or become more breathless.", "#B42318")
    .Signatory("Dr Marcus Bell", "Consultant in Diabetes and Endocrinology")
    .CarbonCopy("Mrs Eleanor Hughes (patient)")
    .Theme(t => t.Font(FontManager.Sans, 14))                              // large print
    .GeneratePdf();
```

The demo has five: a clinic letter to the GP, a discharge summary, an urgent GP referral, an appointment letter with a tear-off reply slip (barcode and QR code), and a results letter for the patient with an HbA1c trend chart drawn on a `Canvas`. Each can be printed in large print. The hospital, practice and patient are made up, and the clinical content is not medical advice.

![Medical letters: a clinic letter, a discharge summary, a results letter with a chart and an appointment letter](docs/images/medical-letters.png)

![The Medical letters page of the demo, showing the results letter](docs/images/demo-medical-letters.png)

## What the engine supports

| Area | Supported |
|---|---|
| File structure | PDF 1.0–2.0, xref tables and streams, hybrid files, incremental updates, object streams, repair of broken xref tables by scanning |
| Filters | Flate (with PNG/TIFF predictors), LZW, ASCII85, ASCIIHex, RunLength, DCT (JPEG) |
| Encryption | Reads the standard security handler R2–R6 (RC4 40/128-bit, AES-128, AES-256) with user and owner passwords; writes AES-128 (R4) and AES-256 (R6) |
| Fonts | Embedded TrueType, CFF (including CID-keyed), Type 1 and Type 3; simple and composite (Type0) fonts; encodings, `Differences`, CMaps and `ToUnicode` |
| Standard 14 fonts | Drawn with the bundled [Liberation](https://github.com/liberationfonts/liberation-fonts) fonts, which have the same metrics as Helvetica, Times and Courier |
| Graphics | Paths, dashes, caps and joins, clipping (including text clipping), all text render modes, form XObjects, transparency groups, constant alpha, blend modes |
| Colour | Gray, RGB, CMYK, Lab, ICCBased (via its alternate space), Indexed, Separation, DeviceN; functions of types 0, 2, 3 and 4 |
| Patterns and shadings | Tiling patterns; function-based, axial and radial shadings |
| Images | Image XObjects and inline images, image masks, `/Decode`, `/SMask` and colour-key masks |
| Pages | `/Rotate`, CropBox, annotation appearance streams (the Hidden and NoView flags are respected) |

Not supported yet. Pages still render, and the unsupported part is skipped:
- JPEG 2000 (JPX), JBIG2 and CCITT fax images;
- mesh shadings (types 4–7);
- soft masks set in an ExtGState;
- the built-in encodings of Symbol and ZapfDingbats when the font is not embedded;
- predefined CJK CMaps other than Identity.

CMYK and ICC colours use simple conversions, not colour management.

The parser is designed for untrusted input. Decoded streams are size-capped. Recursion (forms, patterns, Type 3 glyphs, object references) is depth-limited and guarded against cycles. A malformed file throws `PdfFormatException` rather than crashing or hanging, and the test suite fuzzes this.

## Razor Pages / MVC

```csharp
builder.Services.AddFreePdf(o => o.MaxDpi = 300);
builder.Services.AddFreePdfFileSource(Path.Combine(builder.Environment.ContentRootPath, "Pdfs")); // or your own IPdfSourceProvider
var app = builder.Build();
app.MapFreePdf();   // GET /pdf/{id}/info  and  GET /pdf/{id}/page/{n}?dpi=144&format=png|jpeg|webp
```

```cshtml
@addTagHelper *, FreePdf.AspNetCore

<pdf-viewer doc-id="annual-report" />                                  @* every page, scrolling, with page and zoom controls *@
<pdf-viewer doc-id="annual-report" mode="single" zoom="fit-page" height="600px" download-url="/files/annual-report.pdf" />
<pdf-page doc-id="annual-report" page="0" dpi="144" />                 @* just one page, as an <img> *@
```

`<pdf-viewer>` works the same in Razor Pages and MVC views:
- **Controls:** a toolbar with previous and next, a page number box, zoom (fit width, fit page, 25% to 400%), a continuous or single-page switch and an optional Download link. It also takes the arrow keys.
- **Loading:** pages load from the endpoints above as they scroll into view, at the resolution of the screen (sharp on high-DPI displays, up to `MaxDpi`). It works without other scripts or libraries.
- **Script and styles:** `MapFreePdf()` serves the viewer's script and stylesheet (`/pdf/_viewer/viewer.js` and `viewer.css`), and the first viewer on a page links them.
- **Scripting:** each viewer raises `freepdf:load` and `freepdf:pagechange` events. `FreePdfViewer.init(element)` returns `goTo`, `next`, `previous` and `setZoom`.
- **Attributes:** `page` (0-based), `zoom` (`fit-width`, `fit-page` or a number), `mode` (`continuous` or `single`), `toolbar`, `height`, `format` and `include-assets="false"` (when your layout links the files itself).

[`samples/FreePdf.Web`](samples/FreePdf.Web) shows both: a Razor Page and an MVC view.

Implement `IPdfSourceProvider` to load PDFs from a database or blob storage, and to check that the current user may see them. Unknown ids return 404. Unreadable PDFs return 422.

## Blazor

```csharp
builder.Services.AddFreePdfBlazor();
```

```razor
<link href="_content/FreePdf.Blazor/freepdf.css" rel="stylesheet" />
<PdfViewer Data="@pdfBytes" @bind-PageIndex="page" @bind-Zoom="zoom" OnLoaded="n => pageCount = n" />
```

`PdfViewer` works in every render mode:
- **Server (Blazor Server, Interactive Server, static SSR):** pages are rendered on the server.
- **WebAssembly:** pages are rendered in the browser. Add `SkiaSharp.NativeAssets.WebAssembly` and install the `wasm-tools` workload, as [the demo site](samples/FreePdf.Demo) does. Its *Open a PDF* page has a *Viewer component* tab running `<PdfViewer>` in WebAssembly.
- **Alternative for WebAssembly:** show pages from your server's `MapFreePdf()` endpoints instead, to keep the download small.

To serve a generated PDF from ASP.NET Core, return `Results.File(pdf, "application/pdf", "invoice.pdf")`. To preview one in Blazor, pass the bytes to `<PdfViewer Data="@pdf" />`.

## Windows Forms

```csharp
using FreePdf.WinForms;

var viewer = new PdfViewer { Dock = DockStyle.Fill };
form.Controls.Add(viewer);
viewer.Open("report.pdf");                 // or Open(stream), Open(bytes, password), or set viewer.Document
viewer.PageIndexChanged += (s, e) => status.Text = $"Page {viewer.PageIndex + 1} of {viewer.PageCount}";
```

`PdfViewer` (in `FreePdf.WinForms`) is a Windows Forms control. It shows up in the Visual Studio toolbox and works on .NET Framework 4.6.2+ and .NET 8 and 10.

- **Layout and zoom:** all pages one under another or one at a time. Fit width, fit page, or any zoom from 10% to 800%, with sharp pages on high-DPI screens.
- **Navigation:** a toolbar for pages, zoom and printing, which you can add buttons to through `viewer.Toolbar`. The mouse wheel scrolls, Ctrl+wheel zooms and you can drag the pages. Page Up/Down, Home/End, the arrow keys, Ctrl+plus/minus, Ctrl+0, Ctrl+C (copy the page's text) and Ctrl+P also work.
- **Rendering:** pages render on background threads and recently viewed ones are cached, so long documents scroll smoothly. Very high zooms are rendered smaller and stretched rather than using unbounded memory.
- **Printing:** `Print()` opens the print dialog, with page ranges and the current page. `CreatePrintDocument()` gives a `PrintDocument` for a `PrintPreviewDialog`. Each page is fitted to the paper and turned to landscape when it is wider than tall.
- **Passwords:** encrypted PDFs raise `PasswordRequired`, or the viewer asks the user itself.
- **Bitmaps:** `page.ToBitmap(dpi)` renders any page to a `System.Drawing.Bitmap`, for a `PictureBox` or saving to a file.

[`samples/FreePdf.WinFormsDemo`](samples/FreePdf.WinFormsDemo) is a .NET 10 demo app built on it. A list on the left holds example documents generated with FreePdf (a three-page invoice, a report with a landscape page and charts, a letter, and a password-protected file whose password is `secret`) and the files you open. On the right are page thumbnails, the document's details and the current page's text. It opens files from the menu, by drag and drop or from the command line, and can save a copy, print and show a print preview.

## Bring your own engine

`PdfDocument.Load(stream, engine)` accepts any `FreePdf.Engine.IPdfEngine`, so the engine can be replaced without changing calling code. `FreePdfEngine.Shared` is the default.

## Threading

`PdfDocument` is safe to share between threads. Calls on one document run one at a time. Different documents have no shared lock, so they render fully in parallel.

## Samples and demos

Everything in `src/` is a **library that ships as a NuGet package**. That includes `FreePdf.Blazor` and `FreePdf.AspNetCore`. They are class libraries because they are the Blazor component and the ASP.NET Core integration you add to *your* app. They are not demos, and you can't run them on their own.

The demos are separate **apps** in `samples/`. They are not part of any package.

**The quickest way to run one:** open `FreePdf.sln` in Visual Studio, right-click a project in the *samples* folder (for example **FreePdf.WinFormsDemo**), choose *Set as Startup Project* and press F5. Opened from `FreePdf.sln`, the samples reference the library projects in `src/` directly, so there is nothing to build first. (The Blazor WebAssembly demo site, `FreePdf.Demo`, needs the `wasm-tools` workload, so it is only in `samples/FreePdf.Samples.sln`.)

Built on their own or from their own solution, `samples/FreePdf.Samples.sln`, they reference the **FreePdf NuGet packages** (`<PackageReference Include="FreePdf" />`) exactly as your own app would. Steps 1 and 2 below cover that.

| Sample | What it is | Framework |
|---|---|---|
| [`samples/FreePdf.Demo`](samples/FreePdf.Demo) | The [live demo site](https://dotnetappdev.github.io/pdffree/) (Blazor WebAssembly) | .NET 10 |
| [`samples/FreePdf.Samples`](samples/FreePdf.Samples) | Console app that writes an invoice, quote, receipt, DIN 5008 letter and layout showcase | .NET 10 |
| [`samples/FreePdf.WebForms`](samples/FreePdf.WebForms) | ASP.NET Web Forms page that previews (`.ashx` handler) and downloads a generated invoice | .NET Framework 4.8 |
| [`samples/FreePdf.Web`](samples/FreePdf.Web) | ASP.NET Core site with `<pdf-viewer>` on a Razor Page and in an MVC view | .NET 10 |
| [`samples/FreePdf.WinFormsDemo`](samples/FreePdf.WinFormsDemo) | Windows Forms demo app: the `PdfViewer` control with example documents, thumbnails, details and text panels | .NET 10 (Windows) |

### 1. Get the packages

The samples restore FreePdf version `<VersionPrefix>-local` (currently `0.1.0-local`) from `artifacts/packages`. Their package sources are set in [`samples/nuget.config`](samples/nuget.config). Pack the current sources into that folder once, and again whenever you change the libraries:

```bash
samples/build-local-packages.sh        # macOS/Linux
```

```powershell
.\samples\build-local-packages.ps1      # Windows
```

To use a version published on nuget.org instead, pass it to any build or run command, for example `dotnet run -p:FreePdfVersion=0.1.0`.

### 2. Run a sample

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Each sample runs on its own.

**Demo site** (Blazor WebAssembly). Open the URL it prints, usually http://localhost:5000:

```bash
dotnet workload install wasm-tools        # once; SkiaSharp's native code is linked into the WebAssembly runtime
cd samples/FreePdf.Demo
dotnet run
```

**Console samples.** This writes the PDFs to `./out`:

```bash
dotnet run --project samples/FreePdf.Samples -- out
```

**ASP.NET Core (Razor Pages and MVC).** Open the URL it prints. `/` is the Razor Page and `/documents/report` is the MVC view:

```bash
cd samples/FreePdf.Web
dotnet run
```

**Windows Forms viewer** (Windows only). It opens a generated invoice. You can also pass a PDF to open:

```bash
dotnet run --project samples/FreePdf.WinFormsDemo -- path/to/file.pdf
```

**Web Forms** (Windows only, since it needs .NET Framework 4.8 and IIS Express). Build it, then serve the project folder and open http://localhost:8080/Default.aspx:

```powershell
dotnet build samples\FreePdf.WebForms
& "C:\Program Files\IIS Express\iisexpress.exe" /path:"$PWD\samples\FreePdf.WebForms" /port:8080
```

It builds on any OS (`dotnet build` uses the .NET Framework reference assemblies), but only Windows can run it.

**In Visual Studio:** open `samples/FreePdf.Samples.sln`, right-click a project and choose **Set as Startup Project**, then press F5. For Web Forms, use the IIS Express command above, or attach the folder to IIS as an application.

## Demo site

`samples/FreePdf.Demo` is the live demo, a **Blazor WebAssembly site on .NET 10** modelled on the QuickGrid sample site. Every example on it is live, not a picture. Change an option, such as the language, currency, tax rate, line items, letter form or number of table rows, and FreePdf builds the PDF again in your browser. FreePdf's own renderer then draws the new pages on screen. Like the QuickGrid samples, every PDF shows the code that built it directly underneath: just the method that made that PDF and everything it uses (helpers, constants and settings), not the code for the page's other PDFs. Pick another letter or scenario and the code follows it. A *Whole file* switch shows the complete sample file, and *Copy* copies either one.

![Under every preview: the code that built that PDF, here the discharge summary](docs/images/demo-code-under-preview.png)

Each example also shows:
- a *Source code* tab with the exact C# that produced it, and how to use that document in your own app: a console app, an ASP.NET Core endpoint or MVC controller, a Razor page (with the `<pdf-page>` tag helper), a Blazor page with `<PdfViewer>`, ASP.NET Web Forms (`.aspx`, code-behind and an `.ashx` preview handler) and plain HTML with JavaScript. The examples are built from each sample's own code, and every file has a *Copy* button;
- an *Open* and a *Download PDF* button.

![The Source code tab: the same document from a console app, ASP.NET Core, Razor Pages, Blazor, Web Forms and HTML](docs/images/demo-source-code.png)

The examples:
- business documents: invoices, e-invoices (with the embedded `factur-x.xml`), quotes, receipts, credit notes and DIN 5008 letters;
- English letters: a payment reminder, job offer, complaint reply, rent increase notice and reference in British English, and an American business letter;
- medical letters: a clinic letter to a GP, a discharge summary, an urgent referral, an appointment letter with a reply slip and a blood results letter with a trend chart, each in normal or large print;
- government letters: a council tax bill with a tear-off payment slip, a tax notice, a benefit decision with a protective marking, and a licence fee notice with a SEPA QR code;
- layout: text and fonts, tables and pagination, rows, columns and images, QR codes and barcodes, shapes and charts, and password protection;
- complex PDFs: a bank statement, annual report, product catalogue, event tickets, shipping labels, certificates, a payslip, a lab report, a contract and a rota calendar;
- a PDF viewer that opens any file and shows its pages, text, metadata and attachments.

Nothing is uploaded: SkiaSharp is compiled to WebAssembly, so generating, parsing and rendering all happen on the visitor's machine.

To run it locally, see [Samples and demos](#2-run-a-sample).

`.github/workflows/demo.yml` publishes the site to GitHub Pages on every push to `main`. In the repository's Settings → Pages, set the source to **GitHub Actions** once.

The screenshots below are for this README only; they were taken from the running site.

| | |
|---|---|
| ![Overview](docs/images/demo-overview.png) | ![DIN 5008 letter](docs/images/demo-letter.png) |
| ![Rows, columns and images](docs/images/demo-layout.png) | ![Open a PDF](docs/images/demo-viewer.png) |
| ![Text and fonts](docs/images/demo-text.png) | ![Tables that split across pages](docs/images/demo-tables.png) |
| ![Shapes and charts](docs/images/demo-shapes.png) | ![Complex PDFs](docs/images/demo-complex-pdfs.png) |

## Verification

- **QR codes and barcodes:** 115 generated codes, decoded with zxing-cpp. They cover QR versions 1–40, all error correction levels and every encoding mode, plus Code 128. The tests pin these encodings.
- **E-invoice XML:** checked with the official Factur-X 1.09 XSDs and the EN 16931 schematron (run with Saxon). Five invoices were tested, covering several tax rates, line and document discounts, shipping, prepayment, tax exemption, a credit note and the BASIC profile. There were no errors or warnings.
- **PDF/A:** checked structurally only. Poppler reads the XMP, the attachments and the dates. LittleCMS loads the ICC profile, and it maps colours exactly like LittleCMS's own sRGB. A full PDF/A validator (veraPDF) has **not** been run yet.

## Building and testing

The repository builds with the **.NET 10 SDK** (`global.json`). The tests run on .NET 10 and .NET 8, so install the .NET 8 runtime too if you want to run both.

```bash
dotnet build           # FreePdf.sln: the libraries and tests (not the samples)
dotnet test            # net10.0 and net8.0; on Windows the core tests also run on .NET Framework 4.8
dotnet pack -c Release -o artifacts
```

Most tests build their PDFs in code (`tests/Shared/TestPdf.cs`). Features that need real font programs, encryption or unusual file structure use small files in `tests/FreePdf.Tests/Fixtures`. `make_fixtures.py` there regenerates them; it needs `fonttools`, `pypdf`, `cryptography` and `pillow`. That folder also has one real export each from LibreOffice and Chromium.

## Licences

FreePdf is MIT. SkiaSharp is MIT.

`FreePdf.Parsing` embeds the unmodified Liberation fonts 2.1.5, which are under the SIL Open Font License 1.1 (`Liberation.OFL.txt`). It also embeds the Adobe Glyph List, which is under the BSD-3-Clause licence (`glyphlist.LICENSE.txt`). Both licence files are in the package.

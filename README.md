# FreePdf

Open, view, convert **and create** PDFs from **.NET Framework 4.6.2+**, **.NET 8+**, **Razor Pages/MVC** and **Blazor**.

- **Its own PDF engine.** FreePdf reads and draws PDFs with its own code (`FreePdf.Parsing`). It uses no other PDF library, managed or native.
- **[SkiaSharp](https://github.com/mono/SkiaSharp) for drawing.** SkiaSharp is a 2D graphics library. FreePdf uses it to fill paths, draw glyph outlines and images, encode PNG/JPEG/WebP, and write image-only PDFs.

> Status: **0.1.0, pre-release.** The API may still change before 1.0 (see [VERSIONING.md](VERSIONING.md)).

## Packages

| Package | Targets | What it is |
|---|---|---|
| `FreePdf` | netstandard2.0, net462, net8.0 | **Start here.** `PdfFile`, `PdfConverter`, and everything below wired up |
| `FreePdf.Core` | netstandard2.0, net462, net8.0 | API and abstractions only (`PdfDocument`, `PdfPage`, `IPdfRenderer`, `IPdfEngine`); no dependencies |
| `FreePdf.Parsing` | netstandard2.0, net462, net8.0 | The PDF reader: objects, filters, encryption, fonts, content streams, text extraction. Fully managed; no SkiaSharp |
| `FreePdf.Skia` | netstandard2.0, net462, net8.0 | `FreePdfEngine` (draws pages with SkiaSharp), `SkiaPdfRenderer` (PNG/JPEG/WebP/`SKBitmap`), `SkiaPdfWriter` (images to PDF) |
| `FreePdf.Layout` | netstandard2.0, net462, net8.0 | Create PDFs from code with a fluent layout API: text, columns, rows, tables, images, headers, footers, page numbers |
| `FreePdf.Documents` | netstandard2.0, net462, net8.0 | Fluent invoices, quotes, credit notes, receipts and letters (including DIN 5008), built on `FreePdf.Layout` |
| `FreePdf.AspNetCore` | net8.0 | `AddFreePdf()`, `MapFreePdf()` page-image endpoints, `<pdf-page>` tag helper |
| `FreePdf.Blazor` | net8.0 | `<PdfViewer>` component |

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

`FreePdf.Layout` describes a document as nested containers, and FreePdf lays it out and splits it into pages. Every container holds one thing. Decorators such as `Padding`, `Background`, `Border` and `AlignRight` return a new container for their content. `Text`, `Column`, `Row`, `Table`, `Image` and `LineHorizontal` fill a container.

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
- CFF-based `.otf` fonts and font fallback;
- row spans;
- PDF/A.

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

- **`Invoice`, `Quote`, `CreditNote` and `Receipt`** share one builder. Each line is rounded to the currency (yen has no decimals). Tax is calculated per rate after any document discount, and shipping is taxed at its own rate.
- **Amounts and dates** follow the culture you choose, for example "£1,234.50" in en-GB or "1.234,50 €" in de-DE.
- **Labels** come in English, German, French and Spanish, and you can change any of them: `.Labels(l => l.Tax = "GST")`.
- **`Theme`** sets the accent colour, font, page size and margins.
- **`Letter`** produces standard business letters or DIN 5008 forms A and B. The DIN forms put the address in the window-envelope position and add fold and punch marks.
- **`ToDocument()`** returns the underlying `FreePdf.Layout` document if you need more control.

`samples/FreePdf.Samples` generates an example of each: `dotnet run --project samples/FreePdf.Samples -- out`.

These documents are printable PDFs, not structured e-invoices. If you have to send ZUGFeRD/Factur-X, XRechnung or Peppol invoices, those aren't produced yet.

## What the engine supports

| Area | Supported |
|---|---|
| File structure | PDF 1.0–2.0, xref tables and streams, hybrid files, incremental updates, object streams, repair of broken xref tables by scanning |
| Filters | Flate (with PNG/TIFF predictors), LZW, ASCII85, ASCIIHex, RunLength, DCT (JPEG) |
| Encryption | Standard security handler R2–R6: RC4 40/128-bit, AES-128, AES-256; user and owner passwords |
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
<pdf-page doc-id="annual-report" page="0" dpi="144" />
```

Implement `IPdfSourceProvider` to load PDFs from a database or blob storage, and to check that the current user may see them. Unknown ids return 404. Unreadable PDFs return 422.

## Blazor

```csharp
builder.Services.AddFreePdfBlazor();
```

```razor
<link href="_content/FreePdf.Blazor/freepdf.css" rel="stylesheet" />
<PdfViewer Data="@pdfBytes" @bind-PageIndex="page" @bind-Zoom="zoom" OnLoaded="n => pageCount = n" />
```

`PdfViewer` renders on the server, so use Blazor Server, Interactive Server, or static SSR. For WebAssembly apps, call the `MapFreePdf()` endpoints on your server. The engine itself is managed code; running it in the browser through SkiaSharp's WebAssembly assets is not tested yet.

To serve a generated PDF from ASP.NET Core, return `Results.File(pdf, "application/pdf", "invoice.pdf")`. To preview one in Blazor, pass the bytes to `<PdfViewer Data="@pdf" />`.

## Bring your own engine

`PdfDocument.Load(stream, engine)` accepts any `FreePdf.Engine.IPdfEngine`, so the engine can be replaced without changing calling code. `FreePdfEngine.Shared` is the default.

## Threading

`PdfDocument` is safe to share between threads. Calls on one document run one at a time. Different documents have no shared lock, so they render fully in parallel.

## Building and testing

```bash
dotnet build
dotnet test            # on Windows the core tests also run on .NET Framework 4.8
dotnet pack -c Release -o artifacts
```

Most tests build their PDFs in code (`tests/Shared/TestPdf.cs`). Features that need real font programs, encryption or unusual file structure use small files in `tests/FreePdf.Tests/Fixtures`. `make_fixtures.py` there regenerates them; it needs `fonttools`, `pypdf`, `cryptography` and `pillow`. That folder also has one real export each from LibreOffice and Chromium.

## Licences

FreePdf is MIT. SkiaSharp is MIT.

`FreePdf.Parsing` embeds the unmodified Liberation fonts 2.1.5, which are under the SIL Open Font License 1.1 (`Liberation.OFL.txt`). It also embeds the Adobe Glyph List, which is under the BSD-3-Clause licence (`glyphlist.LICENSE.txt`). Both licence files are in the package.

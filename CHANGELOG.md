# Changelog

All notable changes are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/), and versions follow [SemVer](VERSIONING.md).

## [0.1.0] - Unreleased

### Fixed
- AES encryption and decryption now work in Blazor WebAssembly, where .NET has no AES: FreePdf uses its own managed AES there. Before this, opening an AES-encrypted PDF in the browser failed.
- Reading AES-256 PDFs: passwords are normalised (NFKC) as the PDF 2.0 SASLprep profile asks.
- Demo: `dotnet run` (Development environment) failed at startup because a singleton depended on the scoped `HttpClient`.

### Changed
- Documents: a long value in the header (a reference, say) wraps clear of its label instead of running into it.
- Demo: every PDF is in English. The e-invoice is now from an Irish company (EUR, 23% VAT, English labels), the German fee notice is replaced by an English licence fee notice in the same window-envelope layout, the invoice's language menu offers UK and US English only, and the Unicode line on the text page uses English words. Amounts and decimals in the tables, annual report and shipping labels no longer follow the visitor's browser language (a German browser showed "52,05 €" for "£52.05").

### Added
- `FreePdf.WinForms`, a new package with a `PdfViewer` Windows Forms control for .NET Framework 4.6.2+, .NET 8 and .NET 10:
  - **Layout and zoom:** continuous or single-page view, zoom with fit width and fit page, and a toolbar.
  - **Navigation:** keyboard, mouse-wheel, Ctrl+wheel and drag.
  - **Rendering:** pages render in the background with a page cache, and stay sharp on high-DPI screens.
  - **Printing and text:** printing with page ranges, a `PrintDocument` for print preview, and copying a page's text.
  - **Passwords:** encrypted PDFs raise a `PasswordRequired` event or prompt the user.
  - **Bitmaps:** `PdfPage.ToBitmap(dpi)` renders a page to a `System.Drawing.Bitmap`.
  - **Sample:** `samples/FreePdf.WinFormsDemo`, a .NET 10 demo app with example documents, page thumbnails, document details and page text.
- `FreePdf.AspNetCore`: a `<pdf-viewer>` tag helper for Razor Pages and MVC. It shows every page in a scrolling area with page and zoom controls (fit width, fit page, 25% to 400%), continuous or single-page view and an optional Download link. Page images load as they scroll into view at the screen's resolution. `MapFreePdf()` serves its script and stylesheet, which have no dependencies. Sample: `samples/FreePdf.Web`, with a Razor Page and an MVC view.
- Demo: the *Open a PDF* page has a *Viewer component* tab running FreePdf.Blazor's `<PdfViewer>` in WebAssembly.
- `FreePdf.Layout`: password protection. `DocumentDescriptor.Encrypt(userPassword, ownerPassword, permissions, algorithm)` encrypts the PDF with the standard security handler, using AES-256 (revision 6, the default) or AES-128 (revision 4). Strings and streams are encrypted, attachments included. `PdfPermissions` sets what readers with the user password may do. A null owner password gives a random one, so the restrictions cannot be lifted. `Invoice`, `Quote`, `Receipt`, `CreditNote`, `PurchaseOrder` and `Letter` have `.Encrypt(...)` too. It cannot be combined with PDF/A or e-invoices. The demo has a *Password protection* page.
- `FreePdf.Documents`: a list of lines in one call on every document type. `Items(IEnumerable<LineItem>)`, `Items(params LineItem[])` and `Items(source, row => new LineItem(...))` sit next to the existing `Item(...)`; `LineItem` has description, detail, quantity, unit, unit price, tax rate, discount and unit code, checked like the fluent line.
- `FreePdf.Documents`: `PurchaseOrder`, with `From`, `Supplier`, `DeliverTo` and `DeliverBy`, in all four label languages. The demo's quotes page has a 14-line purchase order, and its invoice, quote, receipt, credit note and e-invoice samples build their lines from lists.
- Demo: every PDF shows the code that built it under the preview, as the QuickGrid samples do. Only the method behind that PDF and what it uses are shown (on pages with several letters, the selected one), with a *Whole file* switch and a *Copy* button. The *C# document* tab follows the same PDF. The quote, receipt and credit note samples are now separate methods.
- Demo: *Medical letters*, five healthcare letters built with `Letter`: a clinic letter to a GP, a discharge summary, an urgent referral, an appointment letter with a tear-off reply slip and a results letter with a trend chart, each with a confidential marking and an optional large-print theme.
- Demo: the *Code* tab is now *Source code*. Next to the sample's C#, it shows how to use that document in a console app, ASP.NET Core (minimal API and MVC), Razor Pages (with the `<pdf-page>` tag helper), Blazor (`<PdfViewer>`), ASP.NET Web Forms (`.aspx`, code-behind, `.ashx` preview) and HTML with JavaScript, each file with a *Copy* button. The demo samples also compile on .NET Framework now.
- `net10.0` builds of every package, alongside `netstandard2.0`, `net462` and `net8.0` (`FreePdf.AspNetCore` and `FreePdf.Blazor`: `net8.0` and `net10.0`). The repository now builds with the .NET 10 SDK.
- `FreePdf.Layout`: `Canvas` for shapes and charts. It draws lines, polylines, polygons, rectangles with optional rounded corners, circles, ellipses, regular polygons, stars, arcs, pie slices, ring segments and free-form paths (lines, cubic and quadratic Béziers, arcs), plus text labels and images. Shapes take a fill, a stroke, dashes, line caps and joins, the even-odd rule and transparency. The demo has a *Shapes and charts* page, and the annual report scenario now uses canvas charts.
- Demo: a *Complex PDFs* page with ten real-world documents (bank statement, annual report, product catalogue, event tickets, shipping labels, certificates, payslip, lab report, contract, rota calendar), each in its own sample file.
- Demo: an *English letters* page with a payment reminder, job offer, complaint reply, rent increase notice and reference in British English, and an American business letter on US Letter paper. More screenshots in the README.
- Blazor tests: moved to NUnit and an in-repo test renderer built on ASP.NET Core's own `Renderer`, replacing bUnit and its AngleSharp dependency.
- Samples: they now use the FreePdf NuGet packages rather than the projects in `src/` (`samples/build-local-packages.sh` / `.ps1` packs the current sources), have their own `samples/FreePdf.Samples.sln`, and include an ASP.NET Web Forms site on .NET Framework 4.8 (`samples/FreePdf.WebForms`).
- `FreePdf.Core`: `PdfDocument`, `PdfPage`, `PdfSize`, `PdfColor`, `PdfMetadata`, `RenderOptions`, `PdfLoadOptions`, `IPdfRenderer`, and the `IPdfEngine` engine abstraction.
- `FreePdf.Parsing`: FreePdf's own PDF reader. It covers the file structure (xref streams, object streams, repair), filters, the standard security handler (RC4, AES-128, AES-256), fonts (TrueType, CFF, Type 1, Type 3, CMaps, ToUnicode), colour spaces, functions, shadings, patterns, images, a content-stream interpreter and text extraction. The Liberation fonts stand in for the standard 14 fonts.
- `FreePdf.Skia`: `FreePdfEngine` (draws pages with SkiaSharp, including transparency groups and annotation appearances), `SkiaPdfRenderer` (PNG/JPEG/WebP, `SKBitmap`) and `SkiaPdfWriter.ImagesToPdf`.
- `FreePdf.Layout`: create PDFs from code with a fluent API.
  - **Content:** text with spans, wrapping, alignment, justification, kerning, underline and strikethrough; columns, rows (relative, constant and auto widths) and tables with column spans and header rows that repeat on every page; JPEG and PNG images (with alpha); lines and hyperlinks.
  - **Pages:** headers, footers, background and foreground layers, page numbers and page counts, page breaks, `KeepTogether` and `EnsureSpace`.
  - **Output:** FreePdf's own PDF writer, embedding TrueType subsets with ToUnicode maps. Fonts register through `FontManager`.
- `FreePdf.Documents`: fluent `Invoice`, `Quote`, `CreditNote`, `Receipt` and `Letter` (standard and DIN 5008 forms A and B).
  - **Totals:** `CalculateTotals()` gives per-line rounding, discounts, shipping and tax per rate.
  - **Formatting:** currency and date formats follow the culture; labels in English, German, French and Spanish; themes.
- `FreePdf.Core`: `PdfColor.FromHex` and `PdfColor.Black`.
- `FreePdf.Parsing`: `BundledFonts`, which gives access to the bundled Liberation fonts.
- `FreePdf`: `PdfFile` and `PdfConverter` convenience APIs. The package now includes `FreePdf.Layout` and `FreePdf.Documents`.
- `FreePdf.AspNetCore`: `AddFreePdf`, `MapFreePdf` endpoints, `IPdfSourceProvider`, `FileSystemPdfSourceProvider`, and the `<pdf-page>` tag helper.
- `FreePdf.Blazor`: `PdfViewer` component with page and zoom controls.

- `FreePdf.Layout`: QR codes (`QrCode`, versions 1–40, all error correction levels) and Code 128 barcodes (`Barcode`). Both encoders are FreePdf's own and draw as vectors.
- `FreePdf.Layout`: PDF/A-2b and PDF/A-3b output (`PdfA()`), with XMP metadata and an sRGB output intent. Also file attachments (`Attach`), custom XMP (`CustomXmp`), and `Align(TextAlignment)` on text descriptors.
- `FreePdf.Documents`:
  - Factur-X / ZUGFeRD 2 e-invoices (`EInvoice()`, `ToCiiXml()`), with the BASIC and EN 16931 profiles, for invoices and credit notes.
  - EPC payment QR codes (`SepaQrCode`, `PaymentQr.Epc`, `PaymentQr.IsValidIban`) and `PaymentQrCode`.
  - `PaymentAccount`, `TaxExemption` and `DeliveryDate`.
  - `PartyDescriptor.PostalAddress` and `LineItemDescriptor.UnitCode`.
- `FreePdf.Documents`: building blocks for official letters on `Letter`: `Heading`, `Bullets`, `Summary`, `Callout`, `Marking` (protective marking on every page) and `PaymentSlip` (tear-off slip with a barcode or QR code). New labels: `DetachAndReturn`, `Phone`, `Email`, `Website`.
- `FreePdf.Layout`: `LineDescriptor.Dashed()`.
- Packaging: package icon, tags, a short package readme, symbol packages (`.snupkg`) and Source Link. A release workflow publishes to nuget.org from `v*` tags.
- Demo site (`samples/FreePdf.Demo`): live examples in Blazor WebAssembly on .NET 10, with previews drawn by FreePdf's renderer, plus a GitHub Pages workflow.

### Changed
- `FreePdf.Documents`: DIN 5008 letters label the sender's phone, email and website in the information block.
- `FreePdf.Documents`: the document discount is split across tax rates so the parts add up to it exactly.
- `FreePdf.Documents`: dates now use the culture's long date without the weekday, such as "4. Dezember 2026" or "December 4, 2026".
- `FreePdf.Layout`: characters missing from a font are drawn as a replacement mark instead of the `.notdef` glyph, and dropped if they are invisible format characters. The text layer keeps them.
- MD5 (for file IDs and the RC4/AES-128 security handlers) is now computed in managed code, so writing PDFs and opening encrypted files also work in browsers.

### Removed
- The PDFium-based engine (`FreePdf.Pdfium`) that existed during development. FreePdf no longer depends on any PDF library.

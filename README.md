# FreePdf

Open, view and convert PDFs from **.NET Framework 4.6.2+**, **.NET 8+**, **Razor Pages/MVC** and **Blazor**.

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

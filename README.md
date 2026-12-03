# FreePdf

Open, view and convert PDFs from **.NET Framework 4.6.2+**, **.NET 8+**, **Razor Pages/MVC** and **Blazor**.

- **Parsing and rasterising:** [PDFium](https://pdfium.googlesource.com/pdfium/), the engine in Chrome. Native binaries come from `bblanchon.PDFium.*` and are called through FreePdf's own small P/Invoke layer, so it works on .NET Framework too.
- **Image encoding and PDF writing:** [SkiaSharp](https://github.com/mono/SkiaSharp).

> Status: **0.1.0, pre-release.** The API may still change before 1.0 (see [VERSIONING.md](VERSIONING.md)).

## Packages

| Package | Targets | What it is |
|---|---|---|
| `FreePdf` | netstandard2.0, net462, net8.0 | **Start here.** `PdfFile`, `PdfConverter`, and everything below wired up |
| `FreePdf.Core` | netstandard2.0, net462, net8.0 | API and abstractions only (`PdfDocument`, `PdfPage`, `IPdfRenderer`, `IPdfEngine`); no native code |
| `FreePdf.Pdfium` | netstandard2.0, net462, net8.0 | `PdfiumEngine`: parsing, text, rasterising (Windows, Linux, macOS; x64/arm64) |
| `FreePdf.Skia` | netstandard2.0, net462, net8.0 | `SkiaPdfRenderer` (PNG/JPEG/WebP/`SKBitmap`), `SkiaPdfWriter` (images to PDF) |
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

`PdfViewer` renders on the server, so use Blazor Server, Interactive Server, or static SSR. PDFium is native code and does not run inside Blazor WebAssembly. For WASM apps, call the `MapFreePdf()` endpoints on your server instead.

## Bring your own engine

`PdfDocument.Load(stream, engine)` accepts any `FreePdf.Engine.IPdfEngine`, so PDFium can be swapped out without changing calling code.

## Threading

`PdfDocument` is safe to share between threads. PDFium itself is single-threaded, so the engine serialises native calls behind one lock. Use several processes for parallel rendering throughput.

## Building and testing

```bash
dotnet build
dotnet test            # on Windows the core tests also run on .NET Framework 4.8
dotnet pack -c Release -o artifacts
```

Tests build their PDFs in code (`tests/Shared/TestPdf.cs`), so the repository has no binary fixtures.

## Licences

FreePdf is MIT. PDFium is BSD-3-Clause/Apache-2.0. SkiaSharp is MIT.

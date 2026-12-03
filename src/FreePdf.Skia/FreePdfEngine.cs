using System;
using FreePdf.Engine;
using FreePdf.Parsing;
using FreePdf.Parsing.Content;
using SkiaSharp;

namespace FreePdf.Skia
{
    /// <summary>
    /// FreePdf's own <see cref="IPdfEngine"/>: parsing and interpretation by FreePdf.Parsing (pure C#),
    /// rasterising with SkiaSharp. Thread-safe; documents can be used from several threads at once.
    /// </summary>
    public sealed class FreePdfEngine : IPdfEngine
    {
        /// <summary>The shared engine instance (it holds no state).</summary>
        public static FreePdfEngine Shared { get; } = new FreePdfEngine();

        /// <inheritdoc />
        public string Name => "FreePdf";

        /// <inheritdoc />
        public IPdfEngineDocument Open(byte[] data, string? password)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            try
            {
                return new Document(PdfReader.Open(data, password));
            }
            catch (PdfFormatException)
            {
                throw;
            }
            catch (Exception ex) when (ex is IndexOutOfRangeException || ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is OverflowException)
            {
                throw new PdfFormatException("The data is not a readable PDF.", ex);
            }
        }

        private sealed class Document : IPdfEngineDocument
        {
            private readonly PdfReader _reader;

            public Document(PdfReader reader)
            {
                _reader = reader;
                PageCount = reader.Pages.Count;
            }

            public int PageCount { get; }

            public PdfMetadata GetMetadata()
            {
                var info = _reader.Info;
                if (info == null)
                {
                    return PdfMetadata.Empty;
                }

                return new PdfMetadata(
                    info.GetText("Title") ?? string.Empty,
                    info.GetText("Author") ?? string.Empty,
                    info.GetText("Subject") ?? string.Empty,
                    info.GetText("Keywords") ?? string.Empty,
                    info.GetText("Creator") ?? string.Empty,
                    info.GetText("Producer") ?? string.Empty);
            }

            public PdfSize GetPageSize(int pageIndex)
            {
                var page = _reader.Pages[pageIndex];
                return new PdfSize(page.DisplayWidth, page.DisplayHeight);
            }

            public string ExtractText(int pageIndex) => TextExtractor.Extract(_reader.Pages[pageIndex]);

            public void RenderPage(int pageIndex, PixelBuffer target, PdfColor background, bool renderAnnotations)
            {
                var page = _reader.Pages[pageIndex];
                var info = new SKImageInfo(target.Width, target.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                using var bitmap = new SKBitmap(info);
                using (var canvas = new SKCanvas(bitmap))
                {
                    canvas.Clear(new SKColor(background.Red, background.Green, background.Blue, background.Alpha));
                    using var renderer = new SkiaPageRenderer(canvas);
                    renderer.ProcessPage(page, SkiaPageRenderer.DeviceMatrix(page, target.Width, target.Height), renderAnnotations);
                    canvas.Flush();
                }

                using var pixmap = bitmap.PeekPixels();
                var targetInfo = new SKImageInfo(target.Width, target.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
                pixmap.ReadPixels(targetInfo, target.Pixels, target.Stride, 0, 0);
            }

            public void Dispose()
            {
            }
        }
    }
}

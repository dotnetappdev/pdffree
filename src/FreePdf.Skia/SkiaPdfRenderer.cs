using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FreePdf.Engine;
using SkiaSharp;

namespace FreePdf.Skia
{
    /// <summary><see cref="IPdfRenderer"/> that rasterises through the document's engine and encodes with SkiaSharp.</summary>
    public sealed class SkiaPdfRenderer : IPdfRenderer
    {
        /// <summary>Renders a page to a new <see cref="SKBitmap"/> (BGRA, unpremultiplied). The caller owns the bitmap.</summary>
        public SKBitmap RenderToBitmap(PdfPage page, RenderOptions? options = null)
        {
            if (page is null)
            {
                throw new ArgumentNullException(nameof(page));
            }

            options ??= new RenderOptions();
            page.Size.ToPixels(options.Dpi, out var width, out var height);
            var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul));
            try
            {
                page.RenderTo(new PixelBuffer(bitmap.GetPixels(), width, height, bitmap.RowBytes), options.Background, options.RenderAnnotations);
                bitmap.NotifyPixelsChanged();
                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        /// <inheritdoc />
        public void RenderPage(PdfPage page, Stream output, RenderOptions? options = null)
        {
            if (output is null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            options ??= new RenderOptions();
            using var bitmap = RenderToBitmap(page, options);
            Encode(bitmap, output, options);
        }

        /// <inheritdoc />
        public async Task RenderPageAsync(PdfPage page, Stream output, RenderOptions? options = null, CancellationToken cancellationToken = default)
        {
            if (output is null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            cancellationToken.ThrowIfCancellationRequested();
            options = options?.Clone() ?? new RenderOptions();
            var encoded = await Task.Run(
                () =>
                {
                    using var bitmap = RenderToBitmap(page, options);
                    cancellationToken.ThrowIfCancellationRequested();
                    using var ms = new MemoryStream();
                    Encode(bitmap, ms, options);
                    return ms.ToArray();
                },
                cancellationToken).ConfigureAwait(false);
            await output.WriteAsync(encoded, 0, encoded.Length, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Renders a page and returns the encoded bytes.</summary>
        public byte[] RenderPageToBytes(PdfPage page, RenderOptions? options = null)
        {
            using var ms = new MemoryStream();
            RenderPage(page, ms, options);
            return ms.ToArray();
        }

        /// <summary>The MIME type for <paramref name="format"/>.</summary>
        public static string GetContentType(ImageFormat format) => format switch
        {
            ImageFormat.Png => "image/png",
            ImageFormat.Jpeg => "image/jpeg",
            ImageFormat.Webp => "image/webp",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

        private static void Encode(SKBitmap bitmap, Stream output, RenderOptions options)
        {
            var format = options.Format switch
            {
                ImageFormat.Png => SKEncodedImageFormat.Png,
                ImageFormat.Jpeg => SKEncodedImageFormat.Jpeg,
                ImageFormat.Webp => SKEncodedImageFormat.Webp,
                _ => throw new ArgumentOutOfRangeException(nameof(options), options.Format, "Unknown image format."),
            };

            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(format, options.Quality)
                ?? throw new InvalidOperationException($"SkiaSharp could not encode {options.Format}.");
            data.SaveTo(output);
        }
    }
}

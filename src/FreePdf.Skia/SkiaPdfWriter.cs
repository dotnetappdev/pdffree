using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;

namespace FreePdf.Skia
{
    /// <summary>Creates PDFs with SkiaSharp's PDF back end.</summary>
    public static class SkiaPdfWriter
    {
        /// <summary>
        /// Writes one page per image. Each page is sized so the image prints at <paramref name="imageDpi"/>
        /// (96 by default, so a 960 px wide image becomes a 10 inch page).
        /// </summary>
        /// <exception cref="ArgumentException">An image could not be decoded, or there were no images.</exception>
        public static void ImagesToPdf(IEnumerable<Stream> images, Stream output, float imageDpi = 96f)
        {
            if (images is null)
            {
                throw new ArgumentNullException(nameof(images));
            }

            if (output is null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (imageDpi <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(imageDpi));
            }

            // Decode everything first so a bad image does not leave a half-written PDF in the output.
            var bitmaps = new List<SKBitmap>();
            try
            {
                var index = 0;
                foreach (var stream in images)
                {
                    var bitmap = stream is null ? null : SKBitmap.Decode(stream);
                    if (bitmap is null)
                    {
                        throw new ArgumentException($"Image {index} could not be decoded.", nameof(images));
                    }

                    bitmaps.Add(bitmap);
                    index++;
                }

                if (bitmaps.Count == 0)
                {
                    throw new ArgumentException("At least one image is required.", nameof(images));
                }

                var scale = 72f / imageDpi;
                using var wstream = new SKManagedWStream(output);
                using var document = SKDocument.CreatePdf(wstream)
                    ?? throw new InvalidOperationException("SkiaSharp PDF support is unavailable.");
                foreach (var bitmap in bitmaps)
                {
                    var canvas = document.BeginPage(bitmap.Width * scale, bitmap.Height * scale);
                    canvas.Scale(scale);
                    canvas.DrawBitmap(bitmap, 0, 0);
                    document.EndPage();
                }

                document.Close();
            }
            finally
            {
                foreach (var bitmap in bitmaps)
                {
                    bitmap.Dispose();
                }
            }
        }
    }
}

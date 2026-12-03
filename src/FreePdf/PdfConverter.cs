using System;
using System.Collections.Generic;
using System.IO;
using FreePdf.Skia;

namespace FreePdf
{
    /// <summary>One-call conversions between PDF and images.</summary>
    public static class PdfConverter
    {
        private static readonly SkiaPdfRenderer Renderer = new SkiaPdfRenderer();

        /// <summary>Renders one page of a PDF to an encoded image.</summary>
        public static byte[] PageToImage(Stream pdf, int pageIndex, RenderOptions? options = null)
        {
            using var document = PdfFile.Load(pdf);
            return Renderer.RenderPageToBytes(document.GetPage(pageIndex), options);
        }

        /// <summary>Renders every page of a PDF to encoded images, in page order.</summary>
        public static IReadOnlyList<byte[]> AllPagesToImages(Stream pdf, RenderOptions? options = null)
        {
            using var document = PdfFile.Load(pdf);
            var result = new byte[document.PageCount][];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = Renderer.RenderPageToBytes(document.GetPage(i), options);
            }

            return result;
        }

        /// <summary>Extracts the text of every page, in page order.</summary>
        public static IReadOnlyList<string> ExtractText(Stream pdf)
        {
            using var document = PdfFile.Load(pdf);
            var result = new string[document.PageCount];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = document.GetPage(i).ExtractText();
            }

            return result;
        }

        /// <summary>Writes a PDF with one page per image.</summary>
        public static void ImagesToPdf(IEnumerable<Stream> images, Stream output, float imageDpi = 96f)
            => SkiaPdfWriter.ImagesToPdf(images, output, imageDpi);

        /// <summary>Writes a PDF with one page per image file.</summary>
        public static void ImagesToPdf(IEnumerable<string> imagePaths, string outputPath, float imageDpi = 96f)
        {
            if (imagePaths is null)
            {
                throw new ArgumentNullException(nameof(imagePaths));
            }

            var streams = new List<Stream>();
            try
            {
                foreach (var path in imagePaths)
                {
                    streams.Add(File.OpenRead(path));
                }

                using var output = File.Create(outputPath);
                SkiaPdfWriter.ImagesToPdf(streams, output, imageDpi);
            }
            finally
            {
                foreach (var s in streams)
                {
                    s.Dispose();
                }
            }
        }
    }
}

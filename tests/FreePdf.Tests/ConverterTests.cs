using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace FreePdf.Tests
{
    public class ConverterTests
    {
        [Fact]
        public void PageToImage_ReturnsPng()
        {
            var png = PdfConverter.PageToImage(TestPdf.AsStream(TestPdf.ThreePages()), 1);
            Images.IsPng(png).Should().BeTrue();
        }

        [Fact]
        public void PageToImage_BadIndex_Throws()
        {
            Action act = () => PdfConverter.PageToImage(TestPdf.AsStream(TestPdf.ThreePages()), 5);
            act.Should().Throw<ArgumentOutOfRangeException>();
        }

        [Fact]
        public void AllPagesToImages_ReturnsOneImagePerPage()
        {
            var images = PdfConverter.AllPagesToImages(TestPdf.AsStream(TestPdf.ThreePages()), new RenderOptions { Dpi = 36, Format = ImageFormat.Jpeg });
            images.Should().HaveCount(3);
            images.Should().OnlyContain(b => Images.IsJpeg(b));
        }

        [Fact]
        public void ExtractText_ReturnsTextPerPage()
        {
            var text = PdfConverter.ExtractText(TestPdf.AsStream(TestPdf.ThreePages()));
            text.Should().HaveCount(3);
            text[1].Should().Contain("Page 2");
        }

        [Fact]
        public void ImagesToPdf_RoundTrips()
        {
            var red = Images.SolidPng(96, 192, SKColors.Red);
            var blue = Images.SolidPng(192, 96, SKColors.Blue);
            using var output = new MemoryStream();

            PdfConverter.ImagesToPdf(new Stream[] { new MemoryStream(red), new MemoryStream(blue) }, output);

            using var doc = PdfFile.Load(output.ToArray());
            doc.PageCount.Should().Be(2);
            // 96 px at 96 DPI = 1 inch = 72 pt.
            doc.GetPage(0).Size.Width.Should().BeApproximately(72, 0.01);
            doc.GetPage(0).Size.Height.Should().BeApproximately(144, 0.01);

            using var bmp = new Skia.SkiaPdfRenderer().RenderToBitmap(doc.GetPage(1), new RenderOptions { Dpi = 96 });
            var centre = bmp.GetPixel(bmp.Width / 2, bmp.Height / 2);
            centre.Blue.Should().BeGreaterThan(200);
            centre.Red.Should().BeLessThan(50);
        }

        [Fact]
        public void ImagesToPdf_FromFiles()
        {
            var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "freepdf-" + Guid.NewGuid().ToString("N")));
            try
            {
                var img = Path.Combine(dir.FullName, "a.png");
                File.WriteAllBytes(img, Images.SolidPng(10, 10, SKColors.Green));
                var pdf = Path.Combine(dir.FullName, "out.pdf");

                PdfConverter.ImagesToPdf(new[] { img, img, img }, pdf);

                using var doc = PdfFile.Load(pdf);
                doc.PageCount.Should().Be(3);
            }
            finally
            {
                dir.Delete(recursive: true);
            }
        }

        [Fact]
        public void ImagesToPdf_UndecodableImage_ThrowsAndWritesNothing()
        {
            using var output = new MemoryStream();
            Action act = () => PdfConverter.ImagesToPdf(new Stream[] { new MemoryStream(new byte[] { 1, 2, 3 }) }, output);
            act.Should().Throw<ArgumentException>().WithMessage("*Image 0*");
            output.Length.Should().Be(0);
        }

        [Fact]
        public void ImagesToPdf_NoImages_Throws()
        {
            Action act = () => PdfConverter.ImagesToPdf(Enumerable.Empty<Stream>(), new MemoryStream());
            act.Should().Throw<ArgumentException>();
        }
    }
}

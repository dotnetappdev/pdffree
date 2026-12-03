using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FreePdf.Skia;
using SkiaSharp;
using Xunit;

namespace FreePdf.Tests
{
    public class SkiaRendererTests
    {
        private readonly SkiaPdfRenderer _renderer = new SkiaPdfRenderer();

        [Theory]
        [InlineData(72, 595, 842)]
        [InlineData(144, 1190, 1684)]
        public void RenderToBitmap_HasExpectedPixelSize(double dpi, int w, int h)
        {
            using var doc = PdfFile.Load(TestPdf.ThreePages());
            using var bmp = _renderer.RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = dpi });
            bmp.Width.Should().Be(w);
            bmp.Height.Should().Be(h);
        }

        [Fact]
        public void RenderToBitmap_DrawsPageContent()
        {
            // Page 0 has a red 100x100pt square in the bottom-left corner; at 72 DPI 1pt = 1px.
            using var doc = PdfFile.Load(TestPdf.ThreePages());
            using var bmp = _renderer.RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = 72 });

            var inSquare = bmp.GetPixel(50, bmp.Height - 50);
            inSquare.Red.Should().BeGreaterThan(200);
            inSquare.Green.Should().BeLessThan(50);
            inSquare.Blue.Should().BeLessThan(50);

            bmp.GetPixel(400, 400).Should().Be(SKColors.White);
        }

        [Fact]
        public void RenderToBitmap_UsesBackgroundColour()
        {
            using var doc = PdfFile.Load(new TestPdf().AddPage(50, 50, "").Build());
            using var bmp = _renderer.RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = 72, Background = new PdfColor(0, 0, 255) });
            bmp.GetPixel(25, 25).Should().Be(new SKColor(0, 0, 255));
        }

        [Fact]
        public void RenderToBitmap_TransparentBackground_LeavesEmptyAreasTransparent()
        {
            using var doc = PdfFile.Load(new TestPdf().AddPage(50, 50, "").Build());
            using var bmp = _renderer.RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = 72, Background = PdfColor.Transparent });
            bmp.GetPixel(25, 25).Alpha.Should().Be(0);
        }

        [Fact]
        public void RenderToBitmap_DifferentPagesDiffer()
        {
            using var doc = PdfFile.Load(TestPdf.ThreePages());
            var a = _renderer.RenderPageToBytes(doc.GetPage(0));
            var b = _renderer.RenderPageToBytes(doc.GetPage(1));
            a.SequenceEqual(b).Should().BeFalse();
        }

        [Fact]
        public void RenderPage_Png()
        {
            var bytes = Render(ImageFormat.Png);
            Images.IsPng(bytes).Should().BeTrue();
            using var decoded = SKBitmap.Decode(bytes);
            decoded.Width.Should().Be(793); // A4 width at the default 96 DPI
        }

        [Fact]
        public void RenderPage_Jpeg() => Images.IsJpeg(Render(ImageFormat.Jpeg)).Should().BeTrue();

        [Fact]
        public void RenderPage_Webp() => Images.IsWebp(Render(ImageFormat.Webp)).Should().BeTrue();

        [Fact]
        public void RenderPage_NullArguments_Throw()
        {
            using var doc = PdfFile.Load(TestPdf.HelloWorld());
            Action noPage = () => _renderer.RenderPage(null!, new MemoryStream());
            Action noOutput = () => _renderer.RenderPage(doc.GetPage(0), null!);
            noPage.Should().Throw<ArgumentNullException>();
            noOutput.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public async Task RenderPageAsync_WritesSameImageAsSync()
        {
            using var doc = PdfFile.Load(TestPdf.HelloWorld());
            var sync = _renderer.RenderPageToBytes(doc.GetPage(0));
            using var ms = new MemoryStream();
            await _renderer.RenderPageAsync(doc.GetPage(0), ms);
            ms.ToArray().Should().Equal(sync);
        }

        [Fact]
        public async Task RenderPageAsync_HonoursCancellation()
        {
            using var doc = PdfFile.Load(TestPdf.HelloWorld());
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            Func<Task> act = () => _renderer.RenderPageAsync(doc.GetPage(0), new MemoryStream(), null, cts.Token);
            await act.Should().ThrowAsync<OperationCanceledException>();
        }

        [Fact]
        public void RenderPage_AfterDispose_Throws()
        {
            var doc = PdfFile.Load(TestPdf.HelloWorld());
            var page = doc.GetPage(0);
            doc.Dispose();
            Action act = () => _renderer.RenderPageToBytes(page);
            act.Should().Throw<ObjectDisposedException>();
        }

        [Theory]
        [InlineData(ImageFormat.Png, "image/png")]
        [InlineData(ImageFormat.Jpeg, "image/jpeg")]
        [InlineData(ImageFormat.Webp, "image/webp")]
        public void GetContentType_MapsFormats(ImageFormat format, string expected)
            => SkiaPdfRenderer.GetContentType(format).Should().Be(expected);

        private byte[] Render(ImageFormat format)
        {
            using var doc = PdfFile.Load(TestPdf.HelloWorld());
            return _renderer.RenderPageToBytes(doc.GetPage(0), new RenderOptions { Format = format });
        }
    }
}

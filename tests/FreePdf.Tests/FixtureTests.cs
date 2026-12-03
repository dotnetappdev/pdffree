using System;
using System.IO;
using FluentAssertions;
using FreePdf.Parsing;
using FreePdf.Skia;
using SkiaSharp;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>
    /// Renders the files in Fixtures (made by Fixtures/make_fixtures.py, plus real exports from
    /// LibreOffice and Chromium) and checks the pixels and text. All renders are at 72 DPI, so one
    /// PDF point is one pixel; pixel y runs down from the top of the page.
    /// </summary>
    public class FixtureTests
    {
        private static readonly SkiaPdfRenderer Renderer = new SkiaPdfRenderer();

        internal static byte[] Fixture(string name) =>
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

        private static SKBitmap Render(string name, int page = 0, string? password = null)
        {
            using var doc = PdfFile.Load(Fixture(name), new PdfLoadOptions { Password = password });
            return Renderer.RenderToBitmap(doc.GetPage(page), new RenderOptions { Dpi = 72 });
        }

        private static string Text(string name, string? password = null)
        {
            using var doc = PdfFile.Load(Fixture(name), new PdfLoadOptions { Password = password });
            return doc.GetPage(0).ExtractText();
        }

        private static void ShouldBeNear(SKColor actual, SKColor expected, int tolerance = 40)
        {
            Math.Abs(actual.Red - expected.Red).Should().BeLessOrEqualTo(tolerance, $"red of {actual} vs {expected}");
            Math.Abs(actual.Green - expected.Green).Should().BeLessOrEqualTo(tolerance, $"green of {actual} vs {expected}");
            Math.Abs(actual.Blue - expected.Blue).Should().BeLessOrEqualTo(tolerance, $"blue of {actual} vs {expected}");
        }

        // The test font's only glyph is a square from 100 to 900 units. Drawn at 100pt from
        // (50,50) it covers 60..140 on both axes; no substitute font fills all four corners.
        [Theory]
        [InlineData("font-truetype.pdf")]
        [InlineData("font-cff.pdf")]
        [InlineData("font-type1.pdf")]
        [InlineData("font-type0.pdf")]
        public void EmbeddedFontProgram_IsUsedToDrawGlyphs(string fixture)
        {
            using var bmp = Render(fixture);
            foreach (var (x, y) in new[] { (64, 64), (136, 64), (64, 136), (136, 136), (100, 100) })
            {
                ShouldBeNear(bmp.GetPixel(x, y), SKColors.Black);
            }

            bmp.GetPixel(100, 40).Should().Be(SKColors.White);
            bmp.GetPixel(160, 100).Should().Be(SKColors.White);
        }

        [Theory]
        [InlineData("font-truetype.pdf", "A")]
        [InlineData("font-cff.pdf", "A")]
        [InlineData("font-type1.pdf", "A")]
        [InlineData("font-type0.pdf", "Z")] // the ToUnicode map, not the glyph, decides the text
        public void ExtractText_UsesEncodingAndToUnicode(string fixture, string expected) =>
            Text(fixture).Trim().Should().Be(expected);

        [Theory]
        [InlineData(0)] // ASCII85 + Flate
        [InlineData(1)] // ASCIIHex
        [InlineData(2)] // RunLength
        [InlineData(3)] // LZW
        public void ContentStreamFilters_AreDecoded(int page)
        {
            using var bmp = Render("filters.pdf", page);
            ShouldBeNear(bmp.GetPixel(50, 50), SKColors.Red, 0);
        }

        [Fact]
        public void ObjectStreamsAndXrefStreams_AreRead()
        {
            var reader = PdfReader.Open(Fixture("object-streams.pdf"));
            reader.WasRepaired.Should().BeFalse("the xref stream (with a PNG predictor) should be read as written");
            reader.Pages.Should().HaveCount(1);

            using var bmp = Render("object-streams.pdf");
            ShouldBeNear(bmp.GetPixel(50, 50), SKColors.Blue, 0);
        }

        [Fact]
        public void BrokenXref_IsRepairedByScanning()
        {
            var reader = PdfReader.Open(Fixture("broken-xref.pdf"));
            reader.WasRepaired.Should().BeTrue();

            using var bmp = Render("broken-xref.pdf");
            ShouldBeNear(bmp.GetPixel(50, 50), new SKColor(0, 255, 0), 0);
        }

        [Theory]
        [InlineData("encrypted-rc4-40.pdf")]
        [InlineData("encrypted-rc4-128.pdf")]
        [InlineData("encrypted-aes-128.pdf")]
        [InlineData("encrypted-aes-256-r5.pdf")]
        [InlineData("encrypted-aes-256.pdf")]
        public void Encrypted_OpensWithUserOrOwnerPassword(string fixture)
        {
            Text(fixture, "user").Should().Contain("Secret text");
            Text(fixture, "owner").Should().Contain("Secret text");

            using var bmp = Render(fixture, password: "user");
            ShouldBeNear(bmp.GetPixel(50, 150), SKColors.Red, 0);
        }

        [Theory]
        [InlineData("encrypted-rc4-40.pdf")]
        [InlineData("encrypted-aes-128.pdf")]
        [InlineData("encrypted-aes-256.pdf")]
        public void Encrypted_WrongOrMissingPassword_ThrowsPdfPasswordException(string fixture)
        {
            Action wrong = () => PdfFile.Load(Fixture(fixture), new PdfLoadOptions { Password = "nope" });
            Action missing = () => PdfFile.Load(Fixture(fixture));
            wrong.Should().Throw<PdfPasswordException>();
            missing.Should().Throw<PdfPasswordException>();
        }

        [Fact]
        public void Encrypted_WithEmptyUserPassword_OpensWithoutOne() =>
            Text("encrypted-no-user-password.pdf").Should().Contain("Secret text");

        [Fact]
        public void AxialShading_InterpolatesBetweenColours()
        {
            using var bmp = Render("shading-axial.pdf");
            ShouldBeNear(bmp.GetPixel(2, 100), SKColors.Red, 10);
            ShouldBeNear(bmp.GetPixel(197, 100), SKColors.Blue, 10);
            ShouldBeNear(bmp.GetPixel(100, 100), new SKColor(128, 0, 128), 15);
        }

        [Fact]
        public void IndexedImage_IsLookedUpInPalette()
        {
            using var bmp = Render("image-indexed.pdf");
            ShouldBeNear(bmp.GetPixel(10, 100), new SKColor(0, 255, 0), 0);
            ShouldBeNear(bmp.GetPixel(190, 100), new SKColor(255, 255, 0), 0);
        }

        [Fact]
        public void JpegImage_IsDecodedAndPlaced()
        {
            using var bmp = Render("image-jpeg.pdf");
            ShouldBeNear(bmp.GetPixel(40, 100), SKColors.Blue, 20);
            ShouldBeNear(bmp.GetPixel(160, 100), SKColors.White, 20);
            bmp.GetPixel(40, 20).Should().Be(SKColors.White, "the image only covers the middle band of the page");
        }

        [Fact]
        public void RotatedPage_IsRenderedUpright()
        {
            using (var doc = PdfFile.Load(Fixture("rotated.pdf")))
            {
                doc.GetPage(0).Size.Width.Should().Be(100);
                doc.GetPage(0).Size.Height.Should().Be(200);
            }

            // Rotate 90 turns the page clockwise, so the left end of the MediaBox ends up on top.
            using var bmp = Render("rotated.pdf");
            bmp.Width.Should().Be(100);
            bmp.Height.Should().Be(200);
            ShouldBeNear(bmp.GetPixel(50, 25), SKColors.Red, 0);
            bmp.GetPixel(50, 150).Should().Be(SKColors.White);
        }

        [Fact]
        public void Annotation_IsDrawnFromItsAppearanceStream()
        {
            using var bmp = Render("annotation.pdf");
            ShouldBeNear(bmp.GetPixel(100, 100), new SKColor(0, 128, 0), 2);
            bmp.GetPixel(20, 20).Should().Be(SKColors.White);
        }

        [Fact]
        public void TransparencyGroup_IsCompositedWithTheOuterAlpha()
        {
            // The group paints black at alpha 1 internally but is itself painted at alpha 0.5.
            using var bmp = Render("transparency-group.pdf");
            ShouldBeNear(bmp.GetPixel(100, 100), new SKColor(128, 128, 128), 3);
        }

        [Fact]
        public void TilingPattern_RepeatsItsCell()
        {
            using var bmp = Render("pattern-tiling.pdf");
            foreach (var cell in new[] { 0, 20, 100, 180 })
            {
                ShouldBeNear(bmp.GetPixel(cell + 5, 199 - 5 - cell), SKColors.Black, 10);
                ShouldBeNear(bmp.GetPixel(cell + 15, 199 - 15 - cell), SKColors.White, 10);
            }
        }

        [Fact]
        public void LibreOfficeExport_RendersAndExtractsText()
        {
            var text = Text("libreoffice.pdf");
            text.Should().Contain("LibreOffice Export");
            text.Should().Contain("Plain paragraph with bold, italic and red text.");
            text.Should().Contain("A1 B1");

            // The 0.25pt grey table rules must stay visible: thin strokes are widened to 1px.
            using var bmp = Render("libreoffice.pdf");
            var rule = bmp.GetPixel(56, 140);
            rule.Red.Should().BeLessThan(200);
        }

        [Fact]
        public void ChromiumExport_RendersAndExtractsText()
        {
            var text = Text("chromium.pdf");
            text.Should().Contain("Chromium print");
            text.Should().Contain("Half transparent");

            using var bmp = Render("chromium.pdf");
            var gradientStart = bmp.GetPixel(12, 60);
            gradientStart.Red.Should().BeGreaterThan(200);
            gradientStart.Blue.Should().BeLessThan(60);
            var gradientEnd = bmp.GetPixel(225, 60);
            gradientEnd.Blue.Should().BeGreaterThan(200);
            gradientEnd.Red.Should().BeLessThan(60);
        }
    }
}

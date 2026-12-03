using System;
using System.Linq;
using FluentAssertions;
using FreePdf.Layout;
using FreePdf.Layout.Fonts;
using FreePdf.Parsing;
using FreePdf.Parsing.Fonts;
using FreePdf.Skia;
using SkiaSharp;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>
    /// Generates PDFs with FreePdf.Layout and reads them back with FreePdf's own reader and
    /// renderer: text, page count, pixels and structure.
    /// </summary>
    public class LayoutTests
    {
        private static readonly DateTimeOffset Fixed = new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

        private static byte[] Pdf(Action<IContainer> content, PageSize? size = null, double margin = 20) =>
            Document.Create(d => d.CreationDate(Fixed).Page(p =>
            {
                p.Size(size ?? new PageSize(300, 300)).Margin(margin);
                content(p.Content());
            })).GeneratePdf();

        private static string[] PageTexts(byte[] pdf)
        {
            using var doc = PdfFile.Load(pdf);
            return Enumerable.Range(0, doc.PageCount).Select(i => doc.GetPage(i).ExtractText()).ToArray();
        }

        private static SKBitmap Render(byte[] pdf, int page = 0)
        {
            using var doc = PdfFile.Load(pdf);
            return new SkiaPdfRenderer().RenderToBitmap(doc.GetPage(page), new RenderOptions { Dpi = 72 });
        }

        [Fact]
        public void Text_RoundTripsThroughOwnReader()
        {
            var pdf = Pdf(c => c.Text("Hello, World"));
            PageTexts(pdf).Should().Equal("Hello, World");
        }

        [Fact]
        public void UnicodeText_IsEmbeddedWithToUnicode()
        {
            const string text = "Café naïve – “quotes” € Ωμέγα Привет ∑";
            var pdf = Pdf(c => c.Text(text), new PageSize(500, 200));
            PageTexts(pdf)[0].Should().Be(text);
        }

        [Fact]
        public void Fonts_AreEmbeddedAsSubsets()
        {
            var pdf = Pdf(c => c.Text("Subset"));
            pdf.Length.Should().BeLessThan(20_000, "only the used glyphs are embedded, not the 400 KB font");

            var reader = PdfReader.Open(pdf);
            var font = reader.Pages[0].Resources.GetDictionary("Font")!.GetDictionary("F1")!;
            font.GetName("Subtype").Should().Be("Type0");
            font.GetName("BaseFont").Should().MatchRegex("^[A-Z]{6}\\+LiberationSans$");
            var descendant = (PdfDictionary)font.GetArray("DescendantFonts")![0]!;
            descendant.GetDictionary("FontDescriptor")!.Get("FontFile2").Should().BeOfType<PdfStream>();
        }

        [Fact]
        public void Subsetter_KeepsUsedGlyphsAndEmptiesTheRest()
        {
            var font = new TrueTypeFile(BundledFonts.Load("LiberationSans-Regular"));
            var a = font.GlyphId('A');
            var z = font.GlyphId('z');
            var bytes = TrueTypeSubsetter.Subset(font, new[] { a });
            bytes.Length.Should().BeLessThan(font.Data.Length / 4);

            // Read the subset back with the parser's own TrueType reader (the subset has no cmap,
            // as CIDFontType2 fonts do not need one; glyph IDs are unchanged).
            var subset = (FreePdf.Parsing.Fonts.TrueTypeFont)FreePdf.Parsing.Fonts.TrueTypeFont.Load(bytes)!;
            subset.GlyphCount.Should().Be(font.GlyphCount);
            subset.GetGlyph(a)!.IsEmpty.Should().BeFalse();
            (subset.GetGlyph(z)?.IsEmpty ?? true).Should().BeTrue();
        }

        [Fact]
        public void LongText_Wraps()
        {
            var words = string.Join(" ", Enumerable.Repeat("wrapping", 30));
            var text = PageTexts(Pdf(c => c.Text(words)))[0];
            text.Split('\n').Length.Should().BeGreaterThan(3);
            text.Replace("\n", " ").Should().Be(words);
        }

        [Fact]
        public void Column_FlowsOntoFurtherPages_AndCountPagesAgrees()
        {
            var document = Document.Create(d => d.Page(p =>
            {
                p.Size(new PageSize(300, 300)).Margin(20);
                p.Content().Column(col =>
                {
                    for (var i = 0; i < 60; i++)
                    {
                        col.Item().Text($"Line {i}");
                    }
                });
            }));

            var texts = PageTexts(document.GeneratePdf());
            texts.Length.Should().BeGreaterThan(2);
            document.CountPages().Should().Be(texts.Length);
            string.Join("\n", texts).Should().Contain("Line 0").And.Contain("Line 59");
        }

        [Fact]
        public void Table_RepeatsHeaderOnEveryPage()
        {
            var pdf = Pdf(c => c.Table(t =>
            {
                t.ColumnsDefinition(cols => cols.RelativeColumn().ConstantColumn(60));
                t.Header(h =>
                {
                    h.Cell().Text("Name");
                    h.Cell().Text("Value");
                });
                for (var i = 0; i < 50; i++)
                {
                    t.Cell().Text($"Row {i}");
                    t.Cell().Text(i.ToString());
                }
            }));

            var pages = PageTexts(pdf);
            pages.Length.Should().BeGreaterThan(1);
            pages.Should().OnlyContain(text => text.StartsWith("Name Value"));
            string.Join("\n", pages).Should().Contain("Row 49");
        }

        [Fact]
        public void PageNumbers_ShowCurrentAndTotal()
        {
            var pdf = Document.Create(d => d.Page(p =>
            {
                p.Size(new PageSize(200, 200)).Margin(10);
                p.Content().Column(col =>
                {
                    col.Item().Text("one");
                    col.Item().PageBreak();
                    col.Item().Text("two");
                    col.Item().PageBreak();
                    col.Item().Text("three");
                });
                p.Footer().Text(t =>
                {
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" of ");
                    t.TotalPages();
                });
            })).GeneratePdf();

            PageTexts(pdf).Should().Equal("one\nPage 1 of 3", "two\nPage 2 of 3", "three\nPage 3 of 3");
        }

        [Fact]
        public void PageBreak_AtTopOfPage_DoesNotAddBlankPage()
        {
            var pdf = Pdf(c => c.Column(col =>
            {
                col.Item().PageBreak();
                col.Item().Text("first page");
            }));

            PageTexts(pdf).Should().Equal("first page");
        }

        [Fact]
        public void KeepTogether_MovesBlockToNextPage()
        {
            var pdf = Pdf(c => c.Column(col =>
            {
                col.Item().Height(230);
                col.Item().KeepTogether().Column(block =>
                {
                    block.Item().Text("A1");
                    block.Item().Text("A2");
                    block.Item().Text("A3");
                    block.Item().Text("A4");
                });
            }));

            PageTexts(pdf).Should().Equal(string.Empty, "A1\nA2\nA3\nA4");
        }

        [Fact]
        public void BackgroundAndBorder_AreDrawnWhereExpected()
        {
            var pdf = Pdf(c => c.Width(100).Height(100).Border(4, "#0000FF").Background("#FF0000"), margin: 50);
            using var bmp = Render(pdf);
            bmp.GetPixel(100, 100).Should().Be(new SKColor(255, 0, 0));    // inside
            bmp.GetPixel(50, 100).Should().Be(new SKColor(0, 0, 255));     // left border centred on the edge
            bmp.GetPixel(20, 20).Should().Be(SKColors.White);              // outside
        }

        [Fact]
        public void AlignRight_PutsContentAgainstRightEdge()
        {
            var pdf = Pdf(c => c.AlignRight().Width(40).Height(40).Background("#000000"));
            using var bmp = Render(pdf);
            bmp.GetPixel(260, 40).Should().Be(SKColors.Black);
            bmp.GetPixel(40, 40).Should().Be(SKColors.White);
        }

        [Fact]
        public void Images_PngWithAlphaAndJpeg_AreEmbedded()
        {
            byte[] Encode(SKEncodedImageFormat format, SKColor color)
            {
                using var bitmap = new SKBitmap(20, 20, SKColorType.Rgba8888, SKAlphaType.Unpremul);
                bitmap.Erase(SKColors.Transparent);
                using (var canvas = new SKCanvas(bitmap))
                using (var paint = new SKPaint { Color = color })
                {
                    canvas.DrawRect(0, 0, 10, 20, paint); // left half opaque, right half transparent
                }

                using var data = SKImage.FromBitmap(bitmap).Encode(format, 95);
                return data.ToArray();
            }

            var png = Encode(SKEncodedImageFormat.Png, new SKColor(0, 160, 0));
            var jpeg = Encode(SKEncodedImageFormat.Jpeg, new SKColor(0, 0, 200));
            var pdf = Pdf(c => c.Row(r =>
            {
                r.ConstantItem(100).Image(png);
                r.ConstantItem(100).Image(jpeg);
            }), margin: 0);

            using var bmp = Render(pdf);
            bmp.GetPixel(25, 50).Green.Should().BeGreaterThan(130, "the opaque half of the PNG");
            bmp.GetPixel(75, 50).Should().Be(SKColors.White, "the transparent half of the PNG shows the page");
            bmp.GetPixel(125, 50).Blue.Should().BeGreaterThan(150, "the JPEG");
        }

        [Fact]
        public void Hyperlink_AddsUriAnnotation()
        {
            var pdf = Pdf(c => c.Hyperlink("https://example.com/x").Text("link"));
            var annots = PdfReader.Open(pdf).Pages[0].GetAnnotations();
            annots.Should().ContainSingle();
            ((PdfString)annots[0].GetDictionary("A")!.Get("URI")!).ToText().Should().Be("https://example.com/x");
        }

        [Fact]
        public void Metadata_IsWritten()
        {
            var pdf = Document.Create(d => d.Title("Report – Q4").Author("Ana").Page(p => p.Content().Text("x"))).GeneratePdf();
            using var doc = PdfFile.Load(pdf);
            doc.Metadata.Title.Should().Be("Report – Q4");
            doc.Metadata.Author.Should().Be("Ana");
            doc.Metadata.Producer.Should().StartWith("FreePdf");
        }

        [Fact]
        public void SameInputAndCreationDate_GivesIdenticalBytes() =>
            Pdf(c => c.Text("same")).Should().Equal(Pdf(c => c.Text("same")));

        [Fact]
        public void ContentTallerThanPage_ThrowsDocumentLayoutException()
        {
            Action act = () => Pdf(c => c.Height(1000).Background("#000000"));
            act.Should().Throw<DocumentLayoutException>();
        }

        [Fact]
        public void FillingAContainerTwice_Throws()
        {
            Action act = () => Pdf(c =>
            {
                c.Text("one");
                c.Text("two");
            });
            act.Should().Throw<InvalidOperationException>().WithMessage("*already has content*");
        }

        [Fact]
        public void UnknownFontFamily_ThrowsWithTheKnownFamilies()
        {
            Action act = () => Pdf(c => c.Text("x").FontFamily("No Such Font"));
            act.Should().Throw<InvalidOperationException>().WithMessage("*Liberation Sans*");
        }

        [Fact]
        public void RegisteredFont_CanBeUsed()
        {
            var family = FontManager.Register("Test Registered Serif", BundledFonts.Load("LiberationSerif-Regular"));
            var pdf = Pdf(c => c.Text("registered").FontFamily(family));
            PageTexts(pdf)[0].Should().Be("registered");
            var font = PdfReader.Open(pdf).Pages[0].Resources.GetDictionary("Font")!.GetDictionary("F1")!;
            font.GetName("BaseFont").Should().EndWith("+LiberationSerif");
        }

        [Fact]
        public void RegisteringNonFontData_ThrowsFormatException()
        {
            Action act = () => FontManager.Register(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 });
            act.Should().Throw<FormatException>();
        }

        [Fact]
        public void Kerning_IsApplied()
        {
            var font = new TrueTypeFile(BundledFonts.Load("LiberationSans-Regular"));
            font.Kerning(font.GlyphId('A'), font.GlyphId('V')).Should().BeNegative();
        }

        [Fact]
        public void HexColours_Parse()
        {
            PdfColor.FromHex("#1E88E5").Should().Be(new PdfColor(0x1E, 0x88, 0xE5));
            PdfColor.FromHex("f00").Should().Be(new PdfColor(255, 0, 0));
            PdfColor.FromHex("#11223344").Should().Be(new PdfColor(0x11, 0x22, 0x33, 0x44));
            Action bad = () => PdfColor.FromHex("#12345");
            bad.Should().Throw<FormatException>();
        }
    }
}

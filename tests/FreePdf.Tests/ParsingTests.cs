using System;
using System.Text;
using FluentAssertions;
using FreePdf.Parsing;
using FreePdf.Parsing.Content;
using FreePdf.Parsing.Fonts;
using FreePdf.Parsing.Graphics;
using FreePdf.Parsing.IO;
using Xunit;

namespace FreePdf.Tests
{
    public class ParsingTests
    {
        private static PdfObject? Parse(string text) =>
            new ObjectParser(new Lexer(Encoding.ASCII.GetBytes(text)), null).Parse();

        [Fact]
        public void Parser_ReadsNestedObjects()
        {
            var dict = Parse("<< /Type /Page /Count 3 /Scale -1.5 /Flag true /Kids [1 0 R (a\\(b\\)) <48 49>] /Nothing null >>")
                .Should().BeOfType<PdfDictionary>().Subject;

            dict.GetName("Type").Should().Be("Page");
            ((PdfNumber)dict.Get("Count")!).Value.Should().Be(3);
            ((PdfNumber)dict.Get("Scale")!).Value.Should().Be(-1.5);
            dict.Get("Flag").Should().BeOfType<PdfBoolean>();

            var kids = (PdfArray)dict.Get("Kids")!;
            kids.Count.Should().Be(3);
            ((PdfString)kids[1]!).ToText().Should().Be("a(b)");
            ((PdfString)kids[2]!).ToText().Should().Be("HI");
        }

        [Theory]
        [InlineData("/A#20B", "A B")]          // #xx escapes in names
        [InlineData("/Name", "Name")]
        public void Parser_DecodesNames(string text, string expected) =>
            Parse(text).Should().BeOfType<PdfName>().Which.Value.Should().Be(expected);

        [Theory]
        [InlineData("(line\\nbreak)", "line\nbreak")]
        [InlineData("(\\101\\102)", "AB")]          // octal escapes
        [InlineData("(nested (parens) ok)", "nested (parens) ok")]
        [InlineData("<FEFF00410042>", "AB")]       // UTF-16BE with BOM
        [InlineData("<414>", "A@")]                // odd hex digit count pads with 0
        public void Parser_DecodesStrings(string text, string expected) =>
            Parse(text).Should().BeOfType<PdfString>().Which.ToText().Should().Be(expected);

        [Fact]
        public void Parser_SurvivesMalformedInput()
        {
            foreach (var junk in new[] { "<<", "[1 2", "(unterminated", "<< /A >>", ">>>>", "<zz>", "1 0" })
            {
                Action act = () => Parse(junk);
                act.Should().NotThrow<StackOverflowException>();
            }
        }

        [Fact]
        public void ExponentialFunction_Interpolates()
        {
            var dict = (PdfDictionary)Parse("<< /FunctionType 2 /Domain [0 1] /C0 [0 0] /C1 [1 10] /N 1 >>")!;
            var f = PdfFunction.Create(dict)!;
            f.Evaluate(0.5).Should().Equal(0.5, 5);
            f.Evaluate(2).Should().Equal(1, 10); // input is clipped to the domain
        }

        [Fact]
        public void PostScriptCalculatorFunction_Runs()
        {
            var dict = (PdfDictionary)Parse("<< /FunctionType 4 /Domain [0 1 0 1] /Range [0 10] >>")!;
            var program = "{ 2 copy gt { exch pop } { pop } ifelse 10 mul }"; // 10 * min(a, b)
            var f = PdfFunction.Create(new PdfStream(dict, Encoding.ASCII.GetBytes(program)))!;
            f.Evaluate(0.3, 0.7)[0].Should().BeApproximately(3, 1e-9);
            f.Evaluate(0.9, 0.2)[0].Should().BeApproximately(2, 1e-9);
        }

        [Fact]
        public void StitchingFunction_PicksTheRightSubFunction()
        {
            var dict = (PdfDictionary)Parse(
                "<< /FunctionType 3 /Domain [0 1] /Bounds [0.5] /Encode [0 1 0 1] /Functions [" +
                "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >> " +
                "<< /FunctionType 2 /Domain [0 1] /C0 [10] /C1 [20] /N 1 >> ] >>")!;
            var f = PdfFunction.Create(dict)!;
            f.Evaluate(0.25)[0].Should().BeApproximately(0.5, 1e-9);
            f.Evaluate(0.75)[0].Should().BeApproximately(15, 1e-9);
        }

        [Fact]
        public void CMap_MapsCodesToCidsAndUnicode()
        {
            var cmap = CMap.Parse(Encoding.ASCII.GetBytes(
                "begincmap 1 begincodespacerange <00> <7F> endcodespacerange " +
                "1 begincodespacerange <8000> <FFFF> endcodespacerange " +
                "1 begincidrange <8000> <80FF> 100 endcidrange " +
                "2 beginbfrange <41> <43> <0061> <44> <45> [<0078> <D83DDE00>] endbfrange endcmap"));

            var bytes = new byte[] { 0x41, 0x80, 0x05 };
            cmap.NextCode(bytes, 0, out var c1).Should().Be(1);
            cmap.ToUnicode(c1, 1).Should().Be("a");
            cmap.NextCode(bytes, 1, out var c2).Should().Be(2);
            cmap.ToCid(c2, 2).Should().Be(105);

            cmap.ToUnicode(0x43, 1).Should().Be("c");
            cmap.ToUnicode(0x44, 1).Should().Be("x");
            cmap.ToUnicode(0x45, 1).Should().Be("\U0001F600"); // surrogate pair in a bfrange array
        }

        [Fact]
        public void TextExtractor_SeparatesLinesAndWords()
        {
            var pdf = new TestPdf().AddPage(300, 200,
                "BT /F1 12 Tf 10 150 Td (First) Tj 40 0 Td (line) Tj 0 -20 Td (Second line) Tj ET").Build();
            using var doc = PdfFile.Load(pdf);
            doc.GetPage(0).ExtractText().Should().Be("First line\nSecond line");
        }

        [Fact]
        public void TextExtractor_KeepsRotatedWordsTogether()
        {
            var pdf = new TestPdf().AddPage(300, 300,
                "BT /F1 18 Tf 0.7 0.7 -0.7 0.7 100 100 Tm (Rotated) Tj ET").Build();
            using var doc = PdfFile.Load(pdf);
            doc.GetPage(0).ExtractText().Trim().Should().Be("Rotated");
        }

        [Fact]
        public void TextExtractor_TjKerningDoesNotSplitWords_ButLargeGapsAddSpaces()
        {
            var pdf = new TestPdf().AddPage(300, 200,
                "BT /F1 12 Tf 10 100 Td [(Ke) 20 (rning) -800 (gap)] TJ ET").Build();
            using var doc = PdfFile.Load(pdf);
            doc.GetPage(0).ExtractText().Trim().Should().Be("Kerning gap");
        }

        [Fact]
        public void ContentParser_ToleratesUnbalancedAndUnknownOperators()
        {
            // Unknown operators, a stray Q and an unclosed q must not stop the red square drawing.
            var pdf = new TestPdf().AddPage(100, 100, "Q foo 1 2 bar q 1 0 0 rg 0 0 100 100 re f").Build();
            using var doc = PdfFile.Load(pdf);
            using var bmp = new FreePdf.Skia.SkiaPdfRenderer().RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = 72 });
            bmp.GetPixel(50, 50).Should().Be(SkiaSharp.SKColors.Red);
        }
    }
}

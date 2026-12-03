using System;
using FluentAssertions;
using FreePdf.Skia;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>
    /// Corrupts real files at random (with a fixed seed, so failures reproduce) and checks that
    /// loading, text extraction and rendering either work or fail with the library's own
    /// exceptions: never a crash, a hang or a framework exception leaking out.
    /// </summary>
    public class RobustnessTests
    {
        [Theory]
        [InlineData("libreoffice.pdf")]
        [InlineData("chromium.pdf")]
        [InlineData("font-cff.pdf")]
        [InlineData("font-type1.pdf")]
        [InlineData("font-type0.pdf")]
        [InlineData("object-streams.pdf")]
        [InlineData("encrypted-aes-128.pdf")]
        [InlineData("pattern-tiling.pdf")]
        public void CorruptedFiles_FailCleanly(string fixture)
        {
            var original = FixtureTests.Fixture(fixture);
            var seed = 12345;
            foreach (var c in fixture)
            {
                seed = (seed * 31) + c;
            }

            var random = new Random(seed);
            var renderer = new SkiaPdfRenderer();

            for (var round = 0; round < 60; round++)
            {
                var data = (byte[])original.Clone();
                var edits = 1 + random.Next(8);
                for (var i = 0; i < edits; i++)
                {
                    var at = random.Next(data.Length);
                    switch (random.Next(3))
                    {
                        case 0: data[at] = (byte)random.Next(256); break;
                        case 1: data[at] = (byte)"0123456789<>[]()/ RnobjstreamR"[random.Next(30)]; break;
                        default: Array.Resize(ref data, Math.Max(1, at)); break;
                    }
                }

                try
                {
                    using var doc = PdfFile.Load(data, new PdfLoadOptions { Password = "user" });
                    for (var p = 0; p < Math.Min(doc.PageCount, 2); p++)
                    {
                        doc.GetPage(p).ExtractText();
                        using var bmp = renderer.RenderToBitmap(doc.GetPage(p), new RenderOptions { Dpi = 36 });
                    }
                }
                catch (PdfFormatException)
                {
                    // Includes PdfPasswordException.
                }
                catch (Exception ex)
                {
                    ex.Should().BeNull($"round {round} of {fixture} threw {ex.GetType().Name}: {ex.Message}");
                }
            }
        }
    }
}

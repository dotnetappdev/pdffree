using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using FreePdf.Skia;
using Xunit;

namespace FreePdf.Tests
{
    public class EngineTests
    {
        [Fact]
        public void Load_ValidPdf_ReportsPageCount()
        {
            using var doc = PdfFile.Load(TestPdf.ThreePages());
            doc.PageCount.Should().Be(3);
        }

        [Fact]
        public void Load_FromStream_Works()
        {
            using var doc = PdfFile.Load(TestPdf.AsStream(TestPdf.HelloWorld()));
            doc.PageCount.Should().Be(1);
        }

        [Fact]
        public void Pages_ReportTheirSizeInPoints()
        {
            var bytes = new TestPdf().AddTextPage("a", 612, 792).AddTextPage("b", 200, 100).Build();
            using var doc = PdfFile.Load(bytes);
            doc.GetPage(0).Size.Should().Be(new PdfSize(612, 792));
            doc.GetPage(1).Size.Should().Be(new PdfSize(200, 100));
        }

        [Fact]
        public void ExtractText_ReturnsPageText()
        {
            using var doc = PdfFile.Load(TestPdf.ThreePages());
            doc.GetPage(0).ExtractText().Should().Contain("Page 1");
            doc.GetPage(2).ExtractText().Should().Contain("Page 3");
        }

        [Fact]
        public void ExtractText_EmptyPage_ReturnsEmpty()
        {
            using var doc = PdfFile.Load(new TestPdf().AddPage(100, 100, "").Build());
            doc.GetPage(0).ExtractText().Should().BeEmpty();
        }

        [Fact]
        public void Metadata_IsRead()
        {
            using var doc = PdfFile.Load(TestPdf.ThreePages());
            doc.Metadata.Title.Should().Be("Three Pages");
            doc.Metadata.Author.Should().Be("FreePdf Tests");
            doc.Metadata.Subject.Should().BeEmpty();
        }

        [Fact]
        public void Load_NotAPdf_ThrowsPdfFormatException()
        {
            Action act = () => PdfFile.Load(Encoding.ASCII.GetBytes("hello, this is definitely not a PDF file"));
            act.Should().Throw<PdfFormatException>();
        }

        [Fact]
        public void Load_RandomBytes_ThrowsPdfFormatException()
        {
            var random = new Random(1234);
            var bytes = new byte[4096];
            random.NextBytes(bytes);
            Action act = () => PdfFile.Load(bytes);
            act.Should().Throw<PdfFormatException>();
        }

        [Fact]
        public void Load_TruncatedPdf_DoesNotCrash()
        {
            // The reader repairs truncated files where it can; either outcome is fine as long as it is not a crash.
            var full = TestPdf.ThreePages();
            for (var length = 16; length < full.Length; length += full.Length / 10)
            {
                try
                {
                    using var doc = PdfFile.Load(full.Take(length).ToArray());
                    for (var i = 0; i < doc.PageCount; i++)
                    {
                        doc.GetPage(i).ExtractText();
                    }
                }
                catch (PdfFormatException)
                {
                }
            }
        }

        [Fact]
        public void Engine_HasName_AndSharedInstance()
        {
            FreePdfEngine.Shared.Name.Should().Be("FreePdf");
            FreePdfEngine.Shared.Should().BeSameAs(FreePdfEngine.Shared);
        }

        [Fact]
        public void ManyDocuments_CanBeUsedInParallel()
        {
            var bytes = TestPdf.ThreePages();
            Parallel.For(0, 16, _ =>
            {
                using var doc = PdfFile.Load(bytes);
                for (var i = 0; i < doc.PageCount; i++)
                {
                    doc.GetPage(i).ExtractText().Should().Contain($"Page {i + 1}");
                }
            });
        }
    }
}

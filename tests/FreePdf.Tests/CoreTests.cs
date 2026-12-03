using System;
using System.IO;
using System.Threading.Tasks;
using FluentAssertions;
using FreePdf.Engine;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>Tests for FreePdf.Core that use a fake engine, so they run without native code.</summary>
    public class CoreTests
    {
        [Theory]
        [InlineData(72, 595, 842)]
        [InlineData(144, 1190, 1684)]
        [InlineData(96, 793, 1123)]
        public void PdfSize_ToPixels_ScalesByDpi(double dpi, int expectedW, int expectedH)
        {
            new PdfSize(595, 842).ToPixels(dpi, out var w, out var h);
            w.Should().Be(expectedW);
            h.Should().Be(expectedH);
        }

        [Fact]
        public void PdfSize_ToPixels_NeverReturnsZero()
        {
            new PdfSize(0.1, 0.1).ToPixels(1, out var w, out var h);
            w.Should().Be(1);
            h.Should().Be(1);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        [InlineData(double.NaN)]
        public void PdfSize_ToPixels_RejectsBadDpi(double dpi)
        {
            Action act = () => new PdfSize(10, 10).ToPixels(dpi, out _, out _);
            act.Should().Throw<ArgumentOutOfRangeException>();
        }

        [Fact]
        public void PdfColor_PacksArgb()
        {
            new PdfColor(0x11, 0x22, 0x33, 0x44).ToArgb().Should().Be(0x44112233u);
            PdfColor.White.ToArgb().Should().Be(0xFFFFFFFFu);
            PdfColor.Transparent.Alpha.Should().Be(0);
        }

        [Fact]
        public void RenderOptions_HasSensibleDefaults()
        {
            var o = new RenderOptions();
            o.Dpi.Should().Be(96);
            o.Format.Should().Be(ImageFormat.Png);
            o.Quality.Should().Be(90);
            o.Background.Should().Be(PdfColor.White);
            o.RenderAnnotations.Should().BeTrue();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2401)]
        public void RenderOptions_RejectsBadDpi(double dpi)
        {
            Action act = () => new RenderOptions { Dpi = dpi };
            act.Should().Throw<ArgumentOutOfRangeException>();
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(101)]
        public void RenderOptions_RejectsBadQuality(int quality)
        {
            Action act = () => new RenderOptions { Quality = quality };
            act.Should().Throw<ArgumentOutOfRangeException>();
        }

        [Fact]
        public void RenderOptions_CloneIsIndependent()
        {
            var a = new RenderOptions { Dpi = 200 };
            var b = a.Clone();
            b.Dpi = 50;
            a.Dpi.Should().Be(200);
        }

        [Fact]
        public void PixelBuffer_ValidatesArguments()
        {
            Action nullPtr = () => new PixelBuffer(IntPtr.Zero, 1, 1, 4);
            Action badStride = () => new PixelBuffer(new IntPtr(1), 10, 1, 39);
            nullPtr.Should().Throw<ArgumentException>();
            badStride.Should().Throw<ArgumentOutOfRangeException>();
        }

        [Fact]
        public void Load_NullArguments_Throw()
        {
            Action noData = () => PdfDocument.Load((byte[])null!, new FakeEngine());
            Action noStream = () => PdfDocument.Load((Stream)null!, new FakeEngine());
            Action noEngine = () => PdfDocument.Load(new byte[16], null!);
            noData.Should().Throw<ArgumentNullException>();
            noStream.Should().Throw<ArgumentNullException>();
            noEngine.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public void Load_TooShort_ThrowsPdfFormatException()
        {
            Action act = () => PdfDocument.Load(new byte[3], new FakeEngine());
            act.Should().Throw<PdfFormatException>();
        }

        [Fact]
        public void Load_OverSizeLimit_ThrowsPdfFormatException()
        {
            Action act = () => PdfDocument.Load(new MemoryStream(new byte[1000]), new FakeEngine(), new PdfLoadOptions { MaxInputBytes = 100 });
            act.Should().Throw<PdfFormatException>().WithMessage("*limit*");
        }

        [Fact]
        public void Load_PassesPasswordToEngine()
        {
            var engine = new FakeEngine();
            using var doc = PdfDocument.Load(new byte[16], engine, new PdfLoadOptions { Password = "secret" });
            engine.LastPassword.Should().Be("secret");
        }

        [Fact]
        public async Task LoadAsync_ReadsWholeStream()
        {
            var engine = new FakeEngine();
            var data = new byte[200_000];
            data[199_999] = 42;
            using var doc = await PdfDocument.LoadAsync(new MemoryStream(data), engine);
            engine.LastData!.Length.Should().Be(200_000);
            engine.LastData[199_999].Should().Be(42);
        }

        [Fact]
        public async Task LoadAsync_HonoursCancellation()
        {
            using var cts = new System.Threading.CancellationTokenSource();
            cts.Cancel();
            Func<Task> act = () => PdfDocument.LoadAsync(new MemoryStream(new byte[100]), new FakeEngine(), null, cts.Token);
            await act.Should().ThrowAsync<OperationCanceledException>();
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(3)]
        public void GetPage_OutOfRange_Throws(int index)
        {
            using var doc = PdfDocument.Load(new byte[16], new FakeEngine(pages: 3));
            Action act = () => doc.GetPage(index);
            act.Should().Throw<ArgumentOutOfRangeException>();
        }

        [Fact]
        public void GetPage_ReturnsSameInstanceAndEngineValues()
        {
            using var doc = PdfDocument.Load(new byte[16], new FakeEngine(pages: 2));
            var page = doc.GetPage(1);
            doc.GetPage(1).Should().BeSameAs(page);
            page.Index.Should().Be(1);
            page.Size.Should().Be(new PdfSize(100, 200));
            page.ExtractText().Should().Be("text 1");
            page.Document.Should().BeSameAs(doc);
        }

        [Fact]
        public void Dispose_DisposesEngineDocument_AndBlocksFurtherUse()
        {
            var engine = new FakeEngine(pages: 1);
            var doc = PdfDocument.Load(new byte[16], engine);
            var page = doc.GetPage(0);
            doc.Dispose();
            doc.Dispose(); // idempotent

            engine.LastDocument!.Disposed.Should().Be(1);
            Action text = () => page.ExtractText();
            Action meta = () => _ = doc.Metadata;
            text.Should().Throw<ObjectDisposedException>();
            meta.Should().Throw<ObjectDisposedException>();
        }

        private sealed class FakeEngine : IPdfEngine
        {
            private readonly int _pages;

            public FakeEngine(int pages = 1) => _pages = pages;

            public string Name => "Fake";

            public string? LastPassword { get; private set; }

            public byte[]? LastData { get; private set; }

            public FakeDocument? LastDocument { get; private set; }

            public IPdfEngineDocument Open(byte[] data, string? password)
            {
                LastData = data;
                LastPassword = password;
                return LastDocument = new FakeDocument(_pages);
            }
        }

        private sealed class FakeDocument : IPdfEngineDocument
        {
            public FakeDocument(int pages) => PageCount = pages;

            public int PageCount { get; }

            public int Disposed { get; private set; }

            public PdfMetadata GetMetadata() => PdfMetadata.Empty;

            public PdfSize GetPageSize(int pageIndex) => new PdfSize(100, 200);

            public string ExtractText(int pageIndex) => "text " + pageIndex;

            public void RenderPage(int pageIndex, PixelBuffer target, PdfColor background, bool renderAnnotations)
            {
            }

            public void Dispose() => Disposed++;
        }
    }
}

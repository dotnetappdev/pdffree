using System;
using Bunit;
using FluentAssertions;
using FreePdf.Blazor;
using FreePdf.Tests;
using Xunit;

namespace FreePdf.Blazor.Tests
{
    public class PdfViewerTests : TestContext
    {
        public PdfViewerTests()
        {
            Services.AddFreePdfBlazor();
        }

        [Fact]
        public void RendersFirstPageAsPngDataUri()
        {
            var cut = RenderComponent<PdfViewer>(p => p.Add(x => x.Data, TestPdf.ThreePages()));
            WaitForImage(cut);

            var img = cut.Find("img.freepdf-page");
            img.GetAttribute("src").Should().StartWith("data:image/png;base64,");
            img.GetAttribute("alt").Should().Be("Page 1");
            cut.Find(".freepdf-pageinfo").TextContent.Should().Be("Page 1 of 3");
        }

        [Fact]
        public void RaisesOnLoadedWithPageCount()
        {
            var loaded = -1;
            RenderComponent<PdfViewer>(p => p
                .Add(x => x.Data, TestPdf.ThreePages())
                .Add(x => x.OnLoaded, n => loaded = n));
            loaded.Should().Be(3);
        }

        [Fact]
        public void NextAndPrevious_ChangePage_AndRaisePageIndexChanged()
        {
            var reported = -1;
            var cut = RenderComponent<PdfViewer>(p => p
                .Add(x => x.Data, TestPdf.ThreePages())
                .Add(x => x.PageIndexChanged, i => reported = i));

            var firstSrc = WaitForImage(cut);
            cut.Find("button.freepdf-prev").HasAttribute("disabled").Should().BeTrue();

            cut.Find("button.freepdf-next").Click();
            cut.WaitForAssertion(() => reported.Should().Be(1));
            cut.Find(".freepdf-pageinfo").TextContent.Should().Be("Page 2 of 3");
            cut.Find("img.freepdf-page").GetAttribute("src").Should().NotBe(firstSrc);

            cut.Find("button.freepdf-next").Click();
            cut.WaitForAssertion(() => cut.Find("button.freepdf-next").HasAttribute("disabled").Should().BeTrue());

            cut.Find("button.freepdf-prev").Click();
            cut.WaitForAssertion(() => reported.Should().Be(1));
            cut.Find(".freepdf-pageinfo").TextContent.Should().Be("Page 2 of 3");
        }

        [Fact]
        public void PageIndexParameter_IsClampedToDocument()
        {
            var cut = RenderComponent<PdfViewer>(p => p
                .Add(x => x.Data, TestPdf.ThreePages())
                .Add(x => x.PageIndex, 99));
            cut.Find(".freepdf-pageinfo").TextContent.Should().Be("Page 3 of 3");
        }

        [Fact]
        public void Zoom_ChangesRenderedImage()
        {
            double? zoom = null;
            var cut = RenderComponent<PdfViewer>(p => p
                .Add(x => x.Data, TestPdf.HelloWorld())
                .Add(x => x.ZoomChanged, z => zoom = z));
            var before = WaitForImage(cut);

            cut.Find("button.freepdf-zoomin").Click();

            cut.WaitForAssertion(() => zoom.Should().BeApproximately(1.25, 0.0001));
            cut.Find(".freepdf-zoom").TextContent.Should().Be("125%");
            cut.Find("img.freepdf-page").GetAttribute("src")!.Length.Should().BeGreaterThan(before.Length);
        }

        [Fact]
        public void HidesToolbar_WhenAsked()
        {
            var cut = RenderComponent<PdfViewer>(p => p
                .Add(x => x.Data, TestPdf.HelloWorld())
                .Add(x => x.ShowToolbar, false));
            WaitForImage(cut);
            cut.FindAll(".freepdf-toolbar").Should().BeEmpty();
            cut.FindAll("img.freepdf-page").Should().HaveCount(1);
        }

        [Fact]
        public void InvalidPdf_ShowsError_AndRaisesOnError()
        {
            Exception? error = null;
            var cut = RenderComponent<PdfViewer>(p => p
                .Add(x => x.Data, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 })
                .Add(x => x.OnError, e => error = e));

            error.Should().BeOfType<PdfFormatException>();
            cut.Find(".freepdf-error").TextContent.Should().NotBeEmpty();
            cut.FindAll("img").Should().BeEmpty();
        }

        [Fact]
        public void ShowsLoadingPlaceholder_NotAnEmptyImg_BeforeFirstRender()
        {
            var cut = RenderComponent<PdfViewer>(p => p.Add(x => x.Data, TestPdf.ThreePages()));
            cut.FindAll("img:not([src])").Should().BeEmpty();
            WaitForImage(cut);
            cut.FindAll(".freepdf-loading").Should().BeEmpty();
        }

        [Fact]
        public void NoData_RendersEmptyViewer()
        {
            var cut = RenderComponent<PdfViewer>();
            cut.FindAll("img").Should().BeEmpty();
            cut.Instance.PageCount.Should().Be(0);
        }

        [Fact]
        public void ChangingData_LoadsNewDocument()
        {
            var cut = RenderComponent<PdfViewer>(p => p.Add(x => x.Data, TestPdf.ThreePages()));
            cut.SetParametersAndRender(p => p.Add(x => x.Data, TestPdf.HelloWorld()));
            cut.Instance.PageCount.Should().Be(1);
            cut.Find(".freepdf-pageinfo").TextContent.Should().Be("Page 1 of 1");
        }

        /// <summary>Pages render off the UI thread, so wait for the image before asserting on it.</summary>
        private static string WaitForImage(IRenderedComponent<PdfViewer> cut)
        {
            cut.WaitForAssertion(() => cut.Find("img.freepdf-page").GetAttribute("src").Should().StartWith("data:image/png;base64,"), TimeSpan.FromSeconds(10));
            return cut.Find("img.freepdf-page").GetAttribute("src")!;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FreePdf.Blazor;
using FreePdf.Tests;
using Microsoft.AspNetCore.Components;
using NUnit.Framework;

namespace FreePdf.Blazor.Tests
{
    [TestFixture]
    public class PdfViewerTests
    {
        private static Task<TestRenderer<PdfViewer>> RenderAsync(IDictionary<string, object?>? parameters = null) =>
            TestRenderer<PdfViewer>.RenderAsync(services => services.AddFreePdfBlazor(), parameters);

        private static string ImageSrc(TestRenderer<PdfViewer> cut) => cut.Root.Find("img", "freepdf-page").Attribute("src")!;

        private static string PageInfo(TestRenderer<PdfViewer> cut) => cut.Root.Find("span", "freepdf-pageinfo").TextContent;

        [Test]
        public async Task RendersFirstPageAsPngDataUri()
        {
            var cut = await RenderAsync(new Dictionary<string, object?> { ["Data"] = TestPdf.ThreePages() });

            var img = cut.Root.Find("img", "freepdf-page");
            Assert.That(img.Attribute("src"), Does.StartWith("data:image/png;base64,"));
            Assert.That(img.Attribute("alt"), Is.EqualTo("Page 1"));
            Assert.That(PageInfo(cut), Is.EqualTo("Page 1 of 3"));
        }

        [Test]
        public async Task RaisesOnLoadedWithPageCount()
        {
            var loaded = -1;
            await RenderAsync(new Dictionary<string, object?>
            {
                ["Data"] = TestPdf.ThreePages(),
                ["OnLoaded"] = EventCallback.Factory.Create<int>(this, n => loaded = n),
            });

            Assert.That(loaded, Is.EqualTo(3));
        }

        [Test]
        public async Task NextAndPrevious_ChangePage_AndRaisePageIndexChanged()
        {
            var reported = -1;
            var cut = await RenderAsync(new Dictionary<string, object?>
            {
                ["Data"] = TestPdf.ThreePages(),
                ["PageIndexChanged"] = EventCallback.Factory.Create<int>(this, i => reported = i),
            });

            var firstSrc = ImageSrc(cut);
            Assert.That(cut.Root.Find("button", "freepdf-prev").HasAttribute("disabled"), Is.True);

            await cut.ClickAsync(cut.Root.Find("button", "freepdf-next"));
            Assert.That(reported, Is.EqualTo(1));
            Assert.That(PageInfo(cut), Is.EqualTo("Page 2 of 3"));
            Assert.That(ImageSrc(cut), Is.Not.EqualTo(firstSrc));

            await cut.ClickAsync(cut.Root.Find("button", "freepdf-next"));
            Assert.That(cut.Root.Find("button", "freepdf-next").HasAttribute("disabled"), Is.True);

            await cut.ClickAsync(cut.Root.Find("button", "freepdf-prev"));
            Assert.That(reported, Is.EqualTo(1));
            Assert.That(PageInfo(cut), Is.EqualTo("Page 2 of 3"));
        }

        [Test]
        public async Task PageIndexParameter_IsClampedToDocument()
        {
            var cut = await RenderAsync(new Dictionary<string, object?> { ["Data"] = TestPdf.ThreePages(), ["PageIndex"] = 99 });

            Assert.That(PageInfo(cut), Is.EqualTo("Page 3 of 3"));
        }

        [Test]
        public async Task Zoom_ChangesRenderedImage()
        {
            double? zoom = null;
            var cut = await RenderAsync(new Dictionary<string, object?>
            {
                ["Data"] = TestPdf.HelloWorld(),
                ["ZoomChanged"] = EventCallback.Factory.Create<double>(this, z => zoom = z),
            });
            var before = ImageSrc(cut);

            await cut.ClickAsync(cut.Root.Find("button", "freepdf-zoomin"));

            Assert.That(zoom, Is.EqualTo(1.25).Within(0.0001));
            Assert.That(cut.Root.Find("span", "freepdf-zoom").TextContent, Is.EqualTo("125%"));
            Assert.That(ImageSrc(cut).Length, Is.GreaterThan(before.Length));
        }

        [Test]
        public async Task HidesToolbar_WhenAsked()
        {
            var cut = await RenderAsync(new Dictionary<string, object?> { ["Data"] = TestPdf.HelloWorld(), ["ShowToolbar"] = false });

            Assert.That(cut.Root.FindAll(null, "freepdf-toolbar"), Is.Empty);
            Assert.That(cut.Root.FindAll("img", "freepdf-page"), Has.Count.EqualTo(1));
        }

        [Test]
        public async Task InvalidPdf_ShowsError_AndRaisesOnError()
        {
            Exception? error = null;
            var cut = await RenderAsync(new Dictionary<string, object?>
            {
                ["Data"] = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 },
                ["OnError"] = EventCallback.Factory.Create<Exception>(this, e => error = e),
            });

            Assert.That(error, Is.InstanceOf<PdfFormatException>());
            Assert.That(cut.Root.Find("div", "freepdf-error").TextContent, Is.Not.Empty);
            Assert.That(cut.Root.FindAll("img"), Is.Empty);
        }

        [Test]
        public async Task ShowsLoadingPlaceholder_NotAnEmptyImg_BeforeFirstRender()
        {
            var cut = await RenderAsync(new Dictionary<string, object?> { ["Data"] = TestPdf.ThreePages() });

            // No render, including the ones while the page was still being drawn, had an <img> without a src.
            Assert.That(cut.History.SelectMany(markup => markup.FindAll("img")).Where(img => !img.HasAttribute("src")), Is.Empty);
            Assert.That(cut.Root.FindAll(null, "freepdf-loading"), Is.Empty);
        }

        [Test]
        public async Task NoData_RendersEmptyViewer()
        {
            var cut = await RenderAsync();

            Assert.That(cut.Root.FindAll("img"), Is.Empty);
            Assert.That(cut.Instance.PageCount, Is.EqualTo(0));
        }

        [Test]
        public async Task ChangingData_LoadsNewDocument()
        {
            var cut = await RenderAsync(new Dictionary<string, object?> { ["Data"] = TestPdf.ThreePages() });

            await cut.SetParametersAsync(new Dictionary<string, object?> { ["Data"] = TestPdf.HelloWorld() });

            Assert.That(cut.Instance.PageCount, Is.EqualTo(1));
            Assert.That(PageInfo(cut), Is.EqualTo("Page 1 of 1"));
        }
    }
}

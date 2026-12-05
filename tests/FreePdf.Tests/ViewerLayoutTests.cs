using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using FreePdf.WinForms;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>Where the WinForms viewer puts pages: sizes, centring, fit zooms, current and visible pages, zoom anchoring.</summary>
    public class ViewerLayoutTests
    {
        private static readonly (double Width, double Height) A4 = (595.28, 841.89);
        private static readonly (double Width, double Height) A4Landscape = (841.89, 595.28);

        private static List<(double Width, double Height)> Pages(int count) => Enumerable.Repeat(A4, count).ToList();

        private static ViewerLayout Layout(IReadOnlyList<(double, double)> pages, double zoom = 1, double dpi = 96, int viewport = 1000,
            PdfViewMode mode = PdfViewMode.Continuous, int current = 0) => new ViewerLayout(pages, zoom, dpi, viewport, 10, mode, current);

        [Fact]
        public void PagesAreTheirPrintedSize_AtZoomOne()
        {
            var layout = Layout(Pages(1));
            layout.PageBounds(0).Width.Should().Be(794, "A4 is 8.27 inches wide, 794 pixels at 96 DPI");
            layout.PageBounds(0).Height.Should().Be(1123);

            Layout(Pages(1), dpi: 144).PageBounds(0).Width.Should().Be(1191, "a 150% screen uses more pixels for the same size");
            Layout(Pages(1), zoom: 2).PageBounds(0).Width.Should().Be(1587, "595.28 pt × 2 × 96 / 72 = 1587.4");
        }

        [Fact]
        public void Continuous_StacksPagesWithSpacing_AndCentresThem()
        {
            var layout = Layout(new[] { A4, A4Landscape, A4 });
            layout.PageBounds(0).Y.Should().Be(10);
            layout.PageBounds(1).Y.Should().Be(10 + 1123 + 10);
            layout.PageBounds(2).Y.Should().Be(layout.PageBounds(1).Bottom + 10);
            layout.ContentHeight.Should().Be(layout.PageBounds(2).Bottom + 10);

            layout.ContentWidth.Should().Be(1123 + 20, "the widest page plus spacing is wider than the 1000-pixel view");
            foreach (var i in Enumerable.Range(0, 3))
            {
                var b = layout.PageBounds(i);
                (b.X + (b.Width / 2)).Should().BeCloseTo(layout.ContentWidth / 2, 1, "pages are centred");
            }
        }

        [Fact]
        public void NarrowPages_AreCentredInAWideView()
        {
            var layout = Layout(Pages(1), viewport: 2000);
            layout.ContentWidth.Should().Be(2000);
            layout.PageBounds(0).X.Should().Be((2000 - 794) / 2);
        }

        [Fact]
        public void SinglePage_ShowsOnlyTheCurrentPage_AtTheTop()
        {
            var layout = Layout(new[] { A4, A4Landscape, A4 }, mode: PdfViewMode.SinglePage, current: 1);
            layout.PageBounds(1).Y.Should().Be(10);
            layout.ContentHeight.Should().Be(10 + 794 + 10, "the content is as tall as the landscape page shown");
            layout.VisiblePages(0, 5000).Should().Equal(1);
            layout.PageAt(99999, 500).Should().Be(1);
            layout.OffsetOf(2, 10).Should().Be(0);
        }

        [Fact]
        public void FitWidth_MakesTheWidestPageFillTheView()
        {
            var pages = new[] { A4, A4Landscape };
            var zoom = ViewerLayout.FitWidthZoom(pages, 96, 1000, 10);
            var layout = Layout(pages, zoom);
            layout.PageBounds(1).Width.Should().BeCloseTo(1000 - 20, 1);
        }

        [Fact]
        public void FitPage_MakesAWholePageFitTheView()
        {
            var zoom = ViewerLayout.FitPageZoom(Pages(3), 0, 96, 1000, 600, 10);
            var bounds = Layout(Pages(3), zoom).PageBounds(0);
            bounds.Height.Should().BeLessOrEqualTo(600 - 20);
            bounds.Width.Should().BeLessOrEqualTo(1000 - 20);
            bounds.Height.Should().BeCloseTo(580, 1, "an A4 page in a wide view is limited by its height");
        }

        [Fact]
        public void PageAt_IsThePageFillingTheUpperPartOfTheView()
        {
            var layout = Layout(Pages(5));
            var second = layout.PageBounds(1);
            layout.PageAt(0, 800).Should().Be(0);
            layout.PageAt(second.Y - 100, 800).Should().Be(1, "once the next page reaches the upper quarter it is current");
            layout.PageAt(second.Y - 300, 800).Should().Be(0);
            layout.PageAt(layout.ContentHeight, 800).Should().Be(4);
        }

        [Fact]
        public void OffsetOf_ScrollsAPageToTheTop()
        {
            var layout = Layout(Pages(5));
            layout.OffsetOf(0, 10).Should().Be(0);
            layout.OffsetOf(3, 10).Should().Be(layout.PageBounds(3).Y - 10);
            layout.PageAt(layout.OffsetOf(3, 10), 800).Should().Be(3);
        }

        [Fact]
        public void VisiblePages_AreThoseOverlappingTheView_PlusAheadWhenAsked()
        {
            var layout = Layout(Pages(10));
            var third = layout.PageBounds(2);
            layout.VisiblePages(third.Y + 10, 500).Should().Equal(2);
            layout.VisiblePages(third.Bottom - 100, 500).Should().Equal(2, 3);
            layout.VisiblePages(third.Y + 10, 500, extra: 700).Should().Equal(1, 2, 3);
            Layout(Pages(0)).VisiblePages(0, 500).Should().BeEmpty();
        }

        [Fact]
        public void ChangingZoom_KeepsTheSamePlaceInView()
        {
            var before = Layout(Pages(10));
            var after = Layout(Pages(10), zoom: 2);
            var page = before.PageBounds(4);
            var scroll = page.Y + (page.Height / 2) - 300; // the middle of page 5 is 300 pixels down the view

            var mapped = before.MapScroll(scroll, 300, after);

            var target = after.PageBounds(4);
            (mapped + 300).Should().BeCloseTo(target.Y + (target.Height / 2), 2, "the middle of page 5 stays under the anchor");
        }

        [Fact]
        public void Zoom_IsClamped_AndStepsThroughCommonValues()
        {
            ViewerLayout.ClampZoom(100).Should().Be(ViewerLayout.MaxZoom);
            ViewerLayout.ClampZoom(0).Should().Be(ViewerLayout.MinZoom);
            ViewerLayout.ClampZoom(double.NaN).Should().Be(1);

            ViewerLayout.NextZoomStep(1, up: true).Should().Be(1.1);
            ViewerLayout.NextZoomStep(1, up: false).Should().Be(0.9);
            ViewerLayout.NextZoomStep(1.3, up: true).Should().Be(1.5);
            ViewerLayout.NextZoomStep(8, up: true).Should().Be(ViewerLayout.MaxZoom);
            ViewerLayout.NextZoomStep(0.1, up: false).Should().Be(ViewerLayout.MinZoom);
        }

        [Fact]
        public void RenderSize_IsCapped_KeepingTheShape()
        {
            ViewerLayout.RenderSize(new PixelRect(0, 0, 800, 1100), 16_000_000).Should().Be((800, 1100));

            var (w, h) = ViewerLayout.RenderSize(new PixelRect(0, 0, 6000, 8500), 16_000_000);
            ((long)w * h).Should().BeLessOrEqualTo(16_000_000);
            (w / (double)h).Should().BeApproximately(6000 / 8500.0, 0.001);
        }
    }
}

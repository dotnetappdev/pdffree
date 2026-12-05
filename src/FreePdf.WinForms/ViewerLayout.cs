using System;
using System.Collections.Generic;

namespace FreePdf.WinForms
{
    /// <summary>How <see cref="PdfViewer"/> sets its zoom.</summary>
    public enum PdfZoomMode
    {
        /// <summary>The zoom set in <see cref="PdfViewer.Zoom"/>.</summary>
        Custom,

        /// <summary>The widest page fills the width of the view.</summary>
        FitWidth,

        /// <summary>A whole page fits in the view.</summary>
        FitPage,
    }

    /// <summary>How <see cref="PdfViewer"/> lays out pages.</summary>
    public enum PdfViewMode
    {
        /// <summary>All pages one under another, scrolling through the document.</summary>
        Continuous,

        /// <summary>One page at a time.</summary>
        SinglePage,
    }

    /// <summary>A rectangle in whole pixels (kept free of System.Drawing so the layout can be tested anywhere).</summary>
    internal readonly struct PixelRect
    {
        public PixelRect(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public int X { get; }

        public int Y { get; }

        public int Width { get; }

        public int Height { get; }

        public int Bottom => Y + Height;

        public int Right => X + Width;

        public bool IntersectsVertically(int top, int bottom) => Y < bottom && Bottom > top;

        public override string ToString() => $"{X},{Y} {Width}x{Height}";
    }

    /// <summary>
    /// Where each page goes in <see cref="PdfViewer"/>, in pixels of the scrollable content: page sizes at a zoom,
    /// the fit-width and fit-page zooms, the page at a scroll position and the pages in view. No UI code, so it is
    /// tested on every platform.
    /// </summary>
    internal sealed class ViewerLayout
    {
        public const double MinZoom = 0.1;
        public const double MaxZoom = 8;

        private static readonly double[] ZoomSteps = { 0.1, 0.25, 0.33, 0.5, 0.67, 0.75, 0.9, 1, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3, 4, 5, 6, 8 };

        private readonly IReadOnlyList<(double Width, double Height)> _pagePoints;
        private readonly PixelRect[] _pages;

        /// <param name="pagePoints">Page sizes in points (1/72 inch).</param>
        /// <param name="zoom">1 shows pages at their printed size.</param>
        /// <param name="deviceDpi">The screen's DPI (96 at 100% scaling).</param>
        /// <param name="viewportWidth">The width pages are centred in.</param>
        /// <param name="spacing">Pixels around and between pages.</param>
        /// <param name="mode">Continuous or one page at a time.</param>
        /// <param name="currentPage">In single-page mode, the page shown.</param>
        public ViewerLayout(IReadOnlyList<(double Width, double Height)> pagePoints, double zoom, double deviceDpi, int viewportWidth, int spacing, PdfViewMode mode, int currentPage)
        {
            _pagePoints = pagePoints ?? throw new ArgumentNullException(nameof(pagePoints));
            Zoom = ClampZoom(zoom);
            Scale = Zoom * deviceDpi / 72.0;
            Mode = mode;
            _pages = new PixelRect[pagePoints.Count];

            var widest = 0;
            for (var i = 0; i < pagePoints.Count; i++)
            {
                widest = Math.Max(widest, Pixels(pagePoints[i].Width));
            }

            ContentWidth = Math.Max(widest + (2 * spacing), viewportWidth);
            var y = spacing;
            var height = spacing;
            for (var i = 0; i < pagePoints.Count; i++)
            {
                var w = Pixels(pagePoints[i].Width);
                var h = Pixels(pagePoints[i].Height);
                var x = (ContentWidth - w) / 2;
                if (mode == PdfViewMode.SinglePage)
                {
                    _pages[i] = new PixelRect(x, spacing, w, h); // every page sits at the top; only one is shown
                    if (i == currentPage)
                    {
                        height = spacing + h + spacing;
                    }
                }
                else
                {
                    _pages[i] = new PixelRect(x, y, w, h);
                    y += h + spacing;
                    height = y;
                }
            }

            ContentHeight = height;
            CurrentPage = pagePoints.Count == 0 ? 0 : Math.Max(0, Math.Min(currentPage, pagePoints.Count - 1));
        }

        public double Zoom { get; }

        /// <summary>Pixels per point.</summary>
        public double Scale { get; }

        public PdfViewMode Mode { get; }

        public int CurrentPage { get; }

        public int PageCount => _pages.Length;

        public int ContentWidth { get; }

        public int ContentHeight { get; }

        public static double ClampZoom(double zoom) =>
            double.IsNaN(zoom) || double.IsInfinity(zoom) ? 1 : Math.Max(MinZoom, Math.Min(MaxZoom, zoom));

        /// <summary>The zoom at which the widest page fills <paramref name="viewportWidth"/>.</summary>
        public static double FitWidthZoom(IReadOnlyList<(double Width, double Height)> pagePoints, double deviceDpi, int viewportWidth, int spacing)
        {
            var widest = 0.0;
            foreach (var p in pagePoints)
            {
                widest = Math.Max(widest, p.Width);
            }

            return widest <= 0 ? 1 : ClampZoom((viewportWidth - (2.0 * spacing)) / (widest * deviceDpi / 72.0));
        }

        /// <summary>The zoom at which page <paramref name="page"/> fits wholly in the viewport.</summary>
        public static double FitPageZoom(IReadOnlyList<(double Width, double Height)> pagePoints, int page, double deviceDpi, int viewportWidth, int viewportHeight, int spacing)
        {
            if (pagePoints.Count == 0)
            {
                return 1;
            }

            var p = pagePoints[Math.Max(0, Math.Min(page, pagePoints.Count - 1))];
            var perPoint = deviceDpi / 72.0;
            var byWidth = (viewportWidth - (2.0 * spacing)) / (p.Width * perPoint);
            var byHeight = (viewportHeight - (2.0 * spacing)) / (p.Height * perPoint);
            return ClampZoom(Math.Min(byWidth, byHeight));
        }

        public PixelRect PageBounds(int page) => _pages[page];

        /// <summary>The scroll offset that brings the top of <paramref name="page"/> into view.</summary>
        public int OffsetOf(int page, int spacing) =>
            Mode == PdfViewMode.SinglePage || _pages.Length == 0 ? 0 : Math.Max(0, _pages[page].Y - spacing);

        /// <summary>
        /// The page that counts as current at a scroll offset: the one covering the middle of the upper half of
        /// the view, so a page becomes current once it fills most of the screen.
        /// </summary>
        public int PageAt(int scrollY, int viewportHeight)
        {
            if (Mode == PdfViewMode.SinglePage || _pages.Length == 0)
            {
                return CurrentPage;
            }

            var probe = scrollY + (viewportHeight / 4);
            for (var i = 0; i < _pages.Length; i++)
            {
                if (probe < _pages[i].Bottom)
                {
                    return i;
                }
            }

            return _pages.Length - 1;
        }

        /// <summary>The pages that overlap the view, plus <paramref name="extra"/> pixels above and below to render ahead.</summary>
        public IEnumerable<int> VisiblePages(int scrollY, int viewportHeight, int extra = 0)
        {
            if (Mode == PdfViewMode.SinglePage)
            {
                if (_pages.Length > 0)
                {
                    yield return CurrentPage;
                }

                yield break;
            }

            var top = scrollY - extra;
            var bottom = scrollY + viewportHeight + extra;
            for (var i = 0; i < _pages.Length; i++)
            {
                if (_pages[i].IntersectsVertically(top, bottom))
                {
                    yield return i;
                }
                else if (_pages[i].Y >= bottom)
                {
                    yield break;
                }
            }
        }

        /// <summary>
        /// Keeps the same point of the document in view when the zoom changes: the scroll offset in the new layout
        /// for an offset in this one, anchored at <paramref name="anchorY"/> pixels from the top of the view.
        /// </summary>
        public int MapScroll(int scrollY, int anchorY, ViewerLayout next)
        {
            if (_pages.Length == 0 || Mode == PdfViewMode.SinglePage)
            {
                return 0;
            }

            var y = scrollY + anchorY;
            var page = PageAt(y, 0);
            var bounds = _pages[page];
            var fraction = bounds.Height == 0 ? 0 : (y - bounds.Y) / (double)bounds.Height;
            var target = next._pages[page];
            return Math.Max(0, (int)Math.Round(target.Y + (fraction * target.Height)) - anchorY);
        }

        /// <summary>The next zoom step above or below <paramref name="zoom"/> (100%, 110%, 125%, 150% and so on).</summary>
        public static double NextZoomStep(double zoom, bool up)
        {
            if (up)
            {
                foreach (var step in ZoomSteps)
                {
                    if (step > zoom + 0.001)
                    {
                        return step;
                    }
                }

                return MaxZoom;
            }

            for (var i = ZoomSteps.Length - 1; i >= 0; i--)
            {
                if (ZoomSteps[i] < zoom - 0.001)
                {
                    return ZoomSteps[i];
                }
            }

            return MinZoom;
        }

        /// <summary>
        /// The size to render a page at: its size on screen, or, above <paramref name="maxPixels"/>, the same shape
        /// scaled down (and stretched when drawn), so a high zoom cannot use unbounded memory.
        /// </summary>
        public static (int Width, int Height) RenderSize(PixelRect bounds, long maxPixels)
        {
            var pixels = (long)bounds.Width * bounds.Height;
            if (pixels <= maxPixels)
            {
                return (bounds.Width, bounds.Height);
            }

            var shrink = Math.Sqrt(maxPixels / (double)pixels);
            return (Math.Max(1, (int)(bounds.Width * shrink)), Math.Max(1, (int)(bounds.Height * shrink)));
        }

        private int Pixels(double points) => Math.Max(1, (int)Math.Round(points * Scale));
    }
}

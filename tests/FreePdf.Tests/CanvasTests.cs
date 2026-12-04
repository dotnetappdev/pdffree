using System;
using System.Linq;
using FluentAssertions;
using FreePdf.Layout;
using FreePdf.Skia;
using SkiaSharp;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>
    /// Canvas shapes, checked by rendering the generated PDF with FreePdf's own renderer at 72 DPI, so one pixel is one
    /// point. Pages are 300 × 300 with a 20 pt margin, so canvas (0, 0) is pixel (20, 20).
    /// </summary>
    public class CanvasTests
    {
        private static readonly SKColor Red = new SKColor(255, 0, 0);
        private static readonly SKColor Blue = new SKColor(0, 0, 255);

        private static byte[] Pdf(double height, Action<CanvasDescriptor> draw) =>
            Document.Create(d => d.Page(p =>
            {
                p.Size(new PageSize(300, 300)).Margin(20);
                p.Content().Canvas(height, draw);
            })).GeneratePdf();

        private static SKBitmap Render(byte[] pdf, int page = 0)
        {
            using var doc = PdfFile.Load(pdf);
            return new SkiaPdfRenderer().RenderToBitmap(doc.GetPage(page), new RenderOptions { Dpi = 72 });
        }

        private static SKColor At(SKBitmap bmp, double canvasX, double canvasY) => bmp.GetPixel((int)(20 + canvasX), (int)(20 + canvasY));

        [Fact]
        public void Rectangle_FillsAndStrokesWithTopLeftCoordinates()
        {
            using var bmp = Render(Pdf(200, c => c.Rectangle(50, 30, 100, 60).Fill("#FF0000").Stroke("#0000FF", 4)));

            At(bmp, 100, 60).Should().Be(Red, "inside");
            At(bmp, 50, 60).Should().Be(Blue, "the left edge, with the stroke centred on it");
            At(bmp, 100, 30).Should().Be(Blue, "the top edge: y grows downwards");
            At(bmp, 100, 120).Should().Be(SKColors.White, "below the rectangle");
            At(bmp, 20, 60).Should().Be(SKColors.White, "left of the rectangle");
        }

        [Fact]
        public void RoundedRectangle_LeavesTheCornersEmpty()
        {
            using var bmp = Render(Pdf(200, c => c.Rectangle(10, 10, 160, 100, cornerRadius: 30).Fill("#FF0000")));

            At(bmp, 90, 60).Should().Be(Red);
            At(bmp, 12, 12).Should().Be(SKColors.White, "the corner is cut by the radius");
            At(bmp, 90, 12).Should().Be(Red, "the straight top edge");
            At(bmp, 12, 60).Should().Be(Red, "the straight left edge");
        }

        [Fact]
        public void Circle_IsRound()
        {
            using var bmp = Render(Pdf(200, c => c.Circle(100, 100, 50).Fill("#FF0000")));

            At(bmp, 100, 100).Should().Be(Red);
            At(bmp, 100, 53).Should().Be(Red, "just inside the top");
            At(bmp, 100, 47).Should().Be(SKColors.White, "just outside the top");
            At(bmp, 133, 133).Should().Be(Red, "inside at 45° (r·0.66)");
            At(bmp, 140, 140).Should().Be(SKColors.White, "outside at 45° (r·0.85): a square would cover it");
        }

        [Fact]
        public void Ellipse_UsesBothRadii()
        {
            using var bmp = Render(Pdf(200, c => c.Ellipse(120, 100, 100, 30).Fill("#FF0000")));

            At(bmp, 215, 100).Should().Be(Red, "within the horizontal radius");
            At(bmp, 120, 125).Should().Be(Red, "within the vertical radius");
            At(bmp, 120, 135).Should().Be(SKColors.White, "beyond the vertical radius");
        }

        [Fact]
        public void Pie_StartsAtTwelveOClockAndGoesClockwise()
        {
            // A quarter from 12 o'clock to 3 o'clock: the top-right quadrant only.
            using var bmp = Render(Pdf(200, c => c.Pie(100, 100, 80, 0, 90).Fill("#FF0000")));

            At(bmp, 130, 70).Should().Be(Red, "top right");
            At(bmp, 70, 70).Should().Be(SKColors.White, "top left");
            At(bmp, 130, 130).Should().Be(SKColors.White, "bottom right");
            At(bmp, 70, 130).Should().Be(SKColors.White, "bottom left");
        }

        [Fact]
        public void RingSegment_HasAHole()
        {
            using var bmp = Render(Pdf(200, c => c.RingSegment(100, 100, 80, 40, 0, 360).Fill("#FF0000")));

            At(bmp, 100, 100).Should().Be(SKColors.White, "the hole");
            At(bmp, 100, 40).Should().Be(Red, "the ring, above the hole");
            At(bmp, 160, 100).Should().Be(Red, "the ring, right of the hole");
        }

        [Fact]
        public void EvenOdd_TurnsAnInnerShapeIntoAHole()
        {
            void Draw(CanvasDescriptor c, bool evenOdd) => c.Path(p => p
                    .MoveTo(20, 20).LineTo(180, 20).LineTo(180, 180).LineTo(20, 180).Close()
                    .ArcTo(100, 100, 40, 0, 360).Close())
                .Fill("#FF0000").EvenOdd(evenOdd);

            using var holed = Render(Pdf(200, c => Draw(c, true)));
            At(holed, 100, 100).Should().Be(SKColors.White);
            At(holed, 30, 100).Should().Be(Red);

            using var solid = Render(Pdf(200, c => Draw(c, false)));
            At(solid, 100, 100).Should().Be(Red, "both subpaths go the same way, so non-zero fills the middle");
        }

        [Fact]
        public void ArcTo_AfterClose_StartsANewSubpath()
        {
            // No connecting line from the square's corner to the circle.
            using var bmp = Render(Pdf(200, c => c.Path(p => p
                    .MoveTo(10, 10).LineTo(60, 10).LineTo(60, 60).LineTo(10, 60).Close()
                    .ArcTo(150, 120, 30, 0, 360).Close())
                .Stroke("#0000FF", 3)));

            At(bmp, 85, 65).Should().Be(SKColors.White, "where a joining line would run");
            At(bmp, 150, 90).Should().Be(Blue, "the top of the circle");
        }

        [Fact]
        public void Polygon_IsFilled_ButPolylineAndLineAreNot()
        {
            using var bmp = Render(Pdf(200, c =>
            {
                c.Polygon((10, 10), (90, 10), (50, 90)).Fill("#FF0000");
                c.Polyline((110, 10), (190, 10), (150, 90)).Fill("#FF0000").Stroke("#0000FF", 2);
            }));

            At(bmp, 50, 30).Should().Be(Red, "inside the triangle");
            At(bmp, 150, 30).Should().Be(SKColors.White, "an open polyline is never filled");
            At(bmp, 150, 10).Should().Be(Blue, "but its line is drawn");
        }

        [Fact]
        public void Shape_WithoutStyle_IsOutlinedInBlack()
        {
            using var bmp = Render(Pdf(200, c => c.Rectangle(20, 20, 100, 100)));

            At(bmp, 20, 70).Red.Should().BeLessThan(160, "a 1 pt black line, anti-aliased across the pixel edge");
            At(bmp, 70, 70).Should().Be(SKColors.White, "not filled");
        }

        [Fact]
        public void Dashed_LeavesGaps()
        {
            using var bmp = Render(Pdf(200, c => c.Line(0, 50, 200, 50).Stroke("#0000FF", 4).Dashed(10, 10)));

            At(bmp, 5, 50).Should().Be(Blue, "the first dash");
            At(bmp, 15, 50).Should().Be(SKColors.White, "the first gap");
            At(bmp, 25, 50).Should().Be(Blue, "the second dash");
        }

        [Fact]
        public void TransparentFill_BlendsWithWhatIsUnderneath()
        {
            using var bmp = Render(Pdf(200, c =>
            {
                c.Rectangle(0, 0, 100, 100).Fill("#0000FF");
                c.Rectangle(50, 0, 100, 100).Fill("#FF000080");
            }));

            var mixed = At(bmp, 75, 50);
            mixed.Red.Should().BeInRange(110, 145);
            mixed.Blue.Should().BeInRange(110, 145);
            var overWhite = At(bmp, 125, 50);
            overWhite.Red.Should().Be(255);
            overWhite.Green.Should().BeInRange(110, 145);
        }

        [Fact]
        public void Star_AndRegularPolygon_HaveTheirCorners()
        {
            using var bmp = Render(Pdf(220, c =>
            {
                c.Star(60, 60, 50, 20, 5).Fill("#FF0000");
                c.RegularPolygon(180, 60, 50, 4, rotation: 45).Fill("#0000FF");
            }));

            At(bmp, 60, 14).Should().Be(Red, "the top point of the star");
            At(bmp, 30, 25).Should().Be(SKColors.White, "between two points");
            At(bmp, 180, 60).Should().Be(Blue);
            At(bmp, 147, 27).Should().Be(Blue, "a square turned 45° has its corners on the diagonals");
        }

        [Fact]
        public void Text_IsPlacedByItsAnchor_AndCanBeExtracted()
        {
            var pdf = Pdf(200, c =>
            {
                c.Line(100, 0, 100, 200).Stroke("#0000FF", 0.5);
                c.Text(100, 50, "Right", TextAnchor.MiddleRight).FontSize(20);
                c.Text(100, 150, "Left", TextAnchor.MiddleLeft).FontSize(20);
            });

            using var doc = PdfFile.Load(pdf);
            doc.GetPage(0).ExtractText().Should().Contain("Right").And.Contain("Left");

            using var bmp = Render(pdf);
            bool Ink(int x0, int x1, int y) => Enumerable.Range(x0, x1 - x0).Any(x => At(bmp, x, y).Red < 128);
            Ink(50, 98, 50).Should().BeTrue("'Right' ends at the line");
            Ink(103, 180, 50).Should().BeFalse("nothing of 'Right' crosses the line");
            Ink(103, 150, 150).Should().BeTrue("'Left' starts at the line");
            Ink(20, 98, 150).Should().BeFalse("nothing of 'Left' is before the line");
        }

        [Fact]
        public void Canvas_TakesTheContainerWidth_AndAFixedWidthWhenGiven()
        {
            double full = 0, fixedWidth = 0;
            Document.Create(d => d.Page(p =>
            {
                p.Size(new PageSize(300, 300)).Margin(20);
                p.Content().Column(col =>
                {
                    col.Item().Canvas(50, c => full = c.Width);
                    col.Item().Row(r => r.AutoItem().Canvas(80, 40, c => fixedWidth = c.Width));
                });
            })).GeneratePdf();

            full.Should().Be(260);
            fixedWidth.Should().Be(80);
        }

        [Fact]
        public void Canvas_MovesToTheNextPage_WhenItDoesNotFit()
        {
            var pdf = Document.Create(d => d.Page(p =>
            {
                p.Size(new PageSize(300, 300)).Margin(20);
                p.Content().Column(col =>
                {
                    col.Item().Height(200);
                    col.Item().Canvas(100, c => c.Rectangle(0, 0, c.Width, c.Height).Fill("#FF0000"));
                });
            })).GeneratePdf();

            using var doc = PdfFile.Load(pdf);
            doc.PageCount.Should().Be(2);
            using var second = Render(pdf, 1);
            At(second, 100, 50).Should().Be(Red);
        }

        [Fact]
        public void InvalidArguments_Throw()
        {
            Action badPolygon = () => Pdf(100, c => c.RegularPolygon(50, 50, 10, 2));
            Action badStar = () => Pdf(100, c => c.Star(50, 50, 10, 5, 1));
            Action onePoint = () => Pdf(100, c => c.Polyline((1, 1)));
            Action noMoveTo = () => Pdf(100, c => c.Path(p => p.LineTo(1, 1)));
            Action badWidth = () => Pdf(100, c => c.Line(0, 0, 1, 1).Stroke("#000000", 0));

            badPolygon.Should().Throw<ArgumentOutOfRangeException>();
            badStar.Should().Throw<ArgumentOutOfRangeException>();
            onePoint.Should().Throw<ArgumentException>();
            noMoveTo.Should().Throw<InvalidOperationException>();
            badWidth.Should().Throw<ArgumentOutOfRangeException>();
        }
    }
}

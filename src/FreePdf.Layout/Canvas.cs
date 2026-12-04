using System;
using System.Collections.Generic;
using System.Linq;
using FreePdf.Layout.Elements;
using FreePdf.Layout.Images;
using FreePdf.Layout.Writing;

namespace FreePdf.Layout
{
    /// <summary>Where a piece of canvas text sits relative to the point it is drawn at.</summary>
    public enum TextAnchor
    {
        /// <summary>The point is the top-left corner of the text.</summary>
        TopLeft,

        /// <summary>The point is the middle of the top edge.</summary>
        TopCenter,

        /// <summary>The point is the top-right corner.</summary>
        TopRight,

        /// <summary>The point is the middle of the left edge.</summary>
        MiddleLeft,

        /// <summary>The point is the centre of the text.</summary>
        Center,

        /// <summary>The point is the middle of the right edge.</summary>
        MiddleRight,

        /// <summary>The point is the bottom-left corner.</summary>
        BottomLeft,

        /// <summary>The point is the middle of the bottom edge.</summary>
        BottomCenter,

        /// <summary>The point is the bottom-right corner.</summary>
        BottomRight,
    }

    /// <summary>How the ends of open lines are drawn.</summary>
    public enum LineCap
    {
        /// <summary>Square ends that stop exactly at the end point (the default).</summary>
        Butt = 0,

        /// <summary>Rounded ends that extend half the line width past the end point.</summary>
        Round = 1,

        /// <summary>Square ends that extend half the line width past the end point.</summary>
        Square = 2,
    }

    /// <summary>How corners between line segments are drawn.</summary>
    public enum LineJoin
    {
        /// <summary>Sharp corners (the default).</summary>
        Miter = 0,

        /// <summary>Rounded corners.</summary>
        Round = 1,

        /// <summary>Cut-off corners.</summary>
        Bevel = 2,
    }

    /// <summary>
    /// A drawing surface for shapes, charts and diagrams, created with <c>container.Canvas(...)</c>.
    /// Coordinates are in points from the canvas's top-left corner, with y going down, like the rest of the layout API.
    /// Angles are in degrees, measured clockwise from 12 o'clock, as on a clock face or a pie chart.
    /// Shapes are drawn in the order they are added; later shapes paint over earlier ones.
    /// </summary>
    public sealed class CanvasDescriptor
    {
        private readonly LayoutContext _context;

        internal CanvasDescriptor(double width, double height, LayoutContext context)
        {
            Width = width;
            Height = height;
            _context = context;
        }

        /// <summary>The canvas width in points: the width it was given, or the width of its container.</summary>
        public double Width { get; }

        /// <summary>The canvas height in points.</summary>
        public double Height { get; }

        internal List<Action<DrawContext, Box>> Commands { get; } = new List<Action<DrawContext, Box>>();

        /// <summary>A straight line from (x1, y1) to (x2, y2). Lines are stroked only.</summary>
        public ShapeDescriptor Line(double x1, double y1, double x2, double y2) =>
            Shape(p =>
            {
                p.Add(new PathSegment('m', x1, y1));
                p.Add(new PathSegment('l', x2, y2));
            }, closed: false);

        /// <summary>A rectangle, optionally with rounded corners.</summary>
        /// <param name="x">The left edge.</param>
        /// <param name="y">The top edge.</param>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <param name="cornerRadius">The corner radius; clamped to half the shorter side.</param>
        public ShapeDescriptor Rectangle(double x, double y, double width, double height, double cornerRadius = 0) =>
            Shape(p =>
            {
                var r = Math.Max(0, Math.Min(cornerRadius, Math.Min(Math.Abs(width), Math.Abs(height)) / 2));
                if (r <= 0)
                {
                    p.Add(new PathSegment('m', x, y));
                    p.Add(new PathSegment('l', x + width, y));
                    p.Add(new PathSegment('l', x + width, y + height));
                    p.Add(new PathSegment('l', x, y + height));
                }
                else
                {
                    PathGeometry.Arc(p, x + r, y + r, r, r, 270, 90, connect: false);
                    PathGeometry.Arc(p, x + width - r, y + r, r, r, 0, 90, connect: true);
                    PathGeometry.Arc(p, x + width - r, y + height - r, r, r, 90, 90, connect: true);
                    PathGeometry.Arc(p, x + r, y + height - r, r, r, 180, 90, connect: true);
                }

                p.Add(new PathSegment('h'));
            });

        /// <summary>A circle centred on (cx, cy).</summary>
        public ShapeDescriptor Circle(double cx, double cy, double radius) => Ellipse(cx, cy, radius, radius);

        /// <summary>An ellipse centred on (cx, cy) with horizontal radius <paramref name="rx"/> and vertical radius <paramref name="ry"/>.</summary>
        public ShapeDescriptor Ellipse(double cx, double cy, double rx, double ry) =>
            Shape(p =>
            {
                PathGeometry.Arc(p, cx, cy, rx, ry, 0, 360, connect: false);
                p.Add(new PathSegment('h'));
            });

        /// <summary>An open line through the points, such as a line chart.</summary>
        public ShapeDescriptor Polyline(IEnumerable<(double X, double Y)> points) => Points(points, closed: false);

        /// <summary>An open line through the points.</summary>
        public ShapeDescriptor Polyline(params (double X, double Y)[] points) => Points(points, closed: false);

        /// <summary>A closed shape through the points, such as a triangle or an area under a chart line.</summary>
        public ShapeDescriptor Polygon(IEnumerable<(double X, double Y)> points) => Points(points, closed: true);

        /// <summary>A closed shape through the points.</summary>
        public ShapeDescriptor Polygon(params (double X, double Y)[] points) => Points(points, closed: true);

        /// <summary>A regular polygon (triangle, pentagon, hexagon, ...) with its first corner at <paramref name="rotation"/> degrees.</summary>
        /// <param name="cx">The centre's x.</param>
        /// <param name="cy">The centre's y.</param>
        /// <param name="radius">The distance from the centre to each corner.</param>
        /// <param name="sides">The number of sides, at least 3.</param>
        /// <param name="rotation">The angle of the first corner; 0 points it straight up.</param>
        public ShapeDescriptor RegularPolygon(double cx, double cy, double radius, int sides, double rotation = 0)
        {
            if (sides < 3)
            {
                throw new ArgumentOutOfRangeException(nameof(sides), "A polygon needs at least 3 sides.");
            }

            return Polygon(Enumerable.Range(0, sides).Select(i => OnCircle(cx, cy, radius, rotation + 360.0 * i / sides)));
        }

        /// <summary>A star with <paramref name="points"/> points, alternating between the outer and inner radius.</summary>
        public ShapeDescriptor Star(double cx, double cy, double outerRadius, double innerRadius, int points = 5, double rotation = 0)
        {
            if (points < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(points), "A star needs at least 2 points.");
            }

            return Polygon(Enumerable.Range(0, points * 2)
                .Select(i => OnCircle(cx, cy, i % 2 == 0 ? outerRadius : innerRadius, rotation + 180.0 * i / points)));
        }

        /// <summary>An open circular arc, such as a gauge or progress ring. Arcs are stroked only.</summary>
        /// <param name="cx">The centre's x.</param>
        /// <param name="cy">The centre's y.</param>
        /// <param name="radius">The radius.</param>
        /// <param name="startAngle">Where the arc starts, in degrees clockwise from 12 o'clock.</param>
        /// <param name="sweepAngle">How far it goes, in degrees; negative goes anticlockwise.</param>
        public ShapeDescriptor Arc(double cx, double cy, double radius, double startAngle, double sweepAngle) =>
            Shape(p => PathGeometry.Arc(p, cx, cy, radius, radius, startAngle, sweepAngle, connect: false), closed: false);

        /// <summary>A pie slice: from the centre out to an arc and back.</summary>
        /// <param name="cx">The centre's x.</param>
        /// <param name="cy">The centre's y.</param>
        /// <param name="radius">The radius.</param>
        /// <param name="startAngle">Where the slice starts, in degrees clockwise from 12 o'clock.</param>
        /// <param name="sweepAngle">The size of the slice in degrees.</param>
        public ShapeDescriptor Pie(double cx, double cy, double radius, double startAngle, double sweepAngle) =>
            Shape(p =>
            {
                if (Math.Abs(sweepAngle) >= 360)
                {
                    PathGeometry.Arc(p, cx, cy, radius, radius, startAngle, 360, connect: false);
                }
                else
                {
                    p.Add(new PathSegment('m', cx, cy));
                    PathGeometry.Arc(p, cx, cy, radius, radius, startAngle, sweepAngle, connect: true);
                }

                p.Add(new PathSegment('h'));
            });

        /// <summary>A doughnut slice: the part of a ring between two angles. A sweep of 360 draws a whole ring.</summary>
        /// <param name="cx">The centre's x.</param>
        /// <param name="cy">The centre's y.</param>
        /// <param name="outerRadius">The outer radius.</param>
        /// <param name="innerRadius">The inner radius (the hole).</param>
        /// <param name="startAngle">Where the slice starts, in degrees clockwise from 12 o'clock.</param>
        /// <param name="sweepAngle">The size of the slice in degrees.</param>
        public ShapeDescriptor RingSegment(double cx, double cy, double outerRadius, double innerRadius, double startAngle, double sweepAngle) =>
            Shape(p =>
            {
                if (Math.Abs(sweepAngle) >= 360)
                {
                    // Two circles in opposite directions: the non-zero fill rule leaves the hole empty.
                    PathGeometry.Arc(p, cx, cy, outerRadius, outerRadius, startAngle, 360, connect: false);
                    p.Add(new PathSegment('h'));
                    PathGeometry.Arc(p, cx, cy, innerRadius, innerRadius, startAngle, -360, connect: false);
                }
                else
                {
                    PathGeometry.Arc(p, cx, cy, outerRadius, outerRadius, startAngle, sweepAngle, connect: false);
                    PathGeometry.Arc(p, cx, cy, innerRadius, innerRadius, startAngle + sweepAngle, -sweepAngle, connect: true);
                }

                p.Add(new PathSegment('h'));
            });

        /// <summary>Any outline made of lines, curves and arcs.</summary>
        /// <example><code>canvas.Path(p => p.MoveTo(0, 50).CurveTo(30, 0, 70, 100, 100, 50)).Stroke("#1E88E5", 2);</code></example>
        public ShapeDescriptor Path(Action<PathDescriptor> build)
        {
            if (build == null)
            {
                throw new ArgumentNullException(nameof(build));
            }

            var descriptor = new PathDescriptor();
            build(descriptor);
            var segments = descriptor.Segments;
            return Shape(p => p.AddRange(segments), closed: segments.Any(s => s.Op == 'h'));
        }

        /// <summary>
        /// Text at a point, such as a chart label. Style it with the returned descriptor, for example
        /// <c>canvas.Text(10, 10, "Q1").FontSize(8).Bold()</c>. The text does not wrap; put line breaks in it for more lines.
        /// </summary>
        /// <param name="x">The x of the anchor point.</param>
        /// <param name="y">The y of the anchor point.</param>
        /// <param name="text">The text.</param>
        /// <param name="anchor">Which part of the text sits on the point.</param>
        public TextSpanDescriptor Text(double x, double y, string? text, TextAnchor anchor = TextAnchor.TopLeft)
        {
            var element = new TextElement(new List<TextRun>(), anchor switch
            {
                TextAnchor.TopCenter or TextAnchor.Center or TextAnchor.BottomCenter => TextAlignment.Center,
                TextAnchor.TopRight or TextAnchor.MiddleRight or TextAnchor.BottomRight => TextAlignment.Right,
                _ => TextAlignment.Left,
            });
            var span = new TextDescriptor(element).Span(text ?? string.Empty);
            var ctx = _context;
            var style = ctx.Style;
            Commands.Add((dc, box) =>
            {
                // Measured at draw time, after the caller has styled the span.
                var saved = ctx.Style;
                ctx.Style = style;
                var width = element.MaxContentWidth(ctx);
                var result = element.Layout(ctx, width + 0.01, double.PositiveInfinity, atTop: true);
                ctx.Style = saved;
                if (result.Fragment == null)
                {
                    return;
                }

                var h = result.Fragment.Height;
                var left = anchor switch
                {
                    TextAnchor.TopCenter or TextAnchor.Center or TextAnchor.BottomCenter => x - width / 2,
                    TextAnchor.TopRight or TextAnchor.MiddleRight or TextAnchor.BottomRight => x - width,
                    _ => x,
                };
                var top = anchor switch
                {
                    TextAnchor.MiddleLeft or TextAnchor.Center or TextAnchor.MiddleRight => y - h / 2,
                    TextAnchor.BottomLeft or TextAnchor.BottomCenter or TextAnchor.BottomRight => y - h,
                    _ => y,
                };
                result.Fragment.Draw(dc, new Box(box.X + left, box.Y + top, width + 0.01, h));
            });
            return span;
        }

        /// <summary>A JPEG or PNG image stretched to the rectangle.</summary>
        public void Image(byte[] imageData, double x, double y, double width, double height)
        {
            var image = ImageData.Load(imageData ?? throw new ArgumentNullException(nameof(imageData)));
            Commands.Add((dc, box) => dc.Image(image, new Box(box.X + x, box.Y + y, width, height)));
        }

        private ShapeDescriptor Points(IEnumerable<(double X, double Y)> points, bool closed)
        {
            var list = (points ?? throw new ArgumentNullException(nameof(points))).ToList();
            if (list.Count < 2)
            {
                throw new ArgumentException("A line needs at least two points.", nameof(points));
            }

            return Shape(p =>
            {
                p.Add(new PathSegment('m', list[0].X, list[0].Y));
                foreach (var point in list.Skip(1))
                {
                    p.Add(new PathSegment('l', point.X, point.Y));
                }

                if (closed)
                {
                    p.Add(new PathSegment('h'));
                }
            }, closed);
        }

        private ShapeDescriptor Shape(Action<List<PathSegment>> build, bool closed = true)
        {
            var path = new List<PathSegment>();
            build(path);
            var shape = new ShapeDescriptor(closed);
            Commands.Add((dc, box) => shape.Paint(dc, box, path));
            return shape;
        }

        private static (double X, double Y) OnCircle(double cx, double cy, double r, double degrees)
        {
            var t = degrees * Math.PI / 180;
            return (cx + r * Math.Sin(t), cy - r * Math.Cos(t));
        }
    }

    /// <summary>Builds a free-form outline for <see cref="CanvasDescriptor.Path"/>.</summary>
    public sealed class PathDescriptor
    {
        private double _x;
        private double _y;

        internal PathDescriptor()
        {
        }

        internal List<PathSegment> Segments { get; } = new List<PathSegment>();

        /// <summary>Starts a new subpath at (x, y).</summary>
        public PathDescriptor MoveTo(double x, double y)
        {
            Segments.Add(new PathSegment('m', x, y));
            return At(x, y);
        }

        /// <summary>A straight line to (x, y).</summary>
        public PathDescriptor LineTo(double x, double y)
        {
            EnsureStarted();
            Segments.Add(new PathSegment('l', x, y));
            return At(x, y);
        }

        /// <summary>A cubic Bézier curve to (x, y) with two control points.</summary>
        public PathDescriptor CurveTo(double control1X, double control1Y, double control2X, double control2Y, double x, double y)
        {
            EnsureStarted();
            Segments.Add(new PathSegment('c', control1X, control1Y, control2X, control2Y, x, y));
            return At(x, y);
        }

        /// <summary>A quadratic Bézier curve to (x, y) with one control point.</summary>
        public PathDescriptor QuadraticCurveTo(double controlX, double controlY, double x, double y)
        {
            EnsureStarted();
            Segments.Add(new PathSegment('c',
                _x + 2.0 / 3 * (controlX - _x), _y + 2.0 / 3 * (controlY - _y),
                x + 2.0 / 3 * (controlX - x), y + 2.0 / 3 * (controlY - y),
                x, y));
            return At(x, y);
        }

        /// <summary>
        /// An arc around (cx, cy), joined to the current point with a straight line. At the start of the path, or
        /// straight after <see cref="Close"/>, it starts a new subpath instead.
        /// </summary>
        public PathDescriptor ArcTo(double cx, double cy, double radius, double startAngle, double sweepAngle)
        {
            var connect = Segments.Count > 0 && Segments[Segments.Count - 1].Op != 'h';
            PathGeometry.Arc(Segments, cx, cy, radius, radius, startAngle, sweepAngle, connect);
            var end = (startAngle + sweepAngle) * Math.PI / 180;
            return At(cx + radius * Math.Sin(end), cy - radius * Math.Cos(end));
        }

        /// <summary>Closes the current subpath with a straight line back to its start.</summary>
        public PathDescriptor Close()
        {
            Segments.Add(new PathSegment('h'));
            return this;
        }

        private PathDescriptor At(double x, double y)
        {
            _x = x;
            _y = y;
            return this;
        }

        private void EnsureStarted()
        {
            if (Segments.Count == 0)
            {
                throw new InvalidOperationException("Start the path with MoveTo.");
            }
        }
    }

    /// <summary>
    /// Styles a canvas shape. A shape with neither <see cref="Fill(PdfColor)"/> nor <see cref="Stroke(PdfColor, double)"/>
    /// is outlined in black, 1 point wide. Use 8-digit hex colours such as <c>#1E88E580</c> for transparency.
    /// </summary>
    public sealed class ShapeDescriptor
    {
        private readonly bool _closed;
        private PdfColor? _fill;
        private PdfColor? _stroke;
        private double _strokeWidth = 1;
        private double _dash;
        private double _gap;
        private LineCap _cap;
        private LineJoin _join;
        private bool _evenOdd;

        internal ShapeDescriptor(bool closed) => _closed = closed;

        /// <summary>Fills the inside of the shape. Open shapes (lines, arcs, polylines) are not filled.</summary>
        public ShapeDescriptor Fill(PdfColor color)
        {
            _fill = color;
            return this;
        }

        /// <summary>Fills the inside of the shape with a hex colour.</summary>
        public ShapeDescriptor Fill(string hex) => Fill(PdfColor.FromHex(hex));

        /// <summary>Draws the outline.</summary>
        /// <param name="color">The outline colour.</param>
        /// <param name="width">The line width in points.</param>
        public ShapeDescriptor Stroke(PdfColor color, double width = 1)
        {
            _stroke = color;
            _strokeWidth = width > 0 ? width : throw new ArgumentOutOfRangeException(nameof(width), "The line width must be positive.");
            return this;
        }

        /// <summary>Draws the outline with a hex colour.</summary>
        public ShapeDescriptor Stroke(string hex, double width = 1) => Stroke(PdfColor.FromHex(hex), width);

        /// <summary>Draws the outline as dashes.</summary>
        /// <param name="dash">The length of each dash in points.</param>
        /// <param name="gap">The space between dashes in points.</param>
        public ShapeDescriptor Dashed(double dash = 4, double gap = 3)
        {
            _dash = dash > 0 ? dash : throw new ArgumentOutOfRangeException(nameof(dash), "The dash length must be positive.");
            _gap = gap > 0 ? gap : throw new ArgumentOutOfRangeException(nameof(gap), "The gap must be positive.");
            return this;
        }

        /// <summary>How the ends of open lines look.</summary>
        public ShapeDescriptor Cap(LineCap cap)
        {
            _cap = cap;
            return this;
        }

        /// <summary>How corners look.</summary>
        public ShapeDescriptor Join(LineJoin join)
        {
            _join = join;
            return this;
        }

        /// <summary>
        /// Uses the even-odd rule, so overlapping parts of a path (such as a smaller shape drawn inside a bigger one) become holes.
        /// </summary>
        public ShapeDescriptor EvenOdd(bool value = true)
        {
            _evenOdd = value;
            return this;
        }

        internal void Paint(DrawContext dc, Box box, List<PathSegment> path)
        {
            var geometry = PathGeometry.ToPdf(path, box, dc.PageHeight);
            var fill = _closed ? _fill : null;
            var stroke = _stroke ?? (_fill == null ? PdfColor.Black : (PdfColor?)null);

            if (fill is PdfColor f && f.Alpha > 0)
            {
                dc.Save();
                dc.SetFill(f);
                dc.Raw(geometry + (_evenOdd ? "f*\n" : "f\n"));
                dc.Restore();
            }

            if (stroke is PdfColor s && s.Alpha > 0)
            {
                dc.Save();
                dc.SetStroke(s);
                var dash = _dash > 0 ? "[" + Units.F(_dash) + " " + Units.F(_gap) + "] 0 d " : string.Empty;
                dc.Raw(Units.F(_strokeWidth) + " w " + (int)_cap + " J " + (int)_join + " j " + dash + "\n" + geometry + "S\n");
                dc.Restore();
            }
        }
    }
}

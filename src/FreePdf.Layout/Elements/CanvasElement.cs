using System;
using System.Collections.Generic;
using System.Text;
using FreePdf.Layout.Writing;

namespace FreePdf.Layout.Elements
{
    /// <summary>
    /// A fixed-height drawing surface. The user's drawing code runs during layout, when the canvas size is known,
    /// and records commands that are replayed into the page at draw time.
    /// </summary>
    internal sealed class CanvasElement : Element
    {
        private readonly double? _width;
        private readonly double _height;
        private readonly Action<CanvasDescriptor> _draw;

        public CanvasElement(double? width, double height, Action<CanvasDescriptor> draw)
        {
            _width = width;
            _height = height;
            _draw = draw;
        }

        public override double MaxContentWidth(LayoutContext ctx) => _width ?? double.PositiveInfinity;

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            if (_height > height + 0.001 && !atTop)
            {
                return LayoutResult.None;
            }

            var w = Math.Min(_width ?? width, width);
            var canvas = new CanvasDescriptor(w, _height, ctx);
            _draw(canvas);
            var commands = canvas.Commands;
            return LayoutResult.Full(new DelegateFragment(w, _height, (dc, box) =>
            {
                foreach (var command in commands)
                {
                    command(dc, box);
                }
            }));
        }
    }

    /// <summary>One segment of a shape outline, in canvas coordinates (points, y down).</summary>
    internal readonly struct PathSegment
    {
        public PathSegment(char op, double x1 = 0, double y1 = 0, double x2 = 0, double y2 = 0, double x3 = 0, double y3 = 0)
        {
            Op = op;
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            X3 = x3;
            Y3 = y3;
        }

        /// <summary>m (move), l (line), c (cubic Bézier) or h (close).</summary>
        public char Op { get; }

        public double X1 { get; }

        public double Y1 { get; }

        public double X2 { get; }

        public double Y2 { get; }

        public double X3 { get; }

        public double Y3 { get; }
    }

    /// <summary>Builds outlines and turns them into PDF path operators.</summary>
    internal static class PathGeometry
    {
        /// <summary>
        /// Adds an elliptical arc as cubic Béziers. Angles are degrees clockwise from 12 o'clock. When
        /// <paramref name="connect"/> is true the arc joins the current point with a line; otherwise it starts a new subpath.
        /// </summary>
        public static void Arc(List<PathSegment> path, double cx, double cy, double rx, double ry, double startDegrees, double sweepDegrees, bool connect)
        {
            static (double X, double Y) Point(double cx, double cy, double rx, double ry, double t) => (cx + rx * Math.Sin(t), cy - ry * Math.Cos(t));

            var start = startDegrees * Math.PI / 180;
            var sweep = sweepDegrees * Math.PI / 180;
            var first = Point(cx, cy, rx, ry, start);
            path.Add(new PathSegment(connect ? 'l' : 'm', first.X, first.Y));
            if (Math.Abs(sweep) < 1e-9)
            {
                return;
            }

            var count = (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-9);
            var step = sweep / count;
            var k = 4.0 / 3.0 * Math.Tan(step / 4);
            for (var i = 0; i < count; i++)
            {
                var a = start + step * i;
                var b = a + step;
                var p0 = Point(cx, cy, rx, ry, a);
                var p3 = Point(cx, cy, rx, ry, b);
                path.Add(new PathSegment('c',
                    p0.X + k * rx * Math.Cos(a), p0.Y + k * ry * Math.Sin(a),
                    p3.X - k * rx * Math.Cos(b), p3.Y - k * ry * Math.Sin(b),
                    p3.X, p3.Y));
            }
        }

        public static string ToPdf(List<PathSegment> path, Box box, double pageHeight)
        {
            string X(double x) => Units.F(box.X + x);
            string Y(double y) => Units.F(pageHeight - box.Y - y);
            var sb = new StringBuilder();
            foreach (var s in path)
            {
                switch (s.Op)
                {
                    case 'm':
                        sb.Append(X(s.X1)).Append(' ').Append(Y(s.Y1)).Append(" m\n");
                        break;
                    case 'l':
                        sb.Append(X(s.X1)).Append(' ').Append(Y(s.Y1)).Append(" l\n");
                        break;
                    case 'c':
                        sb.Append(X(s.X1)).Append(' ').Append(Y(s.Y1)).Append(' ')
                            .Append(X(s.X2)).Append(' ').Append(Y(s.Y2)).Append(' ')
                            .Append(X(s.X3)).Append(' ').Append(Y(s.Y3)).Append(" c\n");
                        break;
                    case 'h':
                        sb.Append("h\n");
                        break;
                }
            }

            return sb.ToString();
        }
    }
}

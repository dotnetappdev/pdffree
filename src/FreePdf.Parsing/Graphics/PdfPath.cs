using System.Collections.Generic;

namespace FreePdf.Parsing.Graphics
{
    /// <summary>Path segment kinds.</summary>
    public enum PathVerb : byte
    {
        /// <summary>Start a subpath.</summary>
        MoveTo,

        /// <summary>Straight line.</summary>
        LineTo,

        /// <summary>Quadratic Bézier (fonts only).</summary>
        QuadTo,

        /// <summary>Cubic Bézier.</summary>
        CubicTo,

        /// <summary>Close the subpath.</summary>
        Close,
    }

    /// <summary>A vector path. Points are stored flat in <see cref="Points"/> (x, y pairs).</summary>
    public sealed class PdfPath
    {
        private readonly List<PathVerb> _verbs = new List<PathVerb>();
        private readonly List<double> _points = new List<double>();

        /// <summary>The verbs in order.</summary>
        public IReadOnlyList<PathVerb> Verbs => _verbs;

        /// <summary>Coordinates: MoveTo/LineTo 1 point, QuadTo 2, CubicTo 3, Close none.</summary>
        public IReadOnlyList<double> Points => _points;

        /// <summary>Whether the path has no segments.</summary>
        public bool IsEmpty => _verbs.Count == 0;

        /// <summary>Current point x.</summary>
        public double CurrentX { get; private set; }

        /// <summary>Current point y.</summary>
        public double CurrentY { get; private set; }

        private double _startX;
        private double _startY;

        /// <summary>Starts a subpath.</summary>
        public void MoveTo(double x, double y)
        {
            _verbs.Add(PathVerb.MoveTo);
            _points.Add(x);
            _points.Add(y);
            CurrentX = _startX = x;
            CurrentY = _startY = y;
        }

        /// <summary>Adds a line.</summary>
        public void LineTo(double x, double y)
        {
            EnsureStarted();
            _verbs.Add(PathVerb.LineTo);
            _points.Add(x);
            _points.Add(y);
            CurrentX = x;
            CurrentY = y;
        }

        /// <summary>Adds a quadratic curve.</summary>
        public void QuadTo(double x1, double y1, double x, double y)
        {
            EnsureStarted();
            _verbs.Add(PathVerb.QuadTo);
            _points.Add(x1);
            _points.Add(y1);
            _points.Add(x);
            _points.Add(y);
            CurrentX = x;
            CurrentY = y;
        }

        /// <summary>Adds a cubic curve.</summary>
        public void CubicTo(double x1, double y1, double x2, double y2, double x, double y)
        {
            EnsureStarted();
            _verbs.Add(PathVerb.CubicTo);
            _points.Add(x1);
            _points.Add(y1);
            _points.Add(x2);
            _points.Add(y2);
            _points.Add(x);
            _points.Add(y);
            CurrentX = x;
            CurrentY = y;
        }

        /// <summary>Closes the subpath.</summary>
        public void Close()
        {
            if (_verbs.Count > 0 && _verbs[_verbs.Count - 1] != PathVerb.Close)
            {
                _verbs.Add(PathVerb.Close);
                CurrentX = _startX;
                CurrentY = _startY;
            }
        }

        /// <summary>Adds a closed rectangle.</summary>
        public void Rectangle(double x, double y, double w, double h)
        {
            MoveTo(x, y);
            LineTo(x + w, y);
            LineTo(x + w, y + h);
            LineTo(x, y + h);
            Close();
        }

        /// <summary>Appends another path transformed by <paramref name="m"/>.</summary>
        public void Append(PdfPath other, PdfMatrix m)
        {
            var p = 0;
            foreach (var verb in other._verbs)
            {
                switch (verb)
                {
                    case PathVerb.MoveTo:
                        m.Transform(other._points[p], other._points[p + 1], out var mx, out var my);
                        MoveTo(mx, my);
                        p += 2;
                        break;
                    case PathVerb.LineTo:
                        m.Transform(other._points[p], other._points[p + 1], out var lx, out var ly);
                        LineTo(lx, ly);
                        p += 2;
                        break;
                    case PathVerb.QuadTo:
                        m.Transform(other._points[p], other._points[p + 1], out var q1x, out var q1y);
                        m.Transform(other._points[p + 2], other._points[p + 3], out var qx, out var qy);
                        QuadTo(q1x, q1y, qx, qy);
                        p += 4;
                        break;
                    case PathVerb.CubicTo:
                        m.Transform(other._points[p], other._points[p + 1], out var c1x, out var c1y);
                        m.Transform(other._points[p + 2], other._points[p + 3], out var c2x, out var c2y);
                        m.Transform(other._points[p + 4], other._points[p + 5], out var cx, out var cy);
                        CubicTo(c1x, c1y, c2x, c2y, cx, cy);
                        p += 6;
                        break;
                    case PathVerb.Close:
                        Close();
                        break;
                }
            }
        }

        private void EnsureStarted()
        {
            if (_verbs.Count == 0)
            {
                MoveTo(CurrentX, CurrentY);
            }
        }
    }
}

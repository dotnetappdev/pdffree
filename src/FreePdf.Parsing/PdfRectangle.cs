using System;

namespace FreePdf.Parsing
{
    /// <summary>A rectangle in PDF user space, normalised so Left &lt;= Right and Bottom &lt;= Top.</summary>
    public readonly struct PdfRectangle
    {
        /// <summary>Creates a rectangle from two corners.</summary>
        public PdfRectangle(double x1, double y1, double x2, double y2)
        {
            Left = Math.Min(x1, x2);
            Right = Math.Max(x1, x2);
            Bottom = Math.Min(y1, y2);
            Top = Math.Max(y1, y2);
        }

        /// <summary>Left edge.</summary>
        public double Left { get; }

        /// <summary>Bottom edge.</summary>
        public double Bottom { get; }

        /// <summary>Right edge.</summary>
        public double Right { get; }

        /// <summary>Top edge.</summary>
        public double Top { get; }

        /// <summary>Width.</summary>
        public double Width => Right - Left;

        /// <summary>Height.</summary>
        public double Height => Top - Bottom;

        /// <summary>Whether the rectangle has no area.</summary>
        public bool IsEmpty => Width <= 0 || Height <= 0;

        /// <summary>Reads a rectangle from a 4-number array, or returns null.</summary>
        public static PdfRectangle? FromArray(PdfArray? array)
        {
            if (array == null || array.Count < 4)
            {
                return null;
            }

            var r = new PdfRectangle(array.GetNumber(0), array.GetNumber(1), array.GetNumber(2), array.GetNumber(3));
            return r;
        }

        /// <summary>The intersection, or this rectangle if they do not overlap.</summary>
        public PdfRectangle Intersect(PdfRectangle other)
        {
            var l = Math.Max(Left, other.Left);
            var b = Math.Max(Bottom, other.Bottom);
            var r = Math.Min(Right, other.Right);
            var t = Math.Min(Top, other.Top);
            return r > l && t > b ? new PdfRectangle(l, b, r, t) : this;
        }

        /// <inheritdoc />
        public override string ToString() => $"[{Left} {Bottom} {Right} {Top}]";
    }
}

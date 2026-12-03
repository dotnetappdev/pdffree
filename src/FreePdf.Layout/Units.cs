using System;
using System.Globalization;

namespace FreePdf.Layout
{
    /// <summary>A unit of length. PDF's own unit is the point (1/72 inch).</summary>
    public enum Unit
    {
        /// <summary>1/72 inch.</summary>
        Point,

        /// <summary>Millimetres.</summary>
        Millimetre,

        /// <summary>Centimetres.</summary>
        Centimetre,

        /// <summary>Inches.</summary>
        Inch,
    }

    internal static class Units
    {
        public static double ToPoints(this double value, Unit unit)
        {
            var points = unit switch
            {
                Unit.Millimetre => value * 72 / 25.4,
                Unit.Centimetre => value * 72 / 2.54,
                Unit.Inch => value * 72,
                _ => value,
            };

            if (double.IsNaN(points) || double.IsInfinity(points))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Lengths must be finite numbers.");
            }

            return points;
        }

        public static double NonNegative(this double value, Unit unit, string name)
        {
            var points = value.ToPoints(unit);
            return points >= 0 ? points : throw new ArgumentOutOfRangeException(name, "Lengths must not be negative.");
        }

        public static string F(double v)
        {
            if (Math.Abs(v) < 0.00005)
            {
                return "0";
            }

            return v.ToString("0.####", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>A page size in points.</summary>
    public readonly struct PageSize : IEquatable<PageSize>
    {
        /// <summary>Creates a page size.</summary>
        public PageSize(double width, double height, Unit unit = Unit.Point)
        {
            Width = width.ToPoints(unit);
            Height = height.ToPoints(unit);
            if (Width < 3 || Height < 3 || Width > 14400 || Height > 14400)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Pages must be between 3 and 14400 points on each side.");
            }
        }

        /// <summary>Width in points.</summary>
        public double Width { get; }

        /// <summary>Height in points.</summary>
        public double Height { get; }

        /// <summary>ISO A3, 297 × 420 mm.</summary>
        public static PageSize A3 => new PageSize(297, 420, Unit.Millimetre);

        /// <summary>ISO A4, 210 × 297 mm.</summary>
        public static PageSize A4 => new PageSize(210, 297, Unit.Millimetre);

        /// <summary>ISO A5, 148 × 210 mm.</summary>
        public static PageSize A5 => new PageSize(148, 210, Unit.Millimetre);

        /// <summary>ISO A6, 105 × 148 mm.</summary>
        public static PageSize A6 => new PageSize(105, 148, Unit.Millimetre);

        /// <summary>US Letter, 8.5 × 11 in.</summary>
        public static PageSize Letter => new PageSize(8.5, 11, Unit.Inch);

        /// <summary>US Legal, 8.5 × 14 in.</summary>
        public static PageSize Legal => new PageSize(8.5, 14, Unit.Inch);

        /// <summary>This size turned so it is wider than it is tall.</summary>
        public PageSize Landscape() => Width >= Height ? this : new PageSize(Height, Width);

        /// <summary>This size turned so it is taller than it is wide.</summary>
        public PageSize Portrait() => Height >= Width ? this : new PageSize(Height, Width);

        /// <inheritdoc />
        public bool Equals(PageSize other) => Width.Equals(other.Width) && Height.Equals(other.Height);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is PageSize other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (Width.GetHashCode() * 397) ^ Height.GetHashCode();

        /// <inheritdoc />
        public override string ToString() => $"{Units.F(Width)} × {Units.F(Height)} pt";

        /// <summary>Equality.</summary>
        public static bool operator ==(PageSize left, PageSize right) => left.Equals(right);

        /// <summary>Inequality.</summary>
        public static bool operator !=(PageSize left, PageSize right) => !left.Equals(right);
    }
}

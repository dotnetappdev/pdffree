using System;

namespace FreePdf
{
    /// <summary>A size in PDF points (1/72 inch).</summary>
    public readonly struct PdfSize : IEquatable<PdfSize>
    {
        /// <summary>Creates a size.</summary>
        public PdfSize(double width, double height)
        {
            Width = width;
            Height = height;
        }

        /// <summary>Width in points.</summary>
        public double Width { get; }

        /// <summary>Height in points.</summary>
        public double Height { get; }

        /// <summary>Returns the size in whole pixels at <paramref name="dpi"/>, never smaller than 1x1.</summary>
        public void ToPixels(double dpi, out int width, out int height)
        {
            if (dpi <= 0 || double.IsNaN(dpi) || double.IsInfinity(dpi))
            {
                throw new ArgumentOutOfRangeException(nameof(dpi), dpi, "DPI must be a positive number.");
            }

            width = Math.Max(1, (int)Math.Round(Width * dpi / 72.0, MidpointRounding.AwayFromZero));
            height = Math.Max(1, (int)Math.Round(Height * dpi / 72.0, MidpointRounding.AwayFromZero));
        }

        /// <inheritdoc />
        public bool Equals(PdfSize other) => Width.Equals(other.Width) && Height.Equals(other.Height);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is PdfSize other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((Width.GetHashCode() * 397) ^ Height.GetHashCode());

        /// <inheritdoc />
        public override string ToString() => $"{Width} x {Height} pt";

        /// <summary>Equality operator.</summary>
        public static bool operator ==(PdfSize left, PdfSize right) => left.Equals(right);

        /// <summary>Inequality operator.</summary>
        public static bool operator !=(PdfSize left, PdfSize right) => !left.Equals(right);
    }
}

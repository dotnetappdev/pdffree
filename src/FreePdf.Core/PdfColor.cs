using System;

namespace FreePdf
{
    /// <summary>An 8-bit-per-channel ARGB colour. Independent of any rendering library.</summary>
    public readonly struct PdfColor : IEquatable<PdfColor>
    {
        /// <summary>Creates a colour.</summary>
        public PdfColor(byte red, byte green, byte blue, byte alpha = 255)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Alpha = alpha;
        }

        /// <summary>Opaque white.</summary>
        public static PdfColor White => new PdfColor(255, 255, 255);

        /// <summary>Fully transparent.</summary>
        public static PdfColor Transparent => new PdfColor(0, 0, 0, 0);

        /// <summary>Red channel.</summary>
        public byte Red { get; }

        /// <summary>Green channel.</summary>
        public byte Green { get; }

        /// <summary>Blue channel.</summary>
        public byte Blue { get; }

        /// <summary>Alpha channel (255 = opaque).</summary>
        public byte Alpha { get; }

        /// <summary>The colour packed as 0xAARRGGBB.</summary>
        public uint ToArgb() => ((uint)Alpha << 24) | ((uint)Red << 16) | ((uint)Green << 8) | Blue;

        /// <inheritdoc />
        public bool Equals(PdfColor other) => ToArgb() == other.ToArgb();

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is PdfColor other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (int)ToArgb();

        /// <inheritdoc />
        public override string ToString() => $"#{ToArgb():X8}";

        /// <summary>Equality operator.</summary>
        public static bool operator ==(PdfColor left, PdfColor right) => left.Equals(right);

        /// <summary>Inequality operator.</summary>
        public static bool operator !=(PdfColor left, PdfColor right) => !left.Equals(right);
    }
}

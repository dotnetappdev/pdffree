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

        /// <summary>Opaque black.</summary>
        public static PdfColor Black => new PdfColor(0, 0, 0);

        /// <summary>Fully transparent.</summary>
        public static PdfColor Transparent => new PdfColor(0, 0, 0, 0);

        /// <summary>
        /// Parses a CSS-style hex colour: <c>#RGB</c>, <c>#RRGGBB</c> or <c>#RRGGBBAA</c>. The leading
        /// <c>#</c> is optional.
        /// </summary>
        /// <exception cref="FormatException">The text is not a hex colour.</exception>
        public static PdfColor FromHex(string hex)
        {
            if (hex == null)
            {
                throw new ArgumentNullException(nameof(hex));
            }

            var h = hex.Trim();
            if (h.StartsWith("#", StringComparison.Ordinal))
            {
                h = h.Substring(1);
            }

            if (h.Length == 3)
            {
                h = new string(new[] { h[0], h[0], h[1], h[1], h[2], h[2] });
            }

            if ((h.Length != 6 && h.Length != 8) || !uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var v))
            {
                throw new FormatException($"'{hex}' is not a hex colour such as #1E88E5.");
            }

            if (h.Length == 6)
            {
                v = (v << 8) | 0xFF;
            }

            return new PdfColor((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        }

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

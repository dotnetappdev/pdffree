using System;

namespace FreePdf.Engine
{
    /// <summary>
    /// Unmanaged 32-bit BGRA (byte order B, G, R, A; unpremultiplied) pixel memory owned by the caller.
    /// </summary>
    public readonly struct PixelBuffer
    {
        /// <summary>Describes a pixel buffer.</summary>
        public PixelBuffer(IntPtr pixels, int width, int height, int stride)
        {
            if (pixels == IntPtr.Zero)
            {
                throw new ArgumentException("Pixel pointer is null.", nameof(pixels));
            }

            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width));
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height));
            }

            if (stride < width * 4)
            {
                throw new ArgumentOutOfRangeException(nameof(stride), "Stride must be at least width * 4.");
            }

            Pixels = pixels;
            Width = width;
            Height = height;
            Stride = stride;
        }

        /// <summary>Pointer to the first row.</summary>
        public IntPtr Pixels { get; }

        /// <summary>Width in pixels.</summary>
        public int Width { get; }

        /// <summary>Height in pixels.</summary>
        public int Height { get; }

        /// <summary>Bytes per row.</summary>
        public int Stride { get; }
    }
}

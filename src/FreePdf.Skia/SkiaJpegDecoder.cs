using System;
using FreePdf.Parsing.Graphics;
using SkiaSharp;

namespace FreePdf.Skia
{
    /// <summary>JPEG decoding through SkiaSharp (DCTDecode images).</summary>
    internal sealed class SkiaJpegDecoder : IJpegDecoder
    {
        public static SkiaJpegDecoder Instance { get; } = new SkiaJpegDecoder();

        public bool TryDecode(byte[] data, out int width, out int height, out int components, out byte[] samples)
        {
            width = height = components = 0;
            samples = Array.Empty<byte>();
            using var bitmap = SKBitmap.Decode(data);
            if (bitmap == null)
            {
                return false;
            }

            width = bitmap.Width;
            height = bitmap.Height;
            using var rgba = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            if (!bitmap.CopyTo(rgba, SKColorType.Rgba8888))
            {
                return false;
            }

            var pixels = rgba.Bytes;
            var gray = bitmap.ColorType == SKColorType.Gray8;
            components = gray ? 1 : 3;
            samples = new byte[width * height * components];
            for (int i = 0, p = 0; i < width * height; i++, p += 4)
            {
                if (gray)
                {
                    samples[i] = pixels[p];
                }
                else
                {
                    samples[i * 3] = pixels[p];
                    samples[(i * 3) + 1] = pixels[p + 1];
                    samples[(i * 3) + 2] = pixels[p + 2];
                }
            }

            return true;
        }
    }
}

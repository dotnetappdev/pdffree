using System;
using System.Collections.Generic;

namespace FreePdf.Parsing.Graphics
{
    /// <summary>Decodes JPEG data. Supplied by the renderer (FreePdf has no JPEG decoder of its own yet).</summary>
    public interface IJpegDecoder
    {
        /// <summary>Decodes a JPEG into 8-bit samples with 1 (gray) or 3 (RGB) components per pixel.</summary>
        bool TryDecode(byte[] data, out int width, out int height, out int components, out byte[] samples);
    }

    /// <summary>A decoded image: unpremultiplied RGBA, or an alpha-only stencil mask.</summary>
    public sealed class DecodedImage
    {
        internal DecodedImage(int width, int height, byte[] pixels, bool isStencil)
        {
            Width = width;
            Height = height;
            Pixels = pixels;
            IsStencil = isStencil;
        }

        /// <summary>Width in pixels.</summary>
        public int Width { get; }

        /// <summary>Height in pixels.</summary>
        public int Height { get; }

        /// <summary>RGBA bytes (4 per pixel), or for stencil masks one alpha byte per pixel (255 = paint).</summary>
        public byte[] Pixels { get; }

        /// <summary>Whether this is a stencil mask painted with the current fill colour.</summary>
        public bool IsStencil { get; }

        /// <summary>Whether the image should be smoothed when scaled.</summary>
        public bool Interpolate { get; internal set; }
    }

    /// <summary>Turns PDF image XObjects and inline images into pixels.</summary>
    public static class PdfImageDecoder
    {
        private const long MaxPixels = 200L * 1000 * 1000;

        /// <summary>Decodes an image, or returns null if it uses an unsupported codec (JPEG 2000, JBIG2, CCITT) or is malformed.</summary>
        public static DecodedImage? Decode(PdfStream image, PdfDictionary? resources, IJpegDecoder? jpeg)
        {
            var dict = image.Dictionary;
            var width = NumberOf(dict.Get("Width", "W"));
            var height = NumberOf(dict.Get("Height", "H"));
            if (width <= 0 || height <= 0 || (long)width * height > MaxPixels)
            {
                return null;
            }

            var isMask = dict.Get("ImageMask", "IM") is PdfBoolean im && im.Value;
            var bpc = isMask ? 1 : NumberOf(dict.Get("BitsPerComponent", "BPC"));
            var decode = (dict.Get("Decode", "D") as PdfArray)?.ToNumbers();
            var data = image.GetData(out var filter, out _);

            if (isMask)
            {
                var inverted = decode != null && decode.Length >= 2 && decode[0] > decode[1];
                var alpha = UnpackStencil(data, width, height, inverted);
                return new DecodedImage(width, height, alpha, true);
            }

            var colorSpace = PdfColorSpace.Create(dict.Get("ColorSpace", "CS"), resources);
            byte[] rgba;
            if (filter == "DCTDecode")
            {
                if (jpeg == null || !jpeg.TryDecode(data, out var jw, out var jh, out var jc, out var samples))
                {
                    return null;
                }

                width = jw;
                height = jh;
                var cs = colorSpace.Components == jc ? colorSpace : jc == 1 ? PdfColorSpace.Gray : PdfColorSpace.Rgb;
                var jd = cs == colorSpace ? decode : null;
                rgba = Convert(samples, width, height, 8, cs, jd);
            }
            else if (filter != null)
            {
                // JPXDecode, JBIG2Decode and CCITTFaxDecode are not supported yet.
                return null;
            }
            else
            {
                if (bpc != 1 && bpc != 2 && bpc != 4 && bpc != 8 && bpc != 16)
                {
                    bpc = 8;
                }

                rgba = Convert(data, width, height, bpc, colorSpace, decode);
                ApplyColorKey(dict.Get("Mask") as PdfArray, data, width, height, bpc, colorSpace.Components, rgba);
            }

            if (dict.Get("SMask") is PdfStream smask)
            {
                ApplyAlpha(smask, rgba, width, height, resources, jpeg, false);
            }
            else if (dict.Get("Mask") is PdfStream mask)
            {
                ApplyAlpha(mask, rgba, width, height, resources, jpeg, true);
            }

            return new DecodedImage(width, height, rgba, false)
            {
                Interpolate = dict.Get("Interpolate", "I") is PdfBoolean ip && ip.Value,
            };
        }

        private static int NumberOf(PdfObject? o) => o is PdfNumber n ? n.IntValue : 0;

        private static byte[] UnpackStencil(byte[] data, int width, int height, bool inverted)
        {
            var alpha = new byte[width * height];
            var rowBytes = (width + 7) / 8;
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var p = (y * rowBytes) + (x >> 3);
                    var bit = p < data.Length ? (data[p] >> (7 - (x & 7))) & 1 : 1;
                    var paint = inverted ? bit == 1 : bit == 0;
                    alpha[(y * width) + x] = paint ? (byte)255 : (byte)0;
                }
            }

            return alpha;
        }

        /// <summary>Unpacks samples and converts them to RGBA through the colour space.</summary>
        private static byte[] Convert(byte[] data, int width, int height, int bpc, PdfColorSpace cs, double[]? decode)
        {
            var n = Math.Max(1, cs.Components);
            var rgba = new byte[width * height * 4];
            var maxValue = (1 << Math.Min(bpc, 16)) - 1;
            var defaultDecode = cs.DefaultDecode(bpc);
            if (decode == null || decode.Length < n * 2)
            {
                decode = defaultDecode;
            }

            var isDefault = true;
            for (var i = 0; i < n * 2 && i < defaultDecode.Length; i++)
            {
                isDefault &= Math.Abs(decode[i] - defaultDecode[i]) < 1e-9;
            }

            var rowBits = (long)width * n * bpc;
            var rowBytes = (int)((rowBits + 7) / 8);

            // Fast paths for the common cases.
            if (bpc == 8 && isDefault && (cs == PdfColorSpace.Rgb || cs == PdfColorSpace.Gray))
            {
                for (var y = 0; y < height; y++)
                {
                    var src = y * rowBytes;
                    var dst = y * width * 4;
                    for (var x = 0; x < width; x++, dst += 4)
                    {
                        if (n == 3)
                        {
                            var s = src + (x * 3);
                            rgba[dst] = s < data.Length ? data[s] : (byte)0;
                            rgba[dst + 1] = s + 1 < data.Length ? data[s + 1] : (byte)0;
                            rgba[dst + 2] = s + 2 < data.Length ? data[s + 2] : (byte)0;
                        }
                        else
                        {
                            var v = src + x < data.Length ? data[src + x] : (byte)0;
                            rgba[dst] = rgba[dst + 1] = rgba[dst + 2] = v;
                        }

                        rgba[dst + 3] = 255;
                    }
                }

                return rgba;
            }

            // General path, with a cache keyed by the raw sample tuple.
            var cache = new Dictionary<long, int>();
            var comps = new double[n];
            for (var y = 0; y < height; y++)
            {
                var bitPos = (long)y * rowBytes * 8;
                for (var x = 0; x < width; x++)
                {
                    long key = 0;
                    for (var c = 0; c < n; c++)
                    {
                        var raw = ReadSample(data, bitPos, bpc);
                        bitPos += bpc;
                        key = (key << Math.Min(bpc, 16)) | (uint)raw;
                        var lo = decode[2 * c];
                        var hi = decode[(2 * c) + 1];
                        comps[c] = lo + (raw * (hi - lo) / maxValue);
                    }

                    if (n > 4 || bpc > 8 || !cache.TryGetValue(key, out var packed))
                    {
                        cs.ToRgb(comps, out var r, out var g, out var b);
                        packed = (ToByte(r) << 16) | (ToByte(g) << 8) | ToByte(b);
                        if (n <= 4 && bpc <= 8 && cache.Count < 1 << 20)
                        {
                            cache[key] = packed;
                        }
                    }

                    var dst = ((y * width) + x) * 4;
                    rgba[dst] = (byte)(packed >> 16);
                    rgba[dst + 1] = (byte)(packed >> 8);
                    rgba[dst + 2] = (byte)packed;
                    rgba[dst + 3] = 255;
                }
            }

            return rgba;
        }

        private static int ReadSample(byte[] data, long bitPos, int bpc)
        {
            var bytePos = (int)(bitPos >> 3);
            if (bytePos >= data.Length)
            {
                return 0;
            }

            switch (bpc)
            {
                case 8:
                    return data[bytePos];
                case 16:
                    return bytePos + 1 < data.Length ? (data[bytePos] << 8) | data[bytePos + 1] : data[bytePos] << 8;
                default:
                    var shift = 8 - (int)(bitPos & 7) - bpc;
                    return (data[bytePos] >> shift) & ((1 << bpc) - 1);
            }
        }

        private static int ToByte(double v) => v <= 0 ? 0 : v >= 1 ? 255 : (int)((v * 255) + 0.5);

        private static void ApplyColorKey(PdfArray? mask, byte[] data, int width, int height, int bpc, int n, byte[] rgba)
        {
            if (mask == null || mask.Count < n * 2)
            {
                return;
            }

            var ranges = mask.ToNumbers();
            var rowBytes = (int)((((long)width * n * bpc) + 7) / 8);
            for (var y = 0; y < height; y++)
            {
                var bitPos = (long)y * rowBytes * 8;
                for (var x = 0; x < width; x++)
                {
                    var inside = true;
                    for (var c = 0; c < n; c++)
                    {
                        var v = ReadSample(data, bitPos, bpc);
                        bitPos += bpc;
                        inside &= v >= ranges[2 * c] && v <= ranges[(2 * c) + 1];
                    }

                    if (inside)
                    {
                        rgba[(((y * width) + x) * 4) + 3] = 0;
                    }
                }
            }
        }

        private static void ApplyAlpha(PdfStream maskStream, byte[] rgba, int width, int height, PdfDictionary? resources, IJpegDecoder? jpeg, bool stencil)
        {
            byte[] alpha;
            int mw, mh;
            if (stencil)
            {
                var md = maskStream.Dictionary;
                mw = md.GetInt("Width");
                mh = md.GetInt("Height");
                if (mw <= 0 || mh <= 0 || (long)mw * mh > MaxPixels)
                {
                    return;
                }

                var decode = md.GetArray("Decode")?.ToNumbers();
                alpha = UnpackStencil(maskStream.GetData(), mw, mh, decode != null && decode.Length >= 2 && decode[0] > decode[1]);
            }
            else
            {
                // Soft mask: a DeviceGray image whose luminosity is the alpha.
                var gray = Decode(maskStream, resources, jpeg);
                if (gray == null)
                {
                    return;
                }

                mw = gray.Width;
                mh = gray.Height;
                alpha = new byte[mw * mh];
                for (var i = 0; i < alpha.Length; i++)
                {
                    alpha[i] = gray.IsStencil ? gray.Pixels[i] : gray.Pixels[i * 4];
                }
            }

            for (var y = 0; y < height; y++)
            {
                var my = mh == height ? y : (int)((long)y * mh / height);
                for (var x = 0; x < width; x++)
                {
                    var mx = mw == width ? x : (int)((long)x * mw / width);
                    var a = alpha[(my * mw) + mx];
                    var p = (((y * width) + x) * 4) + 3;
                    rgba[p] = (byte)(rgba[p] * a / 255);
                }
            }
        }
    }
}

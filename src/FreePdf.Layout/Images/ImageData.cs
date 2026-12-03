using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using FreePdf.Layout.Writing;

namespace FreePdf.Layout.Images
{
    /// <summary>A JPEG or PNG image, prepared for embedding in a PDF.</summary>
    internal sealed class ImageData
    {
        private ImageData(int width, int height, double dpiX, double dpiY, string dictionary, byte[] data, byte[]? softMask)
        {
            PixelWidth = width;
            PixelHeight = height;
            Dictionary = dictionary;
            Data = data;
            SoftMask = softMask;
            NaturalWidth = width * 72.0 / (dpiX > 1 ? dpiX : 96);
            NaturalHeight = height * 72.0 / (dpiY > 1 ? dpiY : 96);
        }

        public int PixelWidth { get; }

        public int PixelHeight { get; }

        /// <summary>Size in points at the image's own resolution (96 DPI if it does not say).</summary>
        public double NaturalWidth { get; }

        /// <inheritdoc cref="NaturalWidth"/>
        public double NaturalHeight { get; }

        /// <summary>Image dictionary entries other than /Length and /SMask.</summary>
        public string Dictionary { get; }

        public byte[] Data { get; }

        /// <summary>Flate-compressed 8-bit alpha channel, if the image has transparency.</summary>
        public byte[]? SoftMask { get; }

        public static ImageData Load(byte[] bytes)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            if (bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8)
            {
                return Jpeg(bytes);
            }

            if (bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 'P' && bytes[2] == 'N' && bytes[3] == 'G')
            {
                return Png(bytes);
            }

            throw new FormatException("Only JPEG and PNG images are supported.");
        }

        /// <summary>Writes the image (and its soft mask) as object <paramref name="number"/>.</summary>
        public void Write(PdfOutput output, int number)
        {
            var smask = 0;
            if (SoftMask != null)
            {
                smask = output.Reserve();
                output.WriteStream(smask, $"/Type /XObject /Subtype /Image /Width {PixelWidth} /Height {PixelHeight} /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode", SoftMask);
            }

            output.WriteStream(number, "/Type /XObject /Subtype /Image " + Dictionary + (smask != 0 ? $" /SMask {smask} 0 R" : string.Empty), Data);
        }

        private static ImageData Jpeg(byte[] b)
        {
            int width = 0, height = 0, components = 0;
            double dpiX = 0, dpiY = 0;
            var adobe = false;
            var p = 2;
            while (p + 4 <= b.Length)
            {
                if (b[p] != 0xFF)
                {
                    p++;
                    continue;
                }

                var marker = b[p + 1];
                if (marker == 0xFF)
                {
                    p++;
                    continue;
                }

                if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                {
                    p += 2;
                    continue;
                }

                var length = (b[p + 2] << 8) | b[p + 3];
                var seg = p + 4;
                if (marker == 0xE0 && length >= 14 && Encoding.ASCII.GetString(b, seg, 4) == "JFIF" && b[seg + 7] != 0)
                {
                    var unit = b[seg + 7];
                    dpiX = ((b[seg + 8] << 8) | b[seg + 9]) * (unit == 2 ? 2.54 : 1);
                    dpiY = ((b[seg + 10] << 8) | b[seg + 11]) * (unit == 2 ? 2.54 : 1);
                }
                else if (marker == 0xEE && length >= 7 && Encoding.ASCII.GetString(b, seg, 5) == "Adobe")
                {
                    adobe = true;
                }
                else if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC && seg + 6 <= b.Length)
                {
                    height = (b[seg + 1] << 8) | b[seg + 2];
                    width = (b[seg + 3] << 8) | b[seg + 4];
                    components = b[seg + 5];
                    break;
                }

                p += 2 + length;
            }

            if (width <= 0 || height <= 0 || (components != 1 && components != 3 && components != 4))
            {
                throw new FormatException("The JPEG image is damaged or uses an unsupported layout.");
            }

            var space = components == 1 ? "/DeviceGray" : components == 3 ? "/DeviceRGB" : "/DeviceCMYK";
            var decode = components == 4 && adobe ? " /Decode [1 0 1 0 1 0 1 0]" : string.Empty;
            return new ImageData(width, height, dpiX, dpiY, $"/Width {width} /Height {height} /ColorSpace {space} /BitsPerComponent 8 /Filter /DCTDecode{decode}", b, null);
        }

        private static ImageData Png(byte[] b)
        {
            int width = 0, height = 0, depth = 0, colorType = 0, interlace = 0;
            byte[]? palette = null, transparency = null;
            double dpiX = 0, dpiY = 0;
            var idat = new MemoryStream();
            var p = 8;
            while (p + 8 <= b.Length)
            {
                var length = (int)((uint)(b[p] << 24) | (uint)(b[p + 1] << 16) | (uint)(b[p + 2] << 8) | b[p + 3]);
                var type = Encoding.ASCII.GetString(b, p + 4, 4);
                var data = p + 8;
                if (length < 0 || data + length > b.Length)
                {
                    break;
                }

                switch (type)
                {
                    case "IHDR" when length >= 13:
                        width = (int)Be32(b, data);
                        height = (int)Be32(b, data + 4);
                        depth = b[data + 8];
                        colorType = b[data + 9];
                        interlace = b[data + 12];
                        break;
                    case "PLTE":
                        palette = Slice(b, data, length);
                        break;
                    case "tRNS":
                        transparency = Slice(b, data, length);
                        break;
                    case "pHYs" when length >= 9 && b[data + 8] == 1:
                        dpiX = Be32(b, data) * 0.0254;
                        dpiY = Be32(b, data + 4) * 0.0254;
                        break;
                    case "IDAT":
                        idat.Write(b, data, length);
                        break;
                }

                if (type == "IEND")
                {
                    break;
                }

                p = data + length + 4;
            }

            var channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => 0 };
            if (width <= 0 || height <= 0 || channels == 0 || idat.Length == 0 || (colorType == 3 && palette == null)
                || (depth != 1 && depth != 2 && depth != 4 && depth != 8 && depth != 16) || (long)width * height > 100_000_000)
            {
                throw new FormatException("The PNG image is damaged or uses an unsupported layout.");
            }

            var colours = colorType == 0 || colorType == 4 ? 1 : 3;
            var space = colorType == 3 ? $"[/Indexed /DeviceRGB {(palette!.Length / 3) - 1} <{Hex(palette, palette.Length - (palette.Length % 3))}>]"
                : colours == 1 ? "/DeviceGray" : "/DeviceRGB";
            var hasAlpha = colorType == 4 || colorType == 6 || (colorType == 3 && transparency != null);

            if (!hasAlpha && interlace == 0)
            {
                // The PNG data stream is already what /FlateDecode with a PNG predictor expects.
                var mask = string.Empty;
                if (transparency != null && transparency.Length >= 2 * colours)
                {
                    mask = " /Mask [";
                    for (var c = 0; c < colours; c++)
                    {
                        var v = (transparency[2 * c] << 8) | transparency[(2 * c) + 1];
                        mask += $"{v} {v} ";
                    }

                    mask += "]";
                }

                return new ImageData(width, height, dpiX, dpiY,
                    $"/Width {width} /Height {height} /ColorSpace {space} /BitsPerComponent {depth} /Filter /FlateDecode" +
                    $" /DecodeParms <</Predictor 15 /Colors {channels} /BitsPerComponent {depth} /Columns {width}>>{mask}",
                    idat.ToArray(), null);
            }

            var pixels = Decode(Inflate(idat.ToArray()), width, height, depth, channels, interlace != 0);
            var rowBytes = ((width * channels * depth) + 7) / 8;
            if (!hasAlpha)
            {
                return new ImageData(width, height, dpiX, dpiY,
                    $"/Width {width} /Height {height} /ColorSpace {space} /BitsPerComponent {depth} /Filter /FlateDecode",
                    PdfOutput.Deflate(pixels), null);
            }

            var alpha = new byte[width * height];
            byte[] colour;
            if (colorType == 3)
            {
                colour = pixels;
                for (var y = 0; y < height; y++)
                {
                    for (var x = 0; x < width; x++)
                    {
                        var index = Sample(pixels, (y * rowBytes * 8) + (x * depth), depth);
                        alpha[(y * width) + x] = index < transparency!.Length ? transparency[index] : (byte)255;
                    }
                }

                return new ImageData(width, height, dpiX, dpiY,
                    $"/Width {width} /Height {height} /ColorSpace {space} /BitsPerComponent {depth} /Filter /FlateDecode",
                    PdfOutput.Deflate(colour), PdfOutput.Deflate(alpha));
            }

            // Grey+alpha or RGBA, 8 or 16 bits: split into 8-bit colour and alpha.
            var bytesPerSample = depth / 8;
            colour = new byte[width * height * colours];
            for (int i = 0, src = 0, dst = 0; i < width * height; i++)
            {
                for (var c = 0; c < colours; c++, src += bytesPerSample)
                {
                    colour[dst++] = pixels[src];
                }

                alpha[i] = pixels[src];
                src += bytesPerSample;
            }

            return new ImageData(width, height, dpiX, dpiY,
                $"/Width {width} /Height {height} /ColorSpace {space} /BitsPerComponent 8 /Filter /FlateDecode",
                PdfOutput.Deflate(colour), PdfOutput.Deflate(alpha));
        }

        /// <summary>Undoes PNG filtering (and Adam7 interlacing) into packed rows without filter bytes.</summary>
        private static byte[] Decode(byte[] data, int width, int height, int depth, int channels, bool interlaced)
        {
            var bpp = Math.Max(1, channels * depth / 8);
            var rowBytes = ((width * channels * depth) + 7) / 8;
            var output = new byte[rowBytes * height];
            var pos = 0;
            if (!interlaced)
            {
                Unfilter(data, ref pos, rowBytes, height, bpp, (row, y) => Buffer.BlockCopy(row, 0, output, y * rowBytes, rowBytes));
                return output;
            }

            int[] startX = { 0, 4, 0, 2, 0, 1, 0 }, startY = { 0, 0, 4, 0, 2, 0, 1 };
            int[] stepX = { 8, 8, 4, 4, 2, 2, 1 }, stepY = { 8, 8, 8, 4, 4, 2, 2 };
            var bitsPerPixel = channels * depth;
            for (var pass = 0; pass < 7; pass++)
            {
                var pw = (width - startX[pass] + stepX[pass] - 1) / stepX[pass];
                var ph = (height - startY[pass] + stepY[pass] - 1) / stepY[pass];
                if (pw <= 0 || ph <= 0)
                {
                    continue;
                }

                var passRow = ((pw * bitsPerPixel) + 7) / 8;
                var pass1 = pass;
                Unfilter(data, ref pos, passRow, ph, bpp, (row, py) =>
                {
                    var y = startY[pass1] + (py * stepY[pass1]);
                    for (var px = 0; px < pw; px++)
                    {
                        var x = startX[pass1] + (px * stepX[pass1]);
                        for (var bit = 0; bit < bitsPerPixel; bit++)
                        {
                            var srcBit = (px * bitsPerPixel) + bit;
                            var dstBit = (y * rowBytes * 8) + (x * bitsPerPixel) + bit;
                            if ((row[srcBit >> 3] & (0x80 >> (srcBit & 7))) != 0)
                            {
                                output[dstBit >> 3] |= (byte)(0x80 >> (dstBit & 7));
                            }
                        }
                    }
                });
            }

            return output;
        }

        private static void Unfilter(byte[] data, ref int pos, int rowBytes, int rows, int bpp, Action<byte[], int> emit)
        {
            var previous = new byte[rowBytes];
            var row = new byte[rowBytes];
            for (var y = 0; y < rows; y++)
            {
                if (pos + 1 + rowBytes > data.Length)
                {
                    throw new FormatException("The PNG image data is truncated.");
                }

                var filter = data[pos++];
                for (var i = 0; i < rowBytes; i++)
                {
                    int a = i >= bpp ? row[i - bpp] : 0, up = previous[i], c = i >= bpp ? previous[i - bpp] : 0;
                    var x = data[pos + i];
                    row[i] = filter switch
                    {
                        1 => (byte)(x + a),
                        2 => (byte)(x + up),
                        3 => (byte)(x + ((a + up) >> 1)),
                        4 => (byte)(x + Paeth(a, up, c)),
                        _ => x,
                    };
                }

                pos += rowBytes;
                emit(row, y);
                var t = previous;
                previous = row;
                row = t;
            }
        }

        private static int Paeth(int a, int b, int c)
        {
            var p = a + b - c;
            int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        private static int Sample(byte[] data, int bitOffset, int depth)
        {
            if (depth == 8)
            {
                return data[bitOffset >> 3];
            }

            var shift = 8 - depth - (bitOffset & 7);
            return (data[bitOffset >> 3] >> shift) & ((1 << depth) - 1);
        }

        private static byte[] Inflate(byte[] zlib)
        {
            if (zlib.Length < 2)
            {
                throw new FormatException("The PNG image data is empty.");
            }

            using var input = new MemoryStream(zlib, 2, zlib.Length - 2);
            using var inflater = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            inflater.CopyTo(output);
            return output.ToArray();
        }

        private static uint Be32(byte[] b, int o) => ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];

        private static byte[] Slice(byte[] b, int o, int n)
        {
            var r = new byte[n];
            Buffer.BlockCopy(b, o, r, 0, n);
            return r;
        }

        private static string Hex(byte[] b, int n)
        {
            var sb = new StringBuilder(n * 2);
            for (var i = 0; i < n; i++)
            {
                sb.Append(b[i].ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }
    }
}

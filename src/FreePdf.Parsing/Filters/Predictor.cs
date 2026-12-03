using System;

namespace FreePdf.Parsing.Filters
{
    /// <summary>PNG (10-15) and TIFF (2) predictors for Flate/LZW.</summary>
    internal static class Predictor
    {
        public static byte[] Apply(byte[] data, PdfDictionary? parms)
        {
            if (parms == null)
            {
                return data;
            }

            var predictor = parms.GetInt("Predictor", 1);
            if (predictor <= 1)
            {
                return data;
            }

            var colors = Math.Max(1, parms.GetInt("Colors", 1));
            var bpc = Math.Max(1, parms.GetInt("BitsPerComponent", 8));
            var columns = Math.Max(1, parms.GetInt("Columns", 1));
            var bytesPerPixel = Math.Max(1, ((colors * bpc) + 7) / 8);
            var rowBytes = ((colors * bpc * columns) + 7) / 8;

            return predictor == 2 ? Tiff(data, rowBytes, colors, bpc) : Png(data, rowBytes, bytesPerPixel);
        }

        private static byte[] Png(byte[] data, int rowBytes, int bpp)
        {
            var rows = data.Length / (rowBytes + 1);
            var output = new byte[rows * rowBytes];
            var prev = new byte[rowBytes];
            for (var r = 0; r < rows; r++)
            {
                var src = r * (rowBytes + 1);
                var type = data[src];
                src++;
                var dst = r * rowBytes;
                for (var i = 0; i < rowBytes; i++)
                {
                    var raw = data[src + i];
                    var left = i >= bpp ? output[dst + i - bpp] : 0;
                    var up = prev[i];
                    var upLeft = i >= bpp ? prev[i - bpp] : 0;
                    int value;
                    switch (type)
                    {
                        case 1: value = raw + left; break;
                        case 2: value = raw + up; break;
                        case 3: value = raw + ((left + up) >> 1); break;
                        case 4: value = raw + Paeth(left, up, upLeft); break;
                        default: value = raw; break;
                    }

                    output[dst + i] = (byte)value;
                }

                Buffer.BlockCopy(output, dst, prev, 0, rowBytes);
            }

            return output;
        }

        private static int Paeth(int a, int b, int c)
        {
            var p = a + b - c;
            var pa = Math.Abs(p - a);
            var pb = Math.Abs(p - b);
            var pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        private static byte[] Tiff(byte[] data, int rowBytes, int colors, int bpc)
        {
            var output = (byte[])data.Clone();
            if (bpc != 8)
            {
                // Only 8-bit TIFF prediction is common; others are passed through.
                return output;
            }

            for (var row = 0; row + rowBytes <= output.Length; row += rowBytes)
            {
                for (var i = colors; i < rowBytes; i++)
                {
                    output[row + i] = (byte)(output[row + i] + output[row + i - colors]);
                }
            }

            return output;
        }
    }
}

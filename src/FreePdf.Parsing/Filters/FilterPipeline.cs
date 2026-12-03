using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace FreePdf.Parsing.Filters
{
    /// <summary>Applies a stream's /Filter chain. Image codecs are left for the image decoder.</summary>
    internal static class FilterPipeline
    {
        /// <summary>Upper bound on decoded size, to defuse decompression bombs.</summary>
        public const int MaxDecodedBytes = 512 * 1024 * 1024;

        private static readonly HashSet<string> ImageFilters = new HashSet<string>(StringComparer.Ordinal)
        {
            "DCTDecode", "DCT", "JPXDecode", "JBIG2Decode", "CCITTFaxDecode", "CCF",
        };

        public static byte[] Decode(PdfStream stream, out string? imageFilter, out PdfDictionary? imageParams)
            => Decode(stream.RawData, stream.Dictionary, out imageFilter, out imageParams);

        public static byte[] Decode(byte[] data, PdfDictionary dict, out string? imageFilter, out PdfDictionary? imageParams)
        {
            imageFilter = null;
            imageParams = null;
            var filterObj = dict.Get("Filter", "F");
            var parmsObj = dict.Get("DecodeParms", "DP");

            var filters = new List<string>();
            var parms = new List<PdfDictionary?>();
            if (filterObj is PdfName single)
            {
                filters.Add(single.Value);
                parms.Add(parmsObj as PdfDictionary ?? (parmsObj is PdfArray pa && pa.Count > 0 ? pa[0] as PdfDictionary : null));
            }
            else if (filterObj is PdfArray array)
            {
                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is PdfName n)
                    {
                        filters.Add(n.Value);
                        parms.Add(parmsObj is PdfArray pa && pa.Count > i ? pa[i] as PdfDictionary : (i == 0 ? parmsObj as PdfDictionary : null));
                    }
                }
            }

            for (var i = 0; i < filters.Count; i++)
            {
                var name = filters[i];
                if (ImageFilters.Contains(name))
                {
                    imageFilter = Normalise(name);
                    imageParams = parms[i];
                    return data;
                }

                data = Apply(name, data, parms[i]);
            }

            return data;
        }

        private static string Normalise(string name) => name switch
        {
            "DCT" => "DCTDecode",
            "CCF" => "CCITTFaxDecode",
            _ => name,
        };

        private static byte[] Apply(string name, byte[] data, PdfDictionary? parms)
        {
            switch (name)
            {
                case "FlateDecode":
                case "Fl":
                    return Predictor.Apply(Inflate(data), parms);
                case "LZWDecode":
                case "LZW":
                    return Predictor.Apply(Lzw.Decode(data, parms?.GetInt("EarlyChange", 1) ?? 1), parms);
                case "ASCIIHexDecode":
                case "AHx":
                    return AsciiHex(data);
                case "ASCII85Decode":
                case "A85":
                    return Ascii85(data);
                case "RunLengthDecode":
                case "RL":
                    return RunLength(data);
                case "Crypt":
                    // Identity crypt filter (anything else is handled by the security handler).
                    return data;
                default:
                    // Unknown filter: pass through so callers can still try.
                    return data;
            }
        }

        /// <summary>zlib/deflate, tolerating a missing header and truncated or corrupt data.</summary>
        public static byte[] Inflate(byte[] data)
        {
            if (data.Length == 0)
            {
                return data;
            }

            var offset = 0;
            if (data.Length >= 2 && (data[0] & 0x0F) == 8 && ((data[0] << 8) | data[1]) % 31 == 0)
            {
                offset = 2;
            }

            var output = new MemoryStream(data.Length * 4);
            try
            {
                using var input = new MemoryStream(data, offset, data.Length - offset, false);
                using var deflate = new DeflateStream(input, CompressionMode.Decompress);
                var buffer = new byte[16384];
                int read;
                while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, read);
                    if (output.Length > MaxDecodedBytes)
                    {
                        break;
                    }
                }
            }
            catch (InvalidDataException)
            {
                // Keep what was decoded before the corruption.
            }
            catch (IOException)
            {
            }

            return output.ToArray();
        }

        private static byte[] AsciiHex(byte[] data)
        {
            var result = new List<byte>(data.Length / 2);
            var high = -1;
            foreach (var c in data)
            {
                if (c == '>')
                {
                    break;
                }

                if (!IO.Lexer.IsHex(c))
                {
                    continue;
                }

                var v = IO.Lexer.HexValue(c);
                if (high < 0)
                {
                    high = v;
                }
                else
                {
                    result.Add((byte)((high << 4) | v));
                    high = -1;
                }
            }

            if (high >= 0)
            {
                result.Add((byte)(high << 4));
            }

            return result.ToArray();
        }

        private static byte[] Ascii85(byte[] data)
        {
            var result = new List<byte>(data.Length);
            var group = new int[5];
            var n = 0;
            var i = 0;
            if (data.Length >= 2 && data[0] == '<' && data[1] == '~')
            {
                i = 2;
            }

            for (; i < data.Length; i++)
            {
                var c = data[i];
                if (c == '~')
                {
                    break;
                }

                if (c == 'z' && n == 0)
                {
                    result.Add(0);
                    result.Add(0);
                    result.Add(0);
                    result.Add(0);
                    continue;
                }

                if (c < '!' || c > 'u')
                {
                    continue;
                }

                group[n++] = c - '!';
                if (n == 5)
                {
                    var value = 0u;
                    for (var k = 0; k < 5; k++)
                    {
                        value = (value * 85) + (uint)group[k];
                    }

                    result.Add((byte)(value >> 24));
                    result.Add((byte)(value >> 16));
                    result.Add((byte)(value >> 8));
                    result.Add((byte)value);
                    n = 0;
                }
            }

            if (n > 1)
            {
                for (var k = n; k < 5; k++)
                {
                    group[k] = 84;
                }

                var value = 0u;
                for (var k = 0; k < 5; k++)
                {
                    value = (value * 85) + (uint)group[k];
                }

                for (var k = 0; k < n - 1; k++)
                {
                    result.Add((byte)(value >> (24 - (8 * k))));
                }
            }

            return result.ToArray();
        }

        private static byte[] RunLength(byte[] data)
        {
            var result = new List<byte>(data.Length * 2);
            var i = 0;
            while (i < data.Length)
            {
                int length = data[i++];
                if (length == 128)
                {
                    break;
                }

                if (length < 128)
                {
                    for (var k = 0; k <= length && i < data.Length; k++)
                    {
                        result.Add(data[i++]);
                    }
                }
                else if (i < data.Length)
                {
                    var b = data[i++];
                    for (var k = 0; k < 257 - length; k++)
                    {
                        result.Add(b);
                    }
                }
            }

            return result.ToArray();
        }
    }
}

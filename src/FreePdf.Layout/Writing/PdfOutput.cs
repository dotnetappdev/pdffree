using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace FreePdf.Layout.Writing
{
    /// <summary>Writes PDF objects to a stream and finishes the file with an xref table.</summary>
    internal sealed class PdfOutput
    {
        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);
        private readonly Stream _stream;
        private readonly List<long> _offsets = new List<long>();
        private readonly PdfEncryptor? _encryptor;
        private long _position;

        public PdfOutput(Stream stream, PdfEncryptor? encryptor = null)
        {
            _stream = stream;
            _encryptor = encryptor;
            Write("%PDF-1.7\n");
            WriteBytes(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' });
        }

        /// <summary>Allocates an object number to be written later.</summary>
        public int Reserve()
        {
            _offsets.Add(-1);
            return _offsets.Count;
        }

        public void WriteObject(int number, string body)
        {
            Begin(number);
            Write(_encryptor == null ? body : _encryptor.EncryptStrings(body, number));
            Write("\nendobj\n");
        }

        /// <summary>Writes a stream object; <paramref name="dictionary"/> is the dictionary's contents without /Length.</summary>
        public void WriteStream(int number, string dictionary, byte[] data)
        {
            if (_encryptor != null)
            {
                dictionary = _encryptor.EncryptStrings(dictionary, number);
                data = _encryptor.Encrypt(data, number);
            }

            Begin(number);
            Write($"<<{dictionary} /Length {data.Length}>>\nstream\n");
            WriteBytes(data);
            Write("\nendstream\nendobj\n");
        }

        public void Finish(int catalog, int info, byte[] id)
        {
            var encrypt = string.Empty;
            if (_encryptor != null)
            {
                // The encryption dictionary itself is never encrypted, and the file key depends on this /ID.
                var number = Reserve();
                Begin(number);
                Write(_encryptor.Dictionary);
                Write("\nendobj\n");
                encrypt = $" /Encrypt {number} 0 R";
                id = _encryptor.Id;
            }

            var xref = _position;
            var sb = new StringBuilder();
            sb.Append("xref\n0 ").Append(_offsets.Count + 1).Append("\n0000000000 65535 f \n");
            foreach (var offset in _offsets)
            {
                if (offset < 0)
                {
                    throw new InvalidOperationException("A reserved PDF object was never written.");
                }

                sb.Append(offset.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
            }

            var hex = HexString(id);
            sb.Append($"trailer\n<</Size {_offsets.Count + 1} /Root {catalog} 0 R /Info {info} 0 R{encrypt} /ID [{hex} {hex}]>>\nstartxref\n{xref}\n%%EOF\n");
            Write(sb.ToString());
            _stream.Flush();
        }

        /// <summary>zlib-wrapped deflate, as /FlateDecode expects.</summary>
        public static byte[] Deflate(byte[] data)
        {
            using var ms = new MemoryStream();
            ms.WriteByte(0x78);
            ms.WriteByte(0x9C);
            using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            {
                deflate.Write(data, 0, data.Length);
            }

            uint a = 1, b = 0;
            foreach (var x in data)
            {
                a = (a + x) % 65521;
                b = (b + a) % 65521;
            }

            var adler = (b << 16) | a;
            ms.WriteByte((byte)(adler >> 24));
            ms.WriteByte((byte)(adler >> 16));
            ms.WriteByte((byte)(adler >> 8));
            ms.WriteByte((byte)adler);
            return ms.ToArray();
        }

        /// <summary>A PDF text string: literal for ASCII, UTF-16BE hex otherwise.</summary>
        public static string TextString(string text)
        {
            var ascii = true;
            foreach (var c in text)
            {
                if (c < 32 || c > 126)
                {
                    ascii = false;
                    break;
                }
            }

            if (ascii)
            {
                return "(" + text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)") + ")";
            }

            var bytes = new byte[2 + (text.Length * 2)];
            bytes[0] = 0xFE;
            bytes[1] = 0xFF;
            Encoding.BigEndianUnicode.GetBytes(text, 0, text.Length, bytes, 2);
            return HexString(bytes);
        }

        public static string HexString(byte[] bytes)
        {
            var sb = new StringBuilder((bytes.Length * 2) + 2).Append('<');
            foreach (var b in bytes)
            {
                sb.Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }

            return sb.Append('>').ToString();
        }

        /// <summary>A name object with characters outside the regular set escaped.</summary>
        public static string Name(string name)
        {
            var sb = new StringBuilder("/");
            foreach (var b in Encoding.UTF8.GetBytes(name))
            {
                if (b > 32 && b < 127 && "()<>[]{}/%#".IndexOf((char)b) < 0)
                {
                    sb.Append((char)b);
                }
                else
                {
                    sb.Append('#').Append(b.ToString("X2", CultureInfo.InvariantCulture));
                }
            }

            return sb.ToString();
        }

        public static string Date(DateTimeOffset date)
        {
            var offset = date.Offset;
            var sign = offset < TimeSpan.Zero ? "-" : "+";
            offset = offset.Duration();
            return "(D:" + date.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + sign + offset.Hours.ToString("00", CultureInfo.InvariantCulture) + "'" + offset.Minutes.ToString("00", CultureInfo.InvariantCulture) + "')";
        }

        private void Begin(int number)
        {
            if (number < 1 || number > _offsets.Count || _offsets[number - 1] >= 0)
            {
                throw new InvalidOperationException($"PDF object {number} was not reserved or was written twice.");
            }

            _offsets[number - 1] = _position;
            Write($"{number} 0 obj\n");
        }

        private void Write(string s) => WriteBytes(Latin1.GetBytes(s));

        private void WriteBytes(byte[] bytes)
        {
            _stream.Write(bytes, 0, bytes.Length);
            _position += bytes.Length;
        }
    }
}

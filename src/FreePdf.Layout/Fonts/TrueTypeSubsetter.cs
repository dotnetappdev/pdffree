using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FreePdf.Layout.Fonts
{
    /// <summary>
    /// Builds a smaller TrueType font that keeps only the glyphs a document uses. Glyph IDs stay the
    /// same (unused glyphs become empty), so the PDF can use glyph IDs as CIDs directly.
    /// </summary>
    internal static class TrueTypeSubsetter
    {
        private static readonly string[] KeptTables = { "cvt ", "fpgm", "head", "hhea", "hmtx", "maxp", "name", "OS/2", "prep" };

        public static byte[] Subset(TrueTypeFile font, IEnumerable<int> glyphIds)
        {
            var keep = new SortedSet<int> { 0 };
            var queue = new Queue<int>(glyphIds.Where(g => g > 0 && g < font.GlyphCount));
            while (queue.Count > 0)
            {
                var g = queue.Dequeue();
                if (!keep.Add(g))
                {
                    continue;
                }

                foreach (var component in Components(font, g))
                {
                    if (component < font.GlyphCount && !keep.Contains(component))
                    {
                        queue.Enqueue(component);
                    }
                }
            }

            // glyf and loca: copy kept glyphs, leave the others empty. Long offsets throughout.
            var glyf = new MemoryStream();
            var loca = new byte[(font.GlyphCount + 1) * 4];
            for (var g = 0; g < font.GlyphCount; g++)
            {
                WriteU32(loca, g * 4, (uint)glyf.Length);
                if (keep.Contains(g))
                {
                    var (offset, length) = font.GlyphLocation(g);
                    glyf.Write(font.Data, offset, length);
                    while (glyf.Length % 4 != 0)
                    {
                        glyf.WriteByte(0);
                    }
                }
            }

            WriteU32(loca, font.GlyphCount * 4, (uint)glyf.Length);

            var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
            {
                ["glyf"] = glyf.ToArray(),
                ["loca"] = loca,
                ["post"] = Post(font),
            };

            foreach (var tag in KeptTables)
            {
                if (font.TryGetTable(tag, out var offset, out var length))
                {
                    var copy = new byte[length];
                    Buffer.BlockCopy(font.Data, offset, copy, 0, length);
                    tables[tag] = copy;
                }
            }

            var head = tables["head"];
            WriteU32(head, 8, 0);            // checkSumAdjustment, set below
            head[50] = 0;
            head[51] = 1;                    // indexToLocFormat = long

            return Assemble(tables);
        }

        /// <summary>The glyphs a composite glyph is built from.</summary>
        private static IEnumerable<int> Components(TrueTypeFile font, int glyphId)
        {
            var (offset, length) = font.GlyphLocation(glyphId);
            if (length < 10 || font.S16(offset) >= 0)
            {
                yield break;
            }

            var p = offset + 10;
            var end = offset + length;
            while (p + 4 <= end)
            {
                var flags = font.U16(p);
                yield return font.U16(p + 2);
                p += 4 + ((flags & 1) != 0 ? 4 : 2);
                p += (flags & 8) != 0 ? 2 : (flags & 0x40) != 0 ? 4 : (flags & 0x80) != 0 ? 8 : 0;
                if ((flags & 0x20) == 0)
                {
                    yield break;
                }
            }
        }

        /// <summary>A format 3 post table: metrics without glyph names.</summary>
        private static byte[] Post(TrueTypeFile font)
        {
            var post = new byte[32];
            if (font.TryGetTable("post", out var offset, out var length) && length >= 32)
            {
                Buffer.BlockCopy(font.Data, offset, post, 0, 32);
            }

            WriteU32(post, 0, 0x00030000);
            return post;
        }

        private static byte[] Assemble(SortedDictionary<string, byte[]> tables)
        {
            var count = tables.Count;
            var entrySelector = 0;
            while ((1 << (entrySelector + 1)) <= count)
            {
                entrySelector++;
            }

            var searchRange = (1 << entrySelector) * 16;
            var header = new byte[12 + (16 * count)];
            WriteU32(header, 0, 0x00010000);
            WriteU16(header, 4, count);
            WriteU16(header, 6, searchRange);
            WriteU16(header, 8, entrySelector);
            WriteU16(header, 10, (count * 16) - searchRange);

            var body = new MemoryStream();
            var offset = header.Length;
            var i = 0;
            var headAt = 0;
            foreach (var pair in tables)
            {
                var r = 12 + (i++ * 16);
                for (var c = 0; c < 4; c++)
                {
                    header[r + c] = (byte)pair.Key[c];
                }

                WriteU32(header, r + 4, Checksum(pair.Value));
                WriteU32(header, r + 8, (uint)(offset + body.Length));
                WriteU32(header, r + 12, (uint)pair.Value.Length);
                if (pair.Key == "head")
                {
                    headAt = (int)(offset + body.Length);
                }

                body.Write(pair.Value, 0, pair.Value.Length);
                while (body.Length % 4 != 0)
                {
                    body.WriteByte(0);
                }
            }

            var result = new byte[header.Length + body.Length];
            Buffer.BlockCopy(header, 0, result, 0, header.Length);
            Buffer.BlockCopy(body.ToArray(), 0, result, header.Length, (int)body.Length);
            WriteU32(result, headAt + 8, unchecked(0xB1B0AFBA - Checksum(result)));
            return result;
        }

        private static uint Checksum(byte[] data)
        {
            uint sum = 0;
            for (var i = 0; i < data.Length; i += 4)
            {
                uint v = 0;
                for (var k = 0; k < 4; k++)
                {
                    v = (v << 8) | (i + k < data.Length ? data[i + k] : (byte)0);
                }

                sum = unchecked(sum + v);
            }

            return sum;
        }

        private static void WriteU16(byte[] d, int o, int v)
        {
            d[o] = (byte)(v >> 8);
            d[o + 1] = (byte)v;
        }

        private static void WriteU32(byte[] d, int o, uint v)
        {
            d[o] = (byte)(v >> 24);
            d[o + 1] = (byte)(v >> 16);
            d[o + 2] = (byte)(v >> 8);
            d[o + 3] = (byte)v;
        }
    }
}

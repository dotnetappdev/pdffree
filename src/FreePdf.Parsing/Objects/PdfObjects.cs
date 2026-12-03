using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FreePdf.Parsing
{
    /// <summary>Resolves indirect references. Implemented by <see cref="PdfReader"/>.</summary>
    public interface IPdfResolver
    {
        /// <summary>Returns the object an indirect reference points to, or <see cref="PdfNull.Instance"/>.</summary>
        PdfObject Resolve(PdfReference reference);
    }

    /// <summary>Base type of every PDF object.</summary>
    public abstract class PdfObject
    {
    }

    /// <summary>The null object.</summary>
    public sealed class PdfNull : PdfObject
    {
        private PdfNull()
        {
        }

        /// <summary>The single instance.</summary>
        public static PdfNull Instance { get; } = new PdfNull();

        /// <inheritdoc />
        public override string ToString() => "null";
    }

    /// <summary>A boolean.</summary>
    public sealed class PdfBoolean : PdfObject
    {
        private PdfBoolean(bool value) => Value = value;

        /// <summary>true.</summary>
        public static PdfBoolean True { get; } = new PdfBoolean(true);

        /// <summary>false.</summary>
        public static PdfBoolean False { get; } = new PdfBoolean(false);

        /// <summary>The value.</summary>
        public bool Value { get; }

        /// <summary>Returns the shared instance for a value.</summary>
        public static PdfBoolean Get(bool value) => value ? True : False;

        /// <inheritdoc />
        public override string ToString() => Value ? "true" : "false";
    }

    /// <summary>An integer or real number.</summary>
    public sealed class PdfNumber : PdfObject
    {
        /// <summary>Creates a number.</summary>
        public PdfNumber(double value, bool isInteger)
        {
            Value = value;
            IsInteger = isInteger;
        }

        /// <summary>The value.</summary>
        public double Value { get; }

        /// <summary>Whether it was written as an integer.</summary>
        public bool IsInteger { get; }

        /// <summary>The value as an int, clamped.</summary>
        public int IntValue => Value >= int.MaxValue ? int.MaxValue : Value <= int.MinValue ? int.MinValue : (int)Value;

        /// <inheritdoc />
        public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A string; bytes are kept as-is (after decryption).</summary>
    public sealed class PdfString : PdfObject
    {
        /// <summary>Creates a string.</summary>
        public PdfString(byte[] bytes, bool isHex = false)
        {
            Bytes = bytes;
            IsHex = isHex;
        }

        /// <summary>The raw bytes.</summary>
        public byte[] Bytes { get; internal set; }

        /// <summary>Whether it was written in hex form.</summary>
        public bool IsHex { get; }

        /// <summary>Decodes a text string (UTF-16BE or UTF-8 with BOM, otherwise PDFDocEncoding).</summary>
        public string ToText()
        {
            var b = Bytes;
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF)
            {
                return Encoding.BigEndianUnicode.GetString(b, 2, (b.Length - 2) & ~1);
            }

            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE)
            {
                return Encoding.Unicode.GetString(b, 2, (b.Length - 2) & ~1);
            }

            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(b, 3, b.Length - 3);
            }

            var chars = new char[b.Length];
            for (var i = 0; i < b.Length; i++)
            {
                chars[i] = Fonts.EncodingTables.PdfDoc[b[i]];
            }

            return new string(chars);
        }

        /// <summary>The bytes as Latin-1 characters.</summary>
        public string ToLatin1()
        {
            var chars = new char[Bytes.Length];
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = (char)Bytes[i];
            }

            return new string(chars);
        }

        /// <inheritdoc />
        public override string ToString() => "(" + ToText() + ")";
    }

    /// <summary>A name. Instances are interned, so names can be compared by reference.</summary>
    public sealed class PdfName : PdfObject
    {
        private static readonly ConcurrentDictionary<string, PdfName> Interned = new ConcurrentDictionary<string, PdfName>(StringComparer.Ordinal);

        private PdfName(string value) => Value = value;

        /// <summary>The name without the leading slash.</summary>
        public string Value { get; }

        /// <summary>Returns the interned name.</summary>
        public static PdfName Get(string value) => Interned.GetOrAdd(value, v => new PdfName(v));

        /// <inheritdoc />
        public override string ToString() => "/" + Value;
    }

    /// <summary>An array. Indexing resolves indirect references.</summary>
    public sealed class PdfArray : PdfObject, IReadOnlyList<PdfObject>
    {
        private readonly List<PdfObject> _items;

        /// <summary>Creates an array.</summary>
        public PdfArray(List<PdfObject> items, IPdfResolver? resolver = null)
        {
            _items = items;
            Resolver = resolver;
        }

        /// <summary>Creates an array from items.</summary>
        public PdfArray(params PdfObject[] items)
            : this(new List<PdfObject>(items))
        {
        }

        /// <summary>Resolver used to follow references.</summary>
        public IPdfResolver? Resolver { get; internal set; }

        /// <inheritdoc />
        public int Count => _items.Count;

        /// <summary>The item at <paramref name="index"/> with references resolved.</summary>
        public PdfObject this[int index] => Resolve(_items[index]);

        /// <summary>The raw item (references not resolved).</summary>
        public PdfObject GetRaw(int index) => _items[index];

        /// <summary>The item as a number, or <paramref name="fallback"/>.</summary>
        public double GetNumber(int index, double fallback = 0)
            => index < _items.Count && this[index] is PdfNumber n ? n.Value : fallback;

        /// <summary>All items as numbers (non-numbers become 0).</summary>
        public double[] ToNumbers()
        {
            var result = new double[_items.Count];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = GetNumber(i);
            }

            return result;
        }

        /// <inheritdoc />
        public IEnumerator<PdfObject> GetEnumerator()
        {
            for (var i = 0; i < _items.Count; i++)
            {
                yield return this[i];
            }
        }

        /// <inheritdoc />
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        internal List<PdfObject> RawItems => _items;

        private PdfObject Resolve(PdfObject o) => o is PdfReference r && Resolver != null ? Resolver.Resolve(r) : o;
    }

    /// <summary>A dictionary. Getters resolve indirect references.</summary>
    public sealed class PdfDictionary : PdfObject
    {
        private readonly Dictionary<PdfName, PdfObject> _items;

        /// <summary>Creates a dictionary.</summary>
        public PdfDictionary(Dictionary<PdfName, PdfObject>? items = null, IPdfResolver? resolver = null)
        {
            _items = items ?? new Dictionary<PdfName, PdfObject>();
            Resolver = resolver;
        }

        /// <summary>Resolver used to follow references.</summary>
        public IPdfResolver? Resolver { get; internal set; }

        /// <summary>Number of entries.</summary>
        public int Count => _items.Count;

        /// <summary>The keys.</summary>
        public IEnumerable<PdfName> Keys => _items.Keys;

        /// <summary>Whether the key is present.</summary>
        public bool ContainsKey(string key) => _items.ContainsKey(PdfName.Get(key));

        /// <summary>The value with references resolved, or null when absent.</summary>
        public PdfObject? Get(string key) => Get(PdfName.Get(key));

        /// <summary>The value with references resolved, or null when absent.</summary>
        public PdfObject? Get(PdfName key)
        {
            if (!_items.TryGetValue(key, out var value))
            {
                return null;
            }

            var resolved = value is PdfReference r && Resolver != null ? Resolver.Resolve(r) : value;
            return resolved is PdfNull ? null : resolved;
        }

        /// <summary>The raw value (references not resolved), or null.</summary>
        public PdfObject? GetRaw(string key) => _items.TryGetValue(PdfName.Get(key), out var v) ? v : null;

        /// <summary>Sets a value.</summary>
        public void Set(string key, PdfObject value) => _items[PdfName.Get(key)] = value;

        /// <summary>The value if it is a dictionary (a stream's dictionary counts).</summary>
        public PdfDictionary? GetDictionary(string key) => Get(key) switch
        {
            PdfDictionary d => d,
            PdfStream s => s.Dictionary,
            _ => null,
        };

        /// <summary>The value if it is an array.</summary>
        public PdfArray? GetArray(string key) => Get(key) as PdfArray;

        /// <summary>The value if it is a stream.</summary>
        public PdfStream? GetStream(string key) => Get(key) as PdfStream;

        /// <summary>The value if it is a name.</summary>
        public string? GetName(string key) => (Get(key) as PdfName)?.Value;

        /// <summary>The value as text if it is a string.</summary>
        public string? GetText(string key) => (Get(key) as PdfString)?.ToText();

        /// <summary>The value as a number, or <paramref name="fallback"/>.</summary>
        public double GetNumber(string key, double fallback = 0) => Get(key) is PdfNumber n ? n.Value : fallback;

        /// <summary>The value as an int, or <paramref name="fallback"/>.</summary>
        public int GetInt(string key, int fallback = 0) => Get(key) is PdfNumber n ? n.IntValue : fallback;

        /// <summary>The value as a bool, or <paramref name="fallback"/>.</summary>
        public bool GetBool(string key, bool fallback = false) => Get(key) is PdfBoolean b ? b.Value : fallback;

        /// <summary>Looks up a key under either of two names (full and abbreviated, as in inline images).</summary>
        public PdfObject? Get(string key, string abbreviation) => Get(key) ?? Get(abbreviation);

        internal Dictionary<PdfName, PdfObject> RawItems => _items;
    }

    /// <summary>A stream: a dictionary plus (possibly encoded) data.</summary>
    public sealed class PdfStream : PdfObject
    {
        private byte[]? _decoded;

        /// <summary>Creates a stream.</summary>
        public PdfStream(PdfDictionary dictionary, byte[] rawData)
        {
            Dictionary = dictionary;
            RawData = rawData;
        }

        /// <summary>The stream dictionary.</summary>
        public PdfDictionary Dictionary { get; }

        /// <summary>The data as stored in the file (after decryption, before filters).</summary>
        public byte[] RawData { get; internal set; }

        /// <summary>
        /// Data with all filters applied except image codecs (DCT, JPX, JBIG2, CCITT), which are left for the
        /// image decoder. Decoding errors are tolerated: the data decoded so far is returned.
        /// </summary>
        public byte[] GetData()
        {
            if (_decoded == null)
            {
                _decoded = Filters.FilterPipeline.Decode(this, out _, out _);
            }

            return _decoded;
        }

        /// <summary>Like <see cref="GetData()"/>, also reporting the image filter left undecoded, if any.</summary>
        public byte[] GetData(out string? imageFilter, out PdfDictionary? imageFilterParams)
            => Filters.FilterPipeline.Decode(this, out imageFilter, out imageFilterParams);
    }

    /// <summary>An indirect reference "n g R".</summary>
    public sealed class PdfReference : PdfObject, IEquatable<PdfReference>
    {
        /// <summary>Creates a reference.</summary>
        public PdfReference(int number, int generation)
        {
            Number = number;
            Generation = generation;
        }

        /// <summary>Object number.</summary>
        public int Number { get; }

        /// <summary>Generation number.</summary>
        public int Generation { get; }

        /// <inheritdoc />
        public bool Equals(PdfReference? other) => other != null && other.Number == Number && other.Generation == Generation;

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as PdfReference);

        /// <inheritdoc />
        public override int GetHashCode() => (Number * 397) ^ Generation;

        /// <inheritdoc />
        public override string ToString() => $"{Number} {Generation} R";
    }
}

using System;
using System.Collections.Generic;
using FreePdf.Parsing.IO;
using FreePdf.Parsing.Security;

namespace FreePdf.Parsing
{
    /// <summary>
    /// Reads a PDF file: cross-reference data (tables, streams, hybrid files and incremental updates),
    /// compressed object streams, encryption and the page tree. Damaged files are repaired by scanning
    /// for objects. All members are thread-safe.
    /// </summary>
    public sealed class PdfReader : IPdfResolver
    {
        private const int MaxPages = 1_000_000;
        private readonly byte[] _data;
        private readonly object _sync = new object();
        private readonly Dictionary<int, XrefEntry> _xref = new Dictionary<int, XrefEntry>();
        private readonly Dictionary<int, PdfObject> _cache = new Dictionary<int, PdfObject>();
        private readonly Dictionary<int, int[]> _objectStreamOffsets = new Dictionary<int, int[]>();
        private readonly HashSet<int> _resolving = new HashSet<int>();
        private PdfDictionary _trailer = new PdfDictionary();
        private StandardSecurityHandler? _security;
        private int _encryptObjectNumber = -1;
        private int _headerOffset;
        private bool _scanned;
        private List<PdfPageObject>? _pages;

        private PdfReader(byte[] data)
        {
            _data = data;
        }

        /// <summary>The trailer dictionary.</summary>
        public PdfDictionary Trailer => _trailer;

        /// <summary>The document catalog.</summary>
        public PdfDictionary Catalog { get; private set; } = new PdfDictionary();

        /// <summary>The document information dictionary, if any.</summary>
        public PdfDictionary? Info => _trailer.GetDictionary("Info");

        /// <summary>Whether the file is encrypted.</summary>
        public bool IsEncrypted => _security != null;

        /// <summary>Whether the cross-reference data was damaged and the file was repaired by scanning.</summary>
        public bool WasRepaired { get; private set; }

        /// <summary>The PDF version from the header (for example "1.7"), or empty.</summary>
        public string Version { get; private set; } = string.Empty;

        /// <summary>The pages in order.</summary>
        public IReadOnlyList<PdfPageObject> Pages
        {
            get
            {
                lock (_sync)
                {
                    return _pages ??= LoadPages();
                }
            }
        }

        /// <summary>Opens a document.</summary>
        /// <exception cref="PdfFormatException">The data is not a readable PDF.</exception>
        /// <exception cref="PdfPasswordException">The document is encrypted and the password is missing or wrong.</exception>
        public static PdfReader Open(byte[] data, string? password = null)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            var reader = new PdfReader(data);
            reader.Load(password);
            return reader;
        }

        /// <inheritdoc />
        public PdfObject Resolve(PdfReference reference) => GetObject(reference.Number);

        /// <summary>Returns an indirect object by number (generation is ignored), or <see cref="PdfNull.Instance"/>.</summary>
        public PdfObject GetObject(int number)
        {
            lock (_sync)
            {
                if (_cache.TryGetValue(number, out var cached))
                {
                    return cached;
                }

                if (!_resolving.Add(number))
                {
                    // Reference cycle while loading (for example a stream Length pointing at itself).
                    return PdfNull.Instance;
                }

                try
                {
                    var obj = LoadObject(number);
                    _cache[number] = obj;
                    return obj;
                }
                finally
                {
                    _resolving.Remove(number);
                }
            }
        }

        private void Load(string? password)
        {
            _headerOffset = FindHeader();
            if (_headerOffset >= 0)
            {
                var lexer = new Lexer(_data, _headerOffset + 5, Math.Min(_data.Length, _headerOffset + 12));
                var t = lexer.Next();
                Version = t.Type == TokenType.Real || t.Type == TokenType.Integer ? t.Number.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
            }
            else
            {
                _headerOffset = 0;
            }

            var ok = false;
            try
            {
                ok = ReadCrossReferences() && _trailer.GetRaw("Root") != null;
            }
            catch (Exception ex) when (!(ex is PdfPasswordException))
            {
                ok = false;
            }

            if (ok)
            {
                // Make sure the xref actually points at objects; otherwise rebuild.
                SetUpSecurity(password);
                ok = _trailer.GetDictionary("Root") != null;
            }

            if (!ok)
            {
                Repair();
                SetUpSecurity(password);
            }

            var root = _trailer.GetDictionary("Root");
            if (root == null)
            {
                root = FindCatalogByScanning();
            }

            if (root == null)
            {
                throw new PdfFormatException("The data is not a readable PDF (no document catalog found).");
            }

            Catalog = root;
        }

        private void SetUpSecurity(string? password)
        {
            if (_security != null)
            {
                return;
            }

            var encryptRaw = _trailer.GetRaw("Encrypt");
            if (encryptRaw == null)
            {
                return;
            }

            if (encryptRaw is PdfReference r)
            {
                _encryptObjectNumber = r.Number;
            }

            var encrypt = _trailer.GetDictionary("Encrypt");
            if (encrypt == null)
            {
                return;
            }

            var id = Array.Empty<byte>();
            if (_trailer.GetArray("ID") is PdfArray ids && ids.Count > 0 && ids[0] is PdfString first)
            {
                id = first.Bytes;
            }

            var handler = StandardSecurityHandler.Create(encrypt, id, password);

            // Objects parsed before the key was known (the trailer chain) hold encrypted strings; drop them.
            _cache.Clear();
            if (_encryptObjectNumber >= 0)
            {
                _cache[_encryptObjectNumber] = encrypt;
            }

            _security = handler;
        }

        private int FindHeader()
        {
            var limit = Math.Min(_data.Length - 5, 1024);
            for (var i = 0; i <= limit; i++)
            {
                if (_data[i] == '%' && _data[i + 1] == 'P' && _data[i + 2] == 'D' && _data[i + 3] == 'F' && _data[i + 4] == '-')
                {
                    return i;
                }
            }

            return -1;
        }

        // ---- Cross-reference reading -------------------------------------------------------

        private bool ReadCrossReferences()
        {
            var startxref = FindStartXref();
            if (startxref < 0)
            {
                return false;
            }

            var visited = new HashSet<long>();
            long offset = startxref;
            var first = true;
            while (offset >= 0 && offset < _data.Length && visited.Add(offset))
            {
                var section = ReadXrefSection(offset) ?? ReadXrefSection(offset + _headerOffset);
                if (section == null)
                {
                    return !first && _trailer.GetRaw("Root") != null;
                }

                MergeTrailer(section, first);
                first = false;

                if (section.Get("XRefStm") is PdfNumber stm && visited.Add((long)stm.Value))
                {
                    ReadXrefSection((long)stm.Value);
                }

                offset = section.Get("Prev") is PdfNumber prev ? (long)prev.Value : -1;
            }

            return !first;
        }

        private long FindStartXref()
        {
            var keyword = new[] { (byte)'s', (byte)'t', (byte)'a', (byte)'r', (byte)'t', (byte)'x', (byte)'r', (byte)'e', (byte)'f' };
            var start = Math.Max(0, _data.Length - 4096);
            for (var i = _data.Length - keyword.Length; i >= start; i--)
            {
                var match = true;
                for (var k = 0; k < keyword.Length; k++)
                {
                    if (_data[i + k] != keyword[k])
                    {
                        match = false;
                        break;
                    }
                }

                if (match)
                {
                    var lexer = new Lexer(_data, i + keyword.Length);
                    return lexer.ReadUnsignedInteger();
                }
            }

            return -1;
        }

        /// <summary>Reads an xref table or stream at <paramref name="offset"/>, adding entries not already known. Returns its trailer dictionary.</summary>
        private PdfDictionary? ReadXrefSection(long offset)
        {
            if (offset < 0 || offset >= _data.Length)
            {
                return null;
            }

            var lexer = new Lexer(_data, (int)offset);
            if (lexer.TryKeyword("xref"))
            {
                return ReadXrefTable(lexer);
            }

            lexer.Position = (int)offset;
            var obj = ParseIndirectObjectAt((int)offset, -1, out var number);
            if (obj is PdfStream stream && stream.Dictionary.GetName("Type") == "XRef")
            {
                ReadXrefStream(stream);
                return stream.Dictionary;
            }

            return null;
        }

        private PdfDictionary? ReadXrefTable(Lexer lexer)
        {
            while (true)
            {
                var save = lexer.Position;
                if (lexer.TryKeyword("trailer"))
                {
                    var parser = new ObjectParser(lexer, this);
                    return parser.Parse() as PdfDictionary;
                }

                lexer.Position = save;
                var start = lexer.ReadUnsignedInteger();
                var count = lexer.ReadUnsignedInteger();
                if (start < 0 || count < 0)
                {
                    return null;
                }

                for (long i = 0; i < count; i++)
                {
                    var entryOffset = lexer.ReadUnsignedInteger();
                    var gen = lexer.ReadUnsignedInteger();
                    lexer.SkipWhitespace();
                    var type = lexer.Peek();
                    if (entryOffset < 0 || gen < 0 || (type != 'n' && type != 'f'))
                    {
                        return null;
                    }

                    lexer.Position++;
                    var number = (int)(start + i);

                    // Some writers start the first subsection at 1 but list object 0; tolerate it.
                    if (i == 0 && start == 1 && type == 'f' && entryOffset == 0 && gen == 65535)
                    {
                        start = 0;
                        number = 0;
                    }

                    if (!_xref.ContainsKey(number))
                    {
                        _xref[number] = type == 'n'
                            ? new XrefEntry { Type = 1, Offset = entryOffset, Generation = (int)gen }
                            : new XrefEntry { Type = 0 };
                    }
                }
            }
        }

        private void ReadXrefStream(PdfStream stream)
        {
            var dict = stream.Dictionary;
            var w = dict.GetArray("W")?.ToNumbers();
            if (w == null || w.Length < 3)
            {
                return;
            }

            var w0 = (int)w[0];
            var w1 = (int)w[1];
            var w2 = (int)w[2];
            var entrySize = w0 + w1 + w2;
            if (entrySize <= 0)
            {
                return;
            }

            var size = dict.GetInt("Size");
            var index = dict.GetArray("Index")?.ToNumbers() ?? new double[] { 0, size };
            var data = stream.GetData();
            var pos = 0;
            for (var s = 0; s + 1 < index.Length; s += 2)
            {
                var start = (int)index[s];
                var count = (int)index[s + 1];
                for (var i = 0; i < count && pos + entrySize <= data.Length; i++)
                {
                    var type = w0 == 0 ? 1 : (int)ReadBig(data, pos, w0);
                    var f2 = ReadBig(data, pos + w0, w1);
                    var f3 = ReadBig(data, pos + w0 + w1, w2);
                    pos += entrySize;
                    var number = start + i;
                    if (_xref.ContainsKey(number))
                    {
                        continue;
                    }

                    switch (type)
                    {
                        case 0:
                            _xref[number] = new XrefEntry { Type = 0 };
                            break;
                        case 1:
                            _xref[number] = new XrefEntry { Type = 1, Offset = f2, Generation = (int)f3 };
                            break;
                        case 2:
                            _xref[number] = new XrefEntry { Type = 2, StreamNumber = (int)f2, Index = (int)f3 };
                            break;
                    }
                }
            }
        }

        private static long ReadBig(byte[] data, int offset, int length)
        {
            long value = 0;
            for (var i = 0; i < length; i++)
            {
                value = (value << 8) | data[offset + i];
            }

            return value;
        }

        private void MergeTrailer(PdfDictionary section, bool first)
        {
            if (first)
            {
                _trailer = new PdfDictionary(new Dictionary<PdfName, PdfObject>(section.RawItems), this);
                return;
            }

            foreach (var key in new[] { "Root", "Info", "Encrypt", "ID" })
            {
                if (_trailer.GetRaw(key) == null && section.GetRaw(key) is PdfObject value)
                {
                    _trailer.Set(key, value);
                }
            }
        }

        // ---- Repair ------------------------------------------------------------------------

        /// <summary>Rebuilds the cross-reference index by scanning for "n g obj" and trailers.</summary>
        private void Repair()
        {
            WasRepaired = true;
            _xref.Clear();
            _cache.Clear();
            ScanObjects(overwrite: true);

            PdfDictionary? best = null;
            foreach (var pos in FindAll("trailer"))
            {
                var lexer = new Lexer(_data, pos + 7);
                if (new ObjectParser(lexer, this).Parse() is PdfDictionary d && d.GetRaw("Root") != null)
                {
                    best = d;
                }
            }

            if (best == null)
            {
                // Xref streams carry the trailer keys.
                foreach (var number in new List<int>(_xref.Keys))
                {
                    if (GetObject(number) is PdfStream s && s.Dictionary.GetName("Type") == "XRef" && s.Dictionary.GetRaw("Root") != null)
                    {
                        best = s.Dictionary;
                    }
                }
            }

            _trailer = best != null ? new PdfDictionary(new Dictionary<PdfName, PdfObject>(best.RawItems), this) : new PdfDictionary(resolver: this);
            _scanned = true;
        }

        private void ScanObjects(bool overwrite)
        {
            foreach (var pos in FindAll("obj"))
            {
                // Expect "<num> <gen> obj" immediately before.
                var p = pos - 1;
                if (pos + 3 < _data.Length && Lexer.IsRegular(_data[pos + 3]))
                {
                    continue;
                }

                if (!ReadIntBackwards(ref p, out var gen) || !ReadIntBackwards(ref p, out var number))
                {
                    continue;
                }

                if (p >= 0 && Lexer.IsRegular(_data[p]))
                {
                    continue;
                }

                if (overwrite || !_xref.ContainsKey(number))
                {
                    _xref[number] = new XrefEntry { Type = 1, Offset = p + 1, Generation = gen };
                }
            }

            // Objects inside object streams.
            foreach (var number in new List<int>(_xref.Keys))
            {
                if (_xref[number].Type != 1)
                {
                    continue;
                }

                var obj = ParseIndirectObjectAt((int)_xref[number].Offset, number, out _);
                if (obj is PdfStream s && s.Dictionary.GetName("Type") == "ObjStm")
                {
                    var header = ReadObjectStreamHeader(number, s);
                    for (var i = 0; i + 1 < header.Length; i += 2)
                    {
                        if (!_xref.ContainsKey(header[i]))
                        {
                            _xref[header[i]] = new XrefEntry { Type = 2, StreamNumber = number, Index = i / 2 };
                        }
                    }
                }
            }
        }

        private bool ReadIntBackwards(ref int p, out int value)
        {
            value = 0;
            while (p >= 0 && Lexer.IsWhitespace(_data[p]))
            {
                p--;
            }

            var end = p;
            while (p >= 0 && _data[p] >= '0' && _data[p] <= '9')
            {
                p--;
            }

            if (p == end || end - p > 10)
            {
                return false;
            }

            long v = 0;
            for (var i = p + 1; i <= end; i++)
            {
                v = (v * 10) + (_data[i] - '0');
            }

            if (v > int.MaxValue)
            {
                return false;
            }

            value = (int)v;
            return true;
        }

        private IEnumerable<int> FindAll(string keyword)
        {
            var k0 = (byte)keyword[0];
            for (var i = 0; i <= _data.Length - keyword.Length; i++)
            {
                if (_data[i] != k0)
                {
                    continue;
                }

                var match = true;
                for (var k = 1; k < keyword.Length; k++)
                {
                    if (_data[i + k] != keyword[k])
                    {
                        match = false;
                        break;
                    }
                }

                if (match)
                {
                    yield return i;
                }
            }
        }

        private PdfDictionary? FindCatalogByScanning()
        {
            lock (_sync)
            {
                if (!_scanned)
                {
                    Repair();
                }

                foreach (var number in new List<int>(_xref.Keys))
                {
                    if (GetObject(number) is PdfDictionary d && d.GetName("Type") == "Catalog" && d.GetRaw("Pages") != null)
                    {
                        _trailer.Set("Root", new PdfReference(number, 0));
                        return d;
                    }
                }
            }

            return null;
        }

        // ---- Object loading ----------------------------------------------------------------

        private PdfObject LoadObject(int number)
        {
            if (!_xref.TryGetValue(number, out var entry))
            {
                return PdfNull.Instance;
            }

            if (entry.Type == 2)
            {
                return LoadFromObjectStream(entry.StreamNumber, entry.Index, number) ?? PdfNull.Instance;
            }

            if (entry.Type != 1)
            {
                return PdfNull.Instance;
            }

            var obj = ParseIndirectObjectAt((int)entry.Offset, number, out var found)
                ?? ParseIndirectObjectAt((int)entry.Offset + _headerOffset, number, out found);
            if (obj == null && !_scanned)
            {
                // The xref offset is wrong: rescan once and retry.
                _scanned = true;
                WasRepaired = true;
                ScanObjects(overwrite: true);
                if (_xref.TryGetValue(number, out entry) && entry.Type == 1)
                {
                    obj = ParseIndirectObjectAt((int)entry.Offset, number, out found);
                }
                else if (entry.Type == 2)
                {
                    return LoadFromObjectStream(entry.StreamNumber, entry.Index, number) ?? PdfNull.Instance;
                }
            }

            if (obj == null)
            {
                return PdfNull.Instance;
            }

            if (_security != null && number != _encryptObjectNumber)
            {
                Decrypt(obj, number, entry.Generation);
            }

            return obj;
        }

        /// <summary>Parses "num gen obj ... endobj" at an offset. With <paramref name="expectedNumber"/> &gt;= 0 the number must match.</summary>
        private PdfObject? ParseIndirectObjectAt(int offset, int expectedNumber, out int number)
        {
            number = -1;
            if (offset < 0 || offset >= _data.Length)
            {
                return null;
            }

            var lexer = new Lexer(_data, offset);
            var num = lexer.ReadUnsignedInteger();
            var gen = lexer.ReadUnsignedInteger();
            if (num < 0 || gen < 0 || !lexer.TryKeyword("obj"))
            {
                return null;
            }

            if (expectedNumber >= 0 && num != expectedNumber)
            {
                return null;
            }

            number = (int)num;
            var parser = new ObjectParser(lexer, this);
            var obj = parser.Parse(out var keyword) ?? PdfNull.Instance;
            if (obj is PdfDictionary dict)
            {
                var save = lexer.Position;
                if (lexer.TryKeyword("stream"))
                {
                    return ReadStream(lexer, dict);
                }

                lexer.Position = save;
            }

            return obj;
        }

        private PdfStream ReadStream(Lexer lexer, PdfDictionary dict)
        {
            // After "stream": CRLF or LF (tolerate a lone CR or spaces).
            var p = lexer.Position;
            while (p < _data.Length && _data[p] == ' ')
            {
                p++;
            }

            if (p < _data.Length && _data[p] == '\r')
            {
                p++;
            }

            if (p < _data.Length && _data[p] == '\n')
            {
                p++;
            }

            var start = p;
            var length = -1;
            if (dict.Get("Length") is PdfNumber n && n.Value >= 0 && start + n.Value <= _data.Length)
            {
                length = (int)n.Value;
                if (!EndstreamFollows(start + length))
                {
                    length = -1;
                }
            }

            if (length < 0)
            {
                var end = IndexOf("endstream", start);
                if (end < 0)
                {
                    end = _data.Length;
                }

                length = end - start;
                // Trim the end-of-line before "endstream".
                if (length > 0 && _data[start + length - 1] == '\n')
                {
                    length--;
                }

                if (length > 0 && _data[start + length - 1] == '\r')
                {
                    length--;
                }
            }

            var bytes = new byte[length];
            Buffer.BlockCopy(_data, start, bytes, 0, length);
            return new PdfStream(dict, bytes);
        }

        private bool EndstreamFollows(int position)
        {
            var lexer = new Lexer(_data, position);
            return lexer.TryKeyword("endstream") || (position == _data.Length);
        }

        private int IndexOf(string keyword, int from)
        {
            for (var i = from; i <= _data.Length - keyword.Length; i++)
            {
                var match = true;
                for (var k = 0; k < keyword.Length; k++)
                {
                    if (_data[i + k] != keyword[k])
                    {
                        match = false;
                        break;
                    }
                }

                if (match)
                {
                    return i;
                }
            }

            return -1;
        }

        private PdfObject? LoadFromObjectStream(int streamNumber, int index, int expectedNumber)
        {
            if (!(GetObject(streamNumber) is PdfStream stream))
            {
                return null;
            }

            var header = ReadObjectStreamHeader(streamNumber, stream);
            var first = stream.Dictionary.GetInt("First");
            var data = stream.GetData();

            // Prefer the index; fall back to searching by number if they disagree.
            var slot = index * 2;
            if (slot + 1 >= header.Length || header[slot] != expectedNumber)
            {
                slot = -1;
                for (var i = 0; i + 1 < header.Length; i += 2)
                {
                    if (header[i] == expectedNumber)
                    {
                        slot = i;
                        break;
                    }
                }

                if (slot < 0)
                {
                    return null;
                }
            }

            var lexer = new Lexer(data, first + header[slot + 1]);
            return new ObjectParser(lexer, this).Parse() ?? PdfNull.Instance;
        }

        private int[] ReadObjectStreamHeader(int streamNumber, PdfStream stream)
        {
            if (_objectStreamOffsets.TryGetValue(streamNumber, out var header))
            {
                return header;
            }

            var n = Math.Max(0, stream.Dictionary.GetInt("N"));
            var data = stream.GetData();
            var lexer = new Lexer(data, 0, Math.Min(data.Length, Math.Max(0, stream.Dictionary.GetInt("First", data.Length))));
            var values = new List<int>(n * 2);
            for (var i = 0; i < n * 2; i++)
            {
                var v = lexer.ReadUnsignedInteger();
                if (v < 0)
                {
                    break;
                }

                values.Add((int)v);
            }

            header = values.ToArray();
            _objectStreamOffsets[streamNumber] = header;
            return header;
        }

        private void Decrypt(PdfObject obj, int number, int generation)
        {
            switch (obj)
            {
                case PdfString s:
                    s.Bytes = _security!.DecryptString(s.Bytes, number, generation);
                    break;
                case PdfArray a:
                    foreach (var item in a.RawItems)
                    {
                        Decrypt(item, number, generation);
                    }

                    break;
                case PdfDictionary d:
                    foreach (var item in d.RawItems.Values)
                    {
                        Decrypt(item, number, generation);
                    }

                    break;
                case PdfStream st:
                    var type = st.Dictionary.GetName("Type");
                    if (type == "XRef" || (type == "Metadata" && !_security!.EncryptMetadata) || IsIdentityCrypt(st.Dictionary))
                    {
                        Decrypt(st.Dictionary, number, generation);
                        break;
                    }

                    Decrypt(st.Dictionary, number, generation);
                    st.RawData = _security!.DecryptStream(st.RawData, number, generation);
                    break;
            }
        }

        private static bool IsIdentityCrypt(PdfDictionary dict)
        {
            var filter = dict.Get("Filter");
            var first = filter is PdfName n ? n.Value : filter is PdfArray a && a.Count > 0 && a[0] is PdfName n2 ? n2.Value : null;
            return first == "Crypt";
        }

        // ---- Pages -------------------------------------------------------------------------

        private List<PdfPageObject> LoadPages()
        {
            var pages = new List<PdfPageObject>();
            var root = Catalog.GetDictionary("Pages");
            if (root != null)
            {
                var visited = new HashSet<PdfDictionary>();
                Walk(root, null, null, null, 0, 0, visited, pages);
            }

            if (pages.Count == 0)
            {
                // Broken page tree: collect /Type /Page objects in object order.
                if (!_scanned)
                {
                    ScanObjects(overwrite: false);
                    _scanned = true;
                }

                var numbers = new List<int>(_xref.Keys);
                numbers.Sort();
                foreach (var n in numbers)
                {
                    if (GetObject(n) is PdfDictionary d && d.GetName("Type") == "Page")
                    {
                        pages.Add(CreatePage(d, null, null, null, 0));
                    }
                }
            }

            return pages;
        }

        private void Walk(PdfDictionary node, PdfDictionary? resources, PdfRectangle? mediaBox, PdfRectangle? cropBox, int rotate, int depth, HashSet<PdfDictionary> visited, List<PdfPageObject> pages)
        {
            if (depth > 64 || pages.Count >= MaxPages || !visited.Add(node))
            {
                return;
            }

            resources = node.GetDictionary("Resources") ?? resources;
            mediaBox = PdfRectangle.FromArray(node.GetArray("MediaBox")) ?? mediaBox;
            cropBox = PdfRectangle.FromArray(node.GetArray("CropBox")) ?? cropBox;
            if (node.Get("Rotate") is PdfNumber r)
            {
                rotate = r.IntValue;
            }

            var kids = node.GetArray("Kids");
            if (kids == null || node.GetName("Type") == "Page")
            {
                pages.Add(CreatePage(node, resources, mediaBox, cropBox, rotate));
                return;
            }

            foreach (var kid in kids)
            {
                if (kid is PdfDictionary d)
                {
                    Walk(d, resources, mediaBox, cropBox, rotate, depth + 1, visited, pages);
                }
            }
        }

        private PdfPageObject CreatePage(PdfDictionary page, PdfDictionary? resources, PdfRectangle? mediaBox, PdfRectangle? cropBox, int rotate)
        {
            resources = page.GetDictionary("Resources") ?? resources ?? new PdfDictionary(resolver: this);
            var media = PdfRectangle.FromArray(page.GetArray("MediaBox")) ?? mediaBox ?? new PdfRectangle(0, 0, 612, 792);
            if (media.IsEmpty)
            {
                media = new PdfRectangle(0, 0, 612, 792);
            }

            var crop = (PdfRectangle.FromArray(page.GetArray("CropBox")) ?? cropBox ?? media).Intersect(media);
            if (page.Get("Rotate") is PdfNumber r)
            {
                rotate = r.IntValue;
            }

            rotate = ((rotate % 360) + 360) % 360;
            rotate -= rotate % 90;
            return new PdfPageObject(page, resources, media, crop, rotate);
        }

        private struct XrefEntry
        {
            public int Type;
            public long Offset;
            public int Generation;
            public int StreamNumber;
            public int Index;
        }
    }
}

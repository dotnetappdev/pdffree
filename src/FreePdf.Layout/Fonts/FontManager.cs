using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FreePdf.Layout.Fonts;
using FreePdf.Parsing.Fonts;

namespace FreePdf.Layout
{
    /// <summary>
    /// The fonts available to documents. Three families are built in: <see cref="Sans"/>,
    /// <see cref="Serif"/> and <see cref="Mono"/> (the bundled Liberation fonts, metric-compatible
    /// with Arial, Times New Roman and Courier New). Register your own TrueType fonts with
    /// <see cref="Register(byte[])"/>. Only the glyphs a document uses are embedded.
    /// </summary>
    public static class FontManager
    {
        /// <summary>The built-in sans-serif family (Liberation Sans).</summary>
        public const string Sans = "Liberation Sans";

        /// <summary>The built-in serif family (Liberation Serif).</summary>
        public const string Serif = "Liberation Serif";

        /// <summary>The built-in monospaced family (Liberation Mono).</summary>
        public const string Mono = "Liberation Mono";

        private static readonly ConcurrentDictionary<string, List<FontFace>> Families =
            new ConcurrentDictionary<string, List<FontFace>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Sans"] = Sans, ["Sans-Serif"] = Sans, ["Arial"] = Sans, ["Helvetica"] = Sans,
            ["Serif"] = Serif, ["Times"] = Serif, ["Times New Roman"] = Serif,
            ["Mono"] = Mono, ["Monospace"] = Mono, ["Courier"] = Mono, ["Courier New"] = Mono,
        };

        private static readonly Lazy<bool> BuiltIns = new Lazy<bool>(() =>
        {
            foreach (var name in BundledFonts.Names)
            {
                var family = name.StartsWith("LiberationSans", StringComparison.Ordinal) ? Sans
                    : name.StartsWith("LiberationSerif", StringComparison.Ordinal) ? Serif : Mono;
                Add(family, new TrueTypeFile(BundledFonts.Load(name)));
            }

            return true;
        });

        /// <summary>The names of all registered families, built-in ones included.</summary>
        public static IReadOnlyCollection<string> RegisteredFamilies
        {
            get
            {
                _ = BuiltIns.Value;
                return Families.Keys.ToList();
            }
        }

        /// <summary>
        /// Registers a TrueType font under the family name stored in the font. Register each
        /// weight and style of a family (regular, bold, italic, bold italic) separately; they are
        /// told apart by the font's own weight and style flags.
        /// </summary>
        /// <returns>The family name to use in <see cref="TextStyle.FontFamily"/>.</returns>
        /// <exception cref="FormatException">The data is not a usable TrueType font.</exception>
        /// <exception cref="NotSupportedException">The font is CFF-based (.otf) or a collection (.ttc), or its licence forbids embedding.</exception>
        public static string Register(byte[] fontData)
        {
            var file = Load(fontData);
            Add(file.FamilyName, file);
            return file.FamilyName;
        }

        /// <summary>Registers a TrueType font under a family name you choose.</summary>
        /// <inheritdoc cref="Register(byte[])"/>
        public static string Register(string family, byte[] fontData)
        {
            if (string.IsNullOrWhiteSpace(family))
            {
                throw new ArgumentException("A family name is required.", nameof(family));
            }

            Add(family, Load(fontData));
            return family;
        }

        /// <summary>Registers a TrueType font read from a stream.</summary>
        /// <inheritdoc cref="Register(byte[])"/>
        public static string Register(Stream fontData)
        {
            if (fontData == null)
            {
                throw new ArgumentNullException(nameof(fontData));
            }

            using var ms = new MemoryStream();
            fontData.CopyTo(ms);
            return Register(ms.ToArray());
        }

        /// <summary>Registers a TrueType font file.</summary>
        /// <inheritdoc cref="Register(byte[])"/>
        public static string RegisterFile(string path) => Register(File.ReadAllBytes(path));

        internal static FontFace Resolve(string? family, bool bold, bool italic)
        {
            _ = BuiltIns.Value;
            var name = string.IsNullOrEmpty(family) ? Sans : family!;
            if (!Families.TryGetValue(name, out var faces) && (!Aliases.TryGetValue(name, out var alias) || !Families.TryGetValue(alias, out faces)))
            {
                throw new InvalidOperationException(
                    $"The font family '{name}' is not registered. Register it with FontManager.Register, or use one of: {string.Join(", ", RegisteredFamilies)}.");
            }

            lock (faces)
            {
                return faces.FirstOrDefault(f => f.Bold == bold && f.Italic == italic)
                    ?? faces.FirstOrDefault(f => f.Bold == bold)
                    ?? faces.FirstOrDefault(f => !f.Bold && !f.Italic)
                    ?? faces[0];
            }
        }

        private static TrueTypeFile Load(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            var file = new TrueTypeFile(data);

            // fsType 0x0002 alone means "restricted licence embedding": the font may not be embedded.
            if ((file.FsType & 0x000F) == 0x0002)
            {
                throw new NotSupportedException($"The licence of '{file.FamilyName}' does not allow it to be embedded in documents.");
            }

            return file;
        }

        private static void Add(string family, TrueTypeFile file)
        {
            var faces = Families.GetOrAdd(family, _ => new List<FontFace>());
            lock (faces)
            {
                faces.RemoveAll(f => f.Bold == file.IsBold && f.Italic == file.IsItalic);
                faces.Add(new FontFace(family, file));
            }
        }
    }
}

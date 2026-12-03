using System;
using System.Collections.Generic;

namespace FreePdf.Parsing.Graphics
{
    /// <summary>A colour space that converts component values to sRGB (0-1 each).</summary>
    public abstract class PdfColorSpace
    {
        /// <summary>DeviceGray.</summary>
        public static PdfColorSpace Gray { get; } = new DeviceGray();

        /// <summary>DeviceRGB.</summary>
        public static PdfColorSpace Rgb { get; } = new DeviceRgb();

        /// <summary>DeviceCMYK.</summary>
        public static PdfColorSpace Cmyk { get; } = new DeviceCmyk();

        /// <summary>Number of components.</summary>
        public abstract int Components { get; }

        /// <summary>Whether this is a Pattern colour space.</summary>
        public virtual bool IsPattern => false;

        /// <summary>The initial colour (black, or 1.0 tint).</summary>
        public virtual double[] InitialColor => new double[Components];

        /// <summary>Default Decode array for image samples.</summary>
        public virtual double[] DefaultDecode(int bitsPerComponent)
        {
            var d = new double[Components * 2];
            for (var i = 0; i < Components; i++)
            {
                d[(2 * i) + 1] = 1;
            }

            return d;
        }

        /// <summary>Converts components to RGB.</summary>
        public abstract void ToRgb(double[] components, out double r, out double g, out double b);

        /// <summary>Resolves a colour space object (name or array), using page resources for named spaces.</summary>
        public static PdfColorSpace Create(PdfObject? obj, PdfDictionary? resources) => Create(obj, resources, 0);

        private static PdfColorSpace Create(PdfObject? obj, PdfDictionary? resources, int depth)
        {
            if (depth > 8 || obj == null)
            {
                return Gray;
            }

            if (obj is PdfName name)
            {
                switch (name.Value)
                {
                    case "DeviceGray":
                    case "G":
                    case "CalGray":
                        return Gray;
                    case "DeviceRGB":
                    case "RGB":
                    case "CalRGB":
                        return Rgb;
                    case "DeviceCMYK":
                    case "CMYK":
                        return Cmyk;
                    case "Pattern":
                        return new PatternSpace(null);
                    case "I":
                    case "Indexed":
                        return Gray;
                }

                var named = resources?.GetDictionary("ColorSpace")?.Get(name.Value);
                return named != null ? Create(named, resources, depth + 1) : Gray;
            }

            if (!(obj is PdfArray array) || array.Count == 0 || !(array[0] is PdfName family))
            {
                return Gray;
            }

            switch (family.Value)
            {
                case "DeviceGray":
                case "CalGray":
                case "G":
                    return Gray;
                case "DeviceRGB":
                case "CalRGB":
                case "RGB":
                    return Rgb;
                case "DeviceCMYK":
                case "CMYK":
                    return Cmyk;
                case "Lab":
                    return new LabSpace(array.Count > 1 ? array[1] as PdfDictionary : null);
                case "ICCBased":
                {
                    var stream = array.Count > 1 ? array[1] as PdfStream : null;
                    var n = stream?.Dictionary.GetInt("N", 3) ?? 3;
                    if (stream?.Dictionary.Get("Alternate") is PdfObject alt)
                    {
                        var alternate = Create(alt, resources, depth + 1);
                        if (alternate.Components == n)
                        {
                            return alternate;
                        }
                    }

                    return n == 1 ? Gray : n == 4 ? Cmyk : Rgb;
                }

                case "Indexed":
                case "I":
                    if (array.Count >= 4)
                    {
                        return new IndexedSpace(Create(array[1], resources, depth + 1), (int)array.GetNumber(2), array[3]);
                    }

                    return Gray;
                case "Separation":
                    if (array.Count >= 4)
                    {
                        var colorant = (array[1] as PdfName)?.Value;
                        return new SeparationSpace(1, Create(array[2], resources, depth + 1), PdfFunction.Create(array[3]), colorant == "None");
                    }

                    return Gray;
                case "DeviceN":
                    if (array.Count >= 4 && array[1] is PdfArray names)
                    {
                        return new SeparationSpace(names.Count, Create(array[2], resources, depth + 1), PdfFunction.Create(array[3]), false);
                    }

                    return Gray;
                case "Pattern":
                    return new PatternSpace(array.Count > 1 ? Create(array[1], resources, depth + 1) : null);
                default:
                    return Gray;
            }
        }

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        private sealed class DeviceGray : PdfColorSpace
        {
            public override int Components => 1;

            public override void ToRgb(double[] c, out double r, out double g, out double b)
            {
                r = g = b = Clamp01(c.Length > 0 ? c[0] : 0);
            }
        }

        private sealed class DeviceRgb : PdfColorSpace
        {
            public override int Components => 3;

            public override void ToRgb(double[] c, out double r, out double g, out double b)
            {
                r = Clamp01(c.Length > 0 ? c[0] : 0);
                g = Clamp01(c.Length > 1 ? c[1] : 0);
                b = Clamp01(c.Length > 2 ? c[2] : 0);
            }
        }

        private sealed class DeviceCmyk : PdfColorSpace
        {
            public override int Components => 4;

            public override double[] InitialColor => new double[] { 0, 0, 0, 1 };

            public override void ToRgb(double[] c, out double r, out double g, out double b)
            {
                var cy = Clamp01(c.Length > 0 ? c[0] : 0);
                var m = Clamp01(c.Length > 1 ? c[1] : 0);
                var y = Clamp01(c.Length > 2 ? c[2] : 0);
                var k = Clamp01(c.Length > 3 ? c[3] : 0);

                // A slightly softened naive conversion (closer to typical press output than plain 1-(c+k)).
                r = (1 - cy) * (1 - k);
                g = (1 - m) * (1 - k);
                b = (1 - y) * (1 - k);
            }
        }

        private sealed class LabSpace : PdfColorSpace
        {
            private readonly double _xw;
            private readonly double _yw;
            private readonly double _zw;
            private readonly double[] _range;

            public LabSpace(PdfDictionary? dict)
            {
                var wp = dict?.GetArray("WhitePoint")?.ToNumbers() ?? new[] { 0.9505, 1.0, 1.089 };
                _xw = wp.Length > 0 ? wp[0] : 0.9505;
                _yw = wp.Length > 1 ? wp[1] : 1;
                _zw = wp.Length > 2 ? wp[2] : 1.089;
                _range = dict?.GetArray("Range")?.ToNumbers() ?? new double[] { -100, 100, -100, 100 };
            }

            public override int Components => 3;

            public override double[] DefaultDecode(int bitsPerComponent)
                => new double[] { 0, 100, _range[0], _range[1], _range[2], _range[3] };

            public override void ToRgb(double[] c, out double r, out double g, out double b)
            {
                var l = c.Length > 0 ? c[0] : 0;
                var a = c.Length > 1 ? c[1] : 0;
                var bb = c.Length > 2 ? c[2] : 0;
                var m = (l + 16) / 116;
                var x = _xw * G(m + (a / 500));
                var y = _yw * G(m);
                var z = _zw * G(m - (bb / 200));

                // XYZ (D65-ish) to linear sRGB, then gamma.
                r = Gamma((3.2406 * x) - (1.5372 * y) - (0.4986 * z));
                g = Gamma((-0.9689 * x) + (1.8758 * y) + (0.0415 * z));
                b = Gamma((0.0557 * x) - (0.2040 * y) + (1.0570 * z));
            }

            private static double G(double v) => v >= 6.0 / 29 ? v * v * v : (108.0 / 841) * (v - (4.0 / 29));

            private static double Gamma(double v)
            {
                v = Clamp01(v);
                return v <= 0.0031308 ? 12.92 * v : (1.055 * Math.Pow(v, 1 / 2.4)) - 0.055;
            }
        }

        private sealed class IndexedSpace : PdfColorSpace
        {
            private readonly PdfColorSpace _base;
            private readonly int _hival;
            private readonly byte[] _lookup;

            public IndexedSpace(PdfColorSpace baseSpace, int hival, PdfObject lookup)
            {
                _base = baseSpace;
                _hival = Math.Max(0, Math.Min(255, hival));
                _lookup = lookup is PdfStream s ? s.GetData() : (lookup as PdfString)?.Bytes ?? Array.Empty<byte>();
            }

            public override int Components => 1;

            public override double[] DefaultDecode(int bitsPerComponent) => new double[] { 0, (1 << bitsPerComponent) - 1 };

            public override void ToRgb(double[] c, out double r, out double g, out double b)
            {
                var index = (int)Math.Round(c.Length > 0 ? c[0] : 0);
                index = Math.Max(0, Math.Min(_hival, index));
                var n = _base.Components;
                var comps = new double[n];
                for (var i = 0; i < n; i++)
                {
                    var p = (index * n) + i;
                    var v = p < _lookup.Length ? _lookup[p] / 255.0 : 0;
                    comps[i] = v;
                }

                _base.ToRgb(comps, out r, out g, out b);
            }
        }

        private sealed class SeparationSpace : PdfColorSpace
        {
            private readonly int _n;
            private readonly PdfColorSpace _alternate;
            private readonly PdfFunction? _tint;
            private readonly bool _none;
            private readonly Dictionary<long, (double, double, double)> _cache = new Dictionary<long, (double, double, double)>();

            public SeparationSpace(int n, PdfColorSpace alternate, PdfFunction? tint, bool none)
            {
                _n = Math.Max(1, n);
                _alternate = alternate;
                _tint = tint;
                _none = none;
            }

            public override int Components => _n;

            public override double[] InitialColor
            {
                get
                {
                    var c = new double[_n];
                    for (var i = 0; i < _n; i++)
                    {
                        c[i] = 1;
                    }

                    return c;
                }
            }

            public override void ToRgb(double[] c, out double r, out double g, out double b)
            {
                if (_none)
                {
                    r = g = b = 1;
                    return;
                }

                long key = 0;
                for (var i = 0; i < _n && i < c.Length; i++)
                {
                    key = (key * 257) + (long)Math.Round(Clamp01(c[i]) * 255);
                }

                lock (_cache)
                {
                    if (_cache.TryGetValue(key, out var hit))
                    {
                        (r, g, b) = hit;
                        return;
                    }
                }

                if (_tint == null)
                {
                    // No usable tint transform: approximate as darkness.
                    var t = c.Length > 0 ? c[0] : 0;
                    r = g = b = 1 - Clamp01(t);
                }
                else
                {
                    var alt = _tint.Evaluate(c);
                    _alternate.ToRgb(alt, out r, out g, out b);
                }

                lock (_cache)
                {
                    if (_cache.Count < 65536)
                    {
                        _cache[key] = (r, g, b);
                    }
                }
            }
        }

        /// <summary>The Pattern colour space; for uncoloured patterns it carries the underlying space.</summary>
        public sealed class PatternSpace : PdfColorSpace
        {
            internal PatternSpace(PdfColorSpace? underlying) => Underlying = underlying;

            /// <summary>The underlying colour space for uncoloured tiling patterns, or null.</summary>
            public PdfColorSpace? Underlying { get; }

            /// <inheritdoc />
            public override bool IsPattern => true;

            /// <inheritdoc />
            public override int Components => Underlying?.Components ?? 0;

            /// <inheritdoc />
            public override void ToRgb(double[] c, out double r, out double g, out double b)
            {
                if (Underlying != null)
                {
                    Underlying.ToRgb(c, out r, out g, out b);
                }
                else
                {
                    r = g = b = 0;
                }
            }
        }
    }
}

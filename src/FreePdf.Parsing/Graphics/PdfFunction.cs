using System;
using System.Collections.Generic;
using System.Globalization;
using FreePdf.Parsing.IO;

namespace FreePdf.Parsing.Graphics
{
    /// <summary>PDF functions (types 0, 2, 3 and 4), used by shadings and separation colour spaces.</summary>
    public abstract class PdfFunction
    {
        private const int MaxDepth = 8;

        /// <summary>Input domain pairs.</summary>
        protected double[] Domain { get; private set; } = { 0, 1 };

        /// <summary>Output range pairs, or null.</summary>
        protected double[]? Range { get; private set; }

        /// <summary>Number of outputs, when known.</summary>
        public abstract int OutputCount { get; }

        /// <summary>Creates a function from a function object or an array of 1-output functions.</summary>
        public static PdfFunction? Create(PdfObject? obj) => Create(obj, 0);

        /// <summary>Evaluates the function.</summary>
        public double[] Evaluate(params double[] input)
        {
            var clipped = new double[input.Length];
            for (var i = 0; i < input.Length; i++)
            {
                clipped[i] = 2 * i + 1 < Domain.Length ? Clamp(input[i], Domain[2 * i], Domain[(2 * i) + 1]) : input[i];
            }

            var output = Compute(clipped);
            if (Range != null)
            {
                for (var i = 0; i < output.Length && (2 * i) + 1 < Range.Length; i++)
                {
                    output[i] = Clamp(output[i], Range[2 * i], Range[(2 * i) + 1]);
                }
            }

            return output;
        }

        /// <summary>The computation with clipped inputs.</summary>
        protected abstract double[] Compute(double[] input);

        /// <summary>Clamps a value.</summary>
        protected static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>Linear interpolation from [x0,x1] to [y0,y1].</summary>
        protected static double Interpolate(double x, double x0, double x1, double y0, double y1)
            => x1 == x0 ? y0 : y0 + ((x - x0) * (y1 - y0) / (x1 - x0));

        private static PdfFunction? Create(PdfObject? obj, int depth)
        {
            if (depth > MaxDepth || obj == null)
            {
                return null;
            }

            if (obj is PdfArray array)
            {
                var parts = new List<PdfFunction>();
                foreach (var item in array)
                {
                    if (Create(item, depth + 1) is PdfFunction f)
                    {
                        parts.Add(f);
                    }
                }

                return parts.Count > 0 ? new ArrayFunction(parts) : null;
            }

            var dict = obj as PdfDictionary ?? (obj as PdfStream)?.Dictionary;
            if (dict == null)
            {
                return null;
            }

            PdfFunction? function;
            try
            {
                function = dict.GetInt("FunctionType", -1) switch
                {
                    0 when obj is PdfStream s => new SampledFunction(s),
                    2 => new ExponentialFunction(dict),
                    3 => new StitchingFunction(dict, depth),
                    4 when obj is PdfStream s4 => new PostScriptFunction(s4.GetData()),
                    _ => null,
                };
            }
            catch (Exception ex) when (ex is FormatException || ex is IndexOutOfRangeException || ex is ArgumentException)
            {
                return null;
            }

            if (function != null)
            {
                if (dict.GetArray("Domain") is PdfArray domain && domain.Count >= 2)
                {
                    function.Domain = domain.ToNumbers();
                }

                if (dict.GetArray("Range") is PdfArray range && range.Count >= 2)
                {
                    function.Range = range.ToNumbers();
                }
            }

            return function;
        }

        private sealed class ArrayFunction : PdfFunction
        {
            private readonly List<PdfFunction> _parts;

            public ArrayFunction(List<PdfFunction> parts) => _parts = parts;

            public override int OutputCount => _parts.Count;

            protected override double[] Compute(double[] input)
            {
                var result = new double[_parts.Count];
                for (var i = 0; i < result.Length; i++)
                {
                    var r = _parts[i].Evaluate(input);
                    result[i] = r.Length > 0 ? r[0] : 0;
                }

                return result;
            }
        }

        private sealed class ExponentialFunction : PdfFunction
        {
            private readonly double[] _c0;
            private readonly double[] _c1;
            private readonly double _n;

            public ExponentialFunction(PdfDictionary dict)
            {
                _c0 = dict.GetArray("C0")?.ToNumbers() ?? new double[] { 0 };
                _c1 = dict.GetArray("C1")?.ToNumbers() ?? new double[] { 1 };
                _n = dict.GetNumber("N", 1);
            }

            public override int OutputCount => _c0.Length;

            protected override double[] Compute(double[] input)
            {
                var x = input.Length > 0 ? input[0] : 0;
                var xn = _n == 1 ? x : Math.Pow(x, _n);
                var result = new double[Math.Min(_c0.Length, _c1.Length)];
                for (var i = 0; i < result.Length; i++)
                {
                    result[i] = _c0[i] + (xn * (_c1[i] - _c0[i]));
                }

                return result;
            }
        }

        private sealed class StitchingFunction : PdfFunction
        {
            private readonly List<PdfFunction?> _functions = new List<PdfFunction?>();
            private readonly double[] _bounds;
            private readonly double[] _encode;

            public StitchingFunction(PdfDictionary dict, int depth)
            {
                if (dict.GetArray("Functions") is PdfArray fs)
                {
                    foreach (var f in fs)
                    {
                        _functions.Add(Create(f, depth + 1));
                    }
                }

                _bounds = dict.GetArray("Bounds")?.ToNumbers() ?? new double[0];
                _encode = dict.GetArray("Encode")?.ToNumbers() ?? new double[0];
            }

            public override int OutputCount => _functions.Count > 0 && _functions[0] != null ? _functions[0]!.OutputCount : 1;

            protected override double[] Compute(double[] input)
            {
                var x = input.Length > 0 ? input[0] : 0;
                var k = 0;
                while (k < _bounds.Length && x >= _bounds[k])
                {
                    k++;
                }

                if (k >= _functions.Count)
                {
                    k = _functions.Count - 1;
                }

                if (k < 0 || _functions[k] == null)
                {
                    return new double[OutputCount];
                }

                var lo = k == 0 ? Domain[0] : _bounds[k - 1];
                var hi = k < _bounds.Length ? _bounds[k] : Domain[1];
                var e0 = 2 * k < _encode.Length ? _encode[2 * k] : 0;
                var e1 = (2 * k) + 1 < _encode.Length ? _encode[(2 * k) + 1] : 1;
                return _functions[k]!.Evaluate(Interpolate(x, lo, hi, e0, e1));
            }
        }

        private sealed class SampledFunction : PdfFunction
        {
            private readonly int[] _size;
            private readonly int _bps;
            private readonly double[] _encode;
            private readonly double[] _decode;
            private readonly double[] _range;
            private readonly byte[] _samples;
            private readonly int _outputs;

            public SampledFunction(PdfStream stream)
            {
                var dict = stream.Dictionary;
                var size = dict.GetArray("Size")?.ToNumbers() ?? new double[] { 2 };
                _size = Array.ConvertAll(size, v => Math.Max(1, (int)v));
                _bps = dict.GetInt("BitsPerSample", 8);
                _range = dict.GetArray("Range")?.ToNumbers() ?? new double[] { 0, 1 };
                _outputs = _range.Length / 2;
                _encode = dict.GetArray("Encode")?.ToNumbers() ?? BuildEncode(_size);
                _decode = dict.GetArray("Decode")?.ToNumbers() ?? _range;
                _samples = stream.GetData();
            }

            public override int OutputCount => _outputs;

            protected override double[] Compute(double[] input)
            {
                // Multilinear interpolation for one input; nearest sample for more inputs.
                var index = 0;
                var stride = 1;
                double frac = 0;
                var i0 = 0;
                for (var d = 0; d < _size.Length && d < input.Length; d++)
                {
                    var lo = 2 * d < Domain.Length ? Domain[2 * d] : 0;
                    var hi = (2 * d) + 1 < Domain.Length ? Domain[(2 * d) + 1] : 1;
                    var e = Interpolate(input[d], lo, hi, _encode[2 * d], _encode[(2 * d) + 1]);
                    e = Clamp(e, 0, _size[d] - 1);
                    var whole = (int)Math.Floor(e);
                    if (d == 0)
                    {
                        frac = e - whole;
                        i0 = whole;
                    }

                    index += (d == 0 ? whole : (int)Math.Round(e)) * stride;
                    stride *= _size[d];
                }

                var result = new double[_outputs];
                var max = Math.Pow(2, _bps) - 1;
                for (var o = 0; o < _outputs; o++)
                {
                    var s0 = Sample((index * _outputs) + o);
                    var s = s0;
                    if (_size.Length == 1 && frac > 0 && i0 + 1 < _size[0])
                    {
                        var s1 = Sample(((index + 1) * _outputs) + o);
                        s = s0 + ((s1 - s0) * frac);
                    }

                    result[o] = Interpolate(s, 0, max, _decode[2 * o], _decode[(2 * o) + 1]);
                }

                return result;
            }

            private double Sample(int n)
            {
                long bit = (long)n * _bps;
                var bytePos = (int)(bit / 8);
                if (bytePos >= _samples.Length)
                {
                    return 0;
                }

                switch (_bps)
                {
                    case 8: return _samples[bytePos];
                    case 16: return bytePos + 1 < _samples.Length ? (_samples[bytePos] << 8) | _samples[bytePos + 1] : 0;
                    case 32: return bytePos + 3 < _samples.Length ? ((uint)_samples[bytePos] << 24) | ((uint)_samples[bytePos + 1] << 16) | ((uint)_samples[bytePos + 2] << 8) | _samples[bytePos + 3] : 0;
                    default:
                        var shift = 8 - (int)(bit % 8) - _bps;
                        return shift >= 0 ? (_samples[bytePos] >> shift) & ((1 << _bps) - 1) : 0;
                }
            }

            private static double[] BuildEncode(int[] size)
            {
                var e = new double[size.Length * 2];
                for (var i = 0; i < size.Length; i++)
                {
                    e[(2 * i) + 1] = size[i] - 1;
                }

                return e;
            }
        }

        /// <summary>Type 4: a PostScript calculator program.</summary>
        private sealed class PostScriptFunction : PdfFunction
        {
            private readonly List<object> _program;

            public PostScriptFunction(byte[] code)
            {
                var lexer = new Lexer(code);
                var t = lexer.Next();
                _program = t.Type == TokenType.BraceStart ? ParseBlock(lexer, 0) : new List<object>();
            }

            public override int OutputCount => Range != null ? Range.Length / 2 : 1;

            protected override double[] Compute(double[] input)
            {
                var stack = new List<double>(input);
                Execute(_program, stack, 0);
                var n = OutputCount;
                var result = new double[n];
                for (var i = 0; i < n; i++)
                {
                    var idx = stack.Count - n + i;
                    result[i] = idx >= 0 ? stack[idx] : 0;
                }

                return result;
            }

            private static List<object> ParseBlock(Lexer lexer, int depth)
            {
                var block = new List<object>();
                while (depth < 32)
                {
                    var t = lexer.Next();
                    switch (t.Type)
                    {
                        case TokenType.Eof:
                        case TokenType.BraceEnd:
                            return block;
                        case TokenType.BraceStart:
                            block.Add(ParseBlock(lexer, depth + 1));
                            break;
                        case TokenType.Integer:
                        case TokenType.Real:
                            block.Add(t.Number);
                            break;
                        case TokenType.Keyword:
                            block.Add(t.Text!);
                            break;
                    }
                }

                return block;
            }

            private static void Execute(List<object> program, List<double> s, int depth)
            {
                if (depth > 32)
                {
                    return;
                }

                for (var i = 0; i < program.Count; i++)
                {
                    var item = program[i];
                    if (item is double d)
                    {
                        s.Add(d);
                        continue;
                    }

                    if (item is List<object>)
                    {
                        // Procedures are consumed by the following if/ifelse.
                        if (i + 1 < program.Count && program[i + 1] is string op1 && op1 == "if")
                        {
                            if (Pop(s) != 0)
                            {
                                Execute((List<object>)item, s, depth + 1);
                            }

                            i++;
                        }
                        else if (i + 2 < program.Count && program[i + 1] is List<object> elseBlock && program[i + 2] is string op2 && op2 == "ifelse")
                        {
                            Execute(Pop(s) != 0 ? (List<object>)item : elseBlock, s, depth + 1);
                            i += 2;
                        }

                        continue;
                    }

                    Operator((string)item, s);
                }
            }

            private static double Pop(List<double> s)
            {
                if (s.Count == 0)
                {
                    return 0;
                }

                var v = s[s.Count - 1];
                s.RemoveAt(s.Count - 1);
                return v;
            }

            private static void Operator(string op, List<double> s)
            {
                double a, b;
                switch (op)
                {
                    case "add": b = Pop(s); a = Pop(s); s.Add(a + b); break;
                    case "sub": b = Pop(s); a = Pop(s); s.Add(a - b); break;
                    case "mul": b = Pop(s); a = Pop(s); s.Add(a * b); break;
                    case "div": b = Pop(s); a = Pop(s); s.Add(b == 0 ? 0 : a / b); break;
                    case "idiv": b = Pop(s); a = Pop(s); s.Add(b == 0 ? 0 : Math.Truncate(a / b)); break;
                    case "mod": b = Pop(s); a = Pop(s); s.Add(b == 0 ? 0 : a % b); break;
                    case "neg": s.Add(-Pop(s)); break;
                    case "abs": s.Add(Math.Abs(Pop(s))); break;
                    case "ceiling": s.Add(Math.Ceiling(Pop(s))); break;
                    case "floor": s.Add(Math.Floor(Pop(s))); break;
                    case "round": s.Add(Math.Floor(Pop(s) + 0.5)); break;
                    case "truncate": s.Add(Math.Truncate(Pop(s))); break;
                    case "sqrt": s.Add(Math.Sqrt(Math.Abs(Pop(s)))); break;
                    case "sin": s.Add(Math.Sin(Pop(s) * Math.PI / 180)); break;
                    case "cos": s.Add(Math.Cos(Pop(s) * Math.PI / 180)); break;
                    case "atan":
                        b = Pop(s);
                        a = Pop(s);
                        var angle = Math.Atan2(a, b) * 180 / Math.PI;
                        s.Add(angle < 0 ? angle + 360 : angle);
                        break;
                    case "exp": b = Pop(s); a = Pop(s); s.Add(Math.Pow(a, b)); break;
                    case "ln": s.Add(Math.Log(Pop(s))); break;
                    case "log": s.Add(Math.Log10(Pop(s))); break;
                    case "cvi": s.Add(Math.Truncate(Pop(s))); break;
                    case "cvr": break;
                    case "eq": b = Pop(s); a = Pop(s); s.Add(a == b ? 1 : 0); break;
                    case "ne": b = Pop(s); a = Pop(s); s.Add(a != b ? 1 : 0); break;
                    case "gt": b = Pop(s); a = Pop(s); s.Add(a > b ? 1 : 0); break;
                    case "ge": b = Pop(s); a = Pop(s); s.Add(a >= b ? 1 : 0); break;
                    case "lt": b = Pop(s); a = Pop(s); s.Add(a < b ? 1 : 0); break;
                    case "le": b = Pop(s); a = Pop(s); s.Add(a <= b ? 1 : 0); break;
                    case "and": b = Pop(s); a = Pop(s); s.Add((long)a & (long)b); break;
                    case "or": b = Pop(s); a = Pop(s); s.Add((long)a | (long)b); break;
                    case "xor": b = Pop(s); a = Pop(s); s.Add((long)a ^ (long)b); break;
                    case "not": a = Pop(s); s.Add(a == 0 ? 1 : a == 1 ? 0 : ~(long)a); break;
                    case "bitshift": b = Pop(s); a = Pop(s); s.Add(b >= 0 ? (long)a << (int)b : (long)a >> (int)-b); break;
                    case "true": s.Add(1); break;
                    case "false": s.Add(0); break;
                    case "pop": Pop(s); break;
                    case "dup": a = Pop(s); s.Add(a); s.Add(a); break;
                    case "exch": b = Pop(s); a = Pop(s); s.Add(b); s.Add(a); break;
                    case "copy":
                    {
                        var n = (int)Pop(s);
                        var start = s.Count - n;
                        for (var k = 0; k < n && start >= 0; k++)
                        {
                            s.Add(s[start + k]);
                        }

                        break;
                    }

                    case "index":
                    {
                        var n = (int)Pop(s);
                        var idx = s.Count - 1 - n;
                        s.Add(idx >= 0 && idx < s.Count ? s[idx] : 0);
                        break;
                    }

                    case "roll":
                    {
                        var j = (int)Pop(s);
                        var n = (int)Pop(s);
                        if (n > 0 && n <= s.Count)
                        {
                            var start = s.Count - n;
                            var part = s.GetRange(start, n);
                            j = ((j % n) + n) % n;
                            for (var k = 0; k < n; k++)
                            {
                                s[start + ((k + j) % n)] = part[k];
                            }
                        }

                        break;
                    }
                }
            }
        }
    }
}

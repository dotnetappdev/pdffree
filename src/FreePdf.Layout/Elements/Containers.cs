using System;
using FreePdf.Layout.Writing;
using System.Collections.Generic;
using System.Linq;

namespace FreePdf.Layout.Elements
{
    internal sealed class ColumnElement : Element
    {
        public ColumnElement(List<Element> items, double spacing)
        {
            Items = items;
            Spacing = spacing;
        }

        public List<Element> Items { get; }

        public double Spacing { get; set; }

        public override double MaxContentWidth(LayoutContext ctx) => Items.Count == 0 ? 0 : Items.Max(i => i.MaxContentWidth(ctx));

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            var placed = new List<(Fragment Fragment, double Y)>();
            var y = 0.0;
            for (var i = 0; i < Items.Count; i++)
            {
                var gap = y > 0 ? Spacing : 0;
                var available = height - y - gap;
                var r = available < 0 ? LayoutResult.None : Items[i].Layout(ctx, width, available, atTop && y <= 0.001);
                switch (r.Status)
                {
                    case LayoutStatus.Full:
                        placed.Add((r.Fragment!, y + gap));
                        y += gap + r.Fragment!.Height;
                        continue;
                    case LayoutStatus.Partial:
                        placed.Add((r.Fragment!, y + gap));
                        y += gap + r.Fragment!.Height;
                        var rest = new List<Element> { r.Remainder! };
                        rest.AddRange(Items.Skip(i + 1));
                        return LayoutResult.Partial(Fragment(placed, y), new ColumnElement(rest, Spacing));
                    default:
                        if (placed.Count == 0)
                        {
                            return LayoutResult.None;
                        }

                        return LayoutResult.Partial(Fragment(placed, y), new ColumnElement(Items.Skip(i).ToList(), Spacing));
                }
            }

            return LayoutResult.Full(Fragment(placed, y));
        }

        private static Fragment Fragment(List<(Fragment Fragment, double Y)> placed, double height)
        {
            var width = placed.Count == 0 ? 0 : placed.Max(p => p.Fragment.Width);
            return new DelegateFragment(width, height, (dc, box) =>
            {
                foreach (var (fragment, y) in placed)
                {
                    fragment.Draw(dc, new Box(box.X, box.Y + y, box.Width, fragment.Height));
                }
            });
        }
    }

    internal enum SizeKind
    {
        Relative,
        Constant,
        Auto,
    }

    internal readonly struct SizeSpec
    {
        public SizeSpec(SizeKind kind, double value)
        {
            Kind = kind;
            Value = value;
        }

        public SizeKind Kind { get; }

        public double Value { get; }
    }

    /// <summary>Lays out cells side by side; shared by rows and table rows.</summary>
    internal static class CellLayout
    {
        public static double[] Widths(LayoutContext ctx, IReadOnlyList<SizeSpec> specs, IReadOnlyList<Element>? content, double width, double spacing)
        {
            var widths = new double[specs.Count];
            var free = Math.Max(0, width - (spacing * Math.Max(0, specs.Count - 1)));
            double totalWeight = 0;
            for (var i = 0; i < specs.Count; i++)
            {
                if (specs[i].Kind == SizeKind.Constant)
                {
                    widths[i] = Math.Min(specs[i].Value, free);
                    free -= widths[i];
                }
                else if (specs[i].Kind == SizeKind.Relative)
                {
                    totalWeight += specs[i].Value;
                }
            }

            for (var i = 0; i < specs.Count; i++)
            {
                if (specs[i].Kind == SizeKind.Auto)
                {
                    var natural = content?[i].MaxContentWidth(ctx) ?? 0;
                    widths[i] = Math.Min(double.IsInfinity(natural) ? free : natural, free);
                    free -= widths[i];
                }
            }

            for (var i = 0; i < specs.Count; i++)
            {
                if (specs[i].Kind == SizeKind.Relative && totalWeight > 0)
                {
                    widths[i] = free * specs[i].Value / totalWeight;
                }
            }

            return widths;
        }

        /// <summary>
        /// Lays out each cell at its x and width. Fails if any cell fits nothing; splits if any cell
        /// splits, in which case cells that finished continue as empty cells.
        /// </summary>
        public static (LayoutStatus Status, Fragment? Fragment, List<Element>? Remainder) Layout(
            LayoutContext ctx, IReadOnlyList<Element> cells, IReadOnlyList<double> xs, IReadOnlyList<double> widths, double height, bool atTop)
        {
            var fragments = new Fragment[cells.Count];
            var remainder = new List<Element>(cells.Count);
            var partial = false;
            for (var i = 0; i < cells.Count; i++)
            {
                var r = cells[i].Layout(ctx, widths[i], height, atTop);
                if (r.Status == LayoutStatus.None)
                {
                    return (LayoutStatus.None, null, null);
                }

                fragments[i] = r.Fragment!;
                partial |= r.Status == LayoutStatus.Partial;
                remainder.Add(r.Remainder ?? EmptyElement.Instance);
            }

            var rowHeight = fragments.Length == 0 ? 0 : fragments.Max(f => f.Height);
            var right = cells.Count == 0 ? 0 : xs[cells.Count - 1] + widths[cells.Count - 1];
            var fragment = new DelegateFragment(right, rowHeight, (dc, box) =>
            {
                for (var i = 0; i < fragments.Length; i++)
                {
                    fragments[i].Draw(dc, new Box(box.X + xs[i], box.Y, widths[i], box.Height));
                }
            });

            return partial ? (LayoutStatus.Partial, fragment, remainder) : (LayoutStatus.Full, fragment, null);
        }
    }

    internal sealed class RowElement : Element
    {
        public RowElement(List<SizeSpec> specs, List<Element> items, double spacing)
        {
            Specs = specs;
            Items = items;
            Spacing = spacing;
        }

        public List<SizeSpec> Specs { get; }

        public List<Element> Items { get; }

        public double Spacing { get; set; }

        public override double MaxContentWidth(LayoutContext ctx)
        {
            var total = Spacing * Math.Max(0, Items.Count - 1);
            for (var i = 0; i < Items.Count; i++)
            {
                total += Specs[i].Kind == SizeKind.Constant ? Specs[i].Value : Items[i].MaxContentWidth(ctx);
            }

            return total;
        }

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            var widths = CellLayout.Widths(ctx, Specs, Items, width, Spacing);
            var xs = new double[widths.Length];
            for (var i = 1; i < widths.Length; i++)
            {
                xs[i] = xs[i - 1] + widths[i - 1] + Spacing;
            }

            var (status, fragment, remainder) = CellLayout.Layout(ctx, Items, xs, widths, height, atTop);
            return status switch
            {
                LayoutStatus.Full => LayoutResult.Full(fragment!),
                LayoutStatus.Partial => LayoutResult.Partial(fragment!, new RowElement(Specs, remainder!, Spacing)),
                _ => LayoutResult.None,
            };
        }
    }

    internal sealed class TableCell
    {
        public TableCell(Container slot, int column, int span)
        {
            Slot = slot;
            Column = column;
            Span = span;
        }

        public Container Slot { get; }

        public int Column { get; }

        public int Span { get; }
    }

    internal sealed class TableElement : Element
    {
        public TableElement(List<SizeSpec> columns, List<List<TableCell>> header, List<List<TableCell>> rows)
        {
            Columns = columns;
            Header = header;
            Rows = rows;
        }

        public List<SizeSpec> Columns { get; }

        public List<List<TableCell>> Header { get; }

        public List<List<TableCell>> Rows { get; }

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            var widths = CellLayout.Widths(ctx, Columns, null, width, 0);
            var placed = new List<(Fragment Fragment, double Y)>();
            var y = 0.0;
            foreach (var row in Header)
            {
                var (status, fragment, _) = LayoutRow(ctx, row, widths, height - y, atTop && y <= 0.001);
                if (status != LayoutStatus.Full)
                {
                    return LayoutResult.None;
                }

                placed.Add((fragment!, y));
                y += fragment!.Height;
            }

            for (var i = 0; i < Rows.Count; i++)
            {
                var first = placed.Count == Header.Count;
                var (status, fragment, remainder) = LayoutRow(ctx, Rows[i], widths, height - y, atTop && first);
                if (status == LayoutStatus.Full)
                {
                    placed.Add((fragment!, y));
                    y += fragment!.Height;
                    continue;
                }

                // Rows stay whole and move to the next page, unless one is taller than a page.
                if (status == LayoutStatus.Partial && first && atTop)
                {
                    placed.Add((fragment!, y));
                    y += fragment!.Height;
                    var rest = new List<List<TableCell>> { remainder! };
                    rest.AddRange(Rows.Skip(i + 1));
                    return LayoutResult.Partial(Fragment(placed, y, width), new TableElement(Columns, Header, rest));
                }

                if (first)
                {
                    return LayoutResult.None;
                }

                return LayoutResult.Partial(Fragment(placed, y, width), new TableElement(Columns, Header, Rows.Skip(i).ToList()));
            }

            return LayoutResult.Full(Fragment(placed, y, width));
        }

        private static (LayoutStatus Status, Fragment? Fragment, List<TableCell>? Remainder) LayoutRow(
            LayoutContext ctx, List<TableCell> row, double[] widths, double height, bool atTop)
        {
            var columnX = new double[widths.Length + 1];
            for (var c = 0; c < widths.Length; c++)
            {
                columnX[c + 1] = columnX[c] + widths[c];
            }

            var xs = row.Select(c => columnX[c.Column]).ToList();
            var ws = row.Select(c => columnX[c.Column + c.Span] - columnX[c.Column]).ToList();
            var (status, fragment, remainder) = CellLayout.Layout(ctx, row.Select(c => c.Slot.Content).ToList(), xs, ws, height, atTop);
            var rest = remainder?.Select((e, i) => new TableCell(new Container(e), row[i].Column, row[i].Span)).ToList();
            return (status, fragment, rest);
        }

        private static Fragment Fragment(List<(Fragment Fragment, double Y)> placed, double height, double width) =>
            new DelegateFragment(width, height, (dc, box) =>
            {
                foreach (var (fragment, y) in placed)
                {
                    fragment.Draw(dc, new Box(box.X, box.Y + y, box.Width, fragment.Height));
                }
            });
    }
}

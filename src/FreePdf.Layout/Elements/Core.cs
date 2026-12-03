using System;
using FreePdf.Layout.Writing;

namespace FreePdf.Layout.Elements
{
    /// <summary>A rectangle in page space, measured in points from the top-left corner of the page.</summary>
    internal readonly struct Box
    {
        public Box(double x, double y, double width, double height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public double X { get; }

        public double Y { get; }

        public double Width { get; }

        public double Height { get; }

        public Box Inset(double left, double top, double right, double bottom) =>
            new Box(X + left, Y + top, Math.Max(0, Width - left - right), Math.Max(0, Height - top - bottom));
    }

    /// <summary>The laid-out, ready-to-draw part of an element that went on one page.</summary>
    internal abstract class Fragment
    {
        protected Fragment(double width, double height)
        {
            Width = width;
            Height = height;
        }

        /// <summary>The width the content needs.</summary>
        public double Width { get; }

        /// <summary>The height the content needs.</summary>
        public double Height { get; }

        /// <summary>Draws into <paramref name="box"/>, which the parent allocated and is at least the natural size.</summary>
        public abstract void Draw(DrawContext dc, Box box);
    }

    internal sealed class DelegateFragment : Fragment
    {
        private readonly Action<DrawContext, Box> _draw;

        public DelegateFragment(double width, double height, Action<DrawContext, Box> draw)
            : base(width, height) => _draw = draw;

        public static Fragment Empty { get; } = new DelegateFragment(0, 0, (dc, box) => { });

        public override void Draw(DrawContext dc, Box box) => _draw(dc, box);
    }

    internal enum LayoutStatus
    {
        /// <summary>Everything fitted.</summary>
        Full,

        /// <summary>Part fitted; <see cref="LayoutResult.Remainder"/> continues on the next page.</summary>
        Partial,

        /// <summary>Nothing fitted; the element must move to the next page.</summary>
        None,
    }

    internal readonly struct LayoutResult
    {
        private LayoutResult(LayoutStatus status, Fragment? fragment, Element? remainder)
        {
            Status = status;
            Fragment = fragment;
            Remainder = remainder;
        }

        public LayoutStatus Status { get; }

        public Fragment? Fragment { get; }

        public Element? Remainder { get; }

        public static LayoutResult None => new LayoutResult(LayoutStatus.None, null, null);

        public static LayoutResult Full(Fragment fragment) => new LayoutResult(LayoutStatus.Full, fragment, null);

        public static LayoutResult Partial(Fragment fragment, Element remainder) => new LayoutResult(LayoutStatus.Partial, fragment, remainder);
    }

    /// <summary>State that flows down the tree while laying out a page.</summary>
    internal sealed class LayoutContext
    {
        public LayoutContext(TextStyle style, int pageNumber, int? totalPages)
        {
            Style = style;
            PageNumber = pageNumber;
            TotalPages = totalPages;
        }

        /// <summary>The fully resolved default text style here.</summary>
        public TextStyle Style { get; set; }

        public int PageNumber { get; }

        /// <summary>Known on the second layout pass only.</summary>
        public int? TotalPages { get; }

        /// <summary>Set when some text showed the page count, which forces a second pass.</summary>
        public bool UsedTotalPages { get; set; }
    }

    /// <summary>A node in the document tree. Elements are immutable descriptions and can be laid out many times.</summary>
    internal abstract class Element
    {
        /// <summary>
        /// Lays the element out in an area <paramref name="width"/> wide with <paramref name="height"/>
        /// left on the page. <paramref name="atTop"/> is true when nothing is above it on this page,
        /// so moving to the next page would not help.
        /// </summary>
        public abstract LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop);

        /// <summary>The width the content would take without wrapping; infinite if it fills whatever it gets.</summary>
        public virtual double MaxContentWidth(LayoutContext ctx) => double.PositiveInfinity;
    }

    internal sealed class EmptyElement : Element
    {
        public static EmptyElement Instance { get; } = new EmptyElement();

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop) => LayoutResult.Full(DelegateFragment.Empty);

        public override double MaxContentWidth(LayoutContext ctx) => 0;
    }
}

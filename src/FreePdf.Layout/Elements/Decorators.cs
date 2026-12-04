using System;
using FreePdf.Layout.Writing;
using FreePdf.Layout.Images;

namespace FreePdf.Layout.Elements
{
    /// <summary>An element that wraps one child and is copied onto each page the child spans.</summary>
    internal abstract class Decorator : Element
    {
        protected Decorator(Container inner) => Inner = inner;

        public Container Inner { get; }

        protected Element Child => Inner.Content;

        protected Element Continue(Element remainder) => With(new Container(remainder));

        /// <summary>A copy of this decorator around another child.</summary>
        protected abstract Element With(Container inner);

        public override double MaxContentWidth(LayoutContext ctx) => Child.MaxContentWidth(ctx);

        protected LayoutResult Wrap(LayoutResult r, Func<Fragment, Fragment> wrap) => r.Status switch
        {
            LayoutStatus.Full => LayoutResult.Full(wrap(r.Fragment!)),
            LayoutStatus.Partial => LayoutResult.Partial(wrap(r.Fragment!), Continue(r.Remainder!)),
            _ => LayoutResult.None,
        };
    }

    internal sealed class PaddingElement : Decorator
    {
        private readonly double _left, _top, _right, _bottom;

        public PaddingElement(Container inner, double left, double top, double right, double bottom)
            : base(inner)
        {
            _left = left;
            _top = top;
            _right = right;
            _bottom = bottom;
        }

        protected override Element With(Container inner) => new PaddingElement(inner, _left, _top, _right, _bottom);

        public override double MaxContentWidth(LayoutContext ctx) => Child.MaxContentWidth(ctx) + _left + _right;

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            if (_top + _bottom > height + 0.001)
            {
                return LayoutResult.None;
            }

            var r = Child.Layout(ctx, Math.Max(0, width - _left - _right), height - _top - _bottom, atTop);
            return Wrap(r, f => new DelegateFragment(f.Width + _left + _right, f.Height + _top + _bottom,
                (dc, box) => f.Draw(dc, box.Inset(_left, _top, _right, _bottom))));
        }
    }

    internal sealed class BackgroundElement : Decorator
    {
        private readonly PdfColor _color;

        public BackgroundElement(Container inner, PdfColor color)
            : base(inner) => _color = color;

        protected override Element With(Container inner) => new BackgroundElement(inner, _color);

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop) =>
            Wrap(Child.Layout(ctx, width, height, atTop), f => new DelegateFragment(f.Width, f.Height, (dc, box) =>
            {
                dc.FillRect(box, _color);
                f.Draw(dc, box);
            }));
    }

    internal sealed class BorderElement : Decorator
    {
        private readonly double _left, _top, _right, _bottom;
        private readonly PdfColor _color;

        public BorderElement(Container inner, double left, double top, double right, double bottom, PdfColor color)
            : base(inner)
        {
            _left = left;
            _top = top;
            _right = right;
            _bottom = bottom;
            _color = color;
        }

        protected override Element With(Container inner) => new BorderElement(inner, _left, _top, _right, _bottom, _color);

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop) =>
            Wrap(Child.Layout(ctx, width, height, atTop), f => new DelegateFragment(f.Width, f.Height, (dc, box) =>
            {
                f.Draw(dc, box);

                // Each side is a filled strip centred on the box edge, so adjoining cells share one line.
                if (_top > 0)
                {
                    dc.FillRect(new Box(box.X - (_left / 2), box.Y - (_top / 2), box.Width + ((_left + _right) / 2), _top), _color);
                }

                if (_bottom > 0)
                {
                    dc.FillRect(new Box(box.X - (_left / 2), box.Y + box.Height - (_bottom / 2), box.Width + ((_left + _right) / 2), _bottom), _color);
                }

                if (_left > 0)
                {
                    dc.FillRect(new Box(box.X - (_left / 2), box.Y - (_top / 2), _left, box.Height + ((_top + _bottom) / 2)), _color);
                }

                if (_right > 0)
                {
                    dc.FillRect(new Box(box.X + box.Width - (_right / 2), box.Y - (_top / 2), _right, box.Height + ((_top + _bottom) / 2)), _color);
                }
            }));
    }

    internal enum HAlign
    {
        None,
        Left,
        Center,
        Right,
    }

    internal enum VAlign
    {
        None,
        Top,
        Middle,
        Bottom,
    }

    /// <summary>Gives the child only the width it needs and positions it in the space allocated.</summary>
    internal sealed class AlignElement : Decorator
    {
        private readonly HAlign _h;
        private readonly VAlign _v;

        public AlignElement(Container inner, HAlign h, VAlign v)
            : base(inner)
        {
            _h = h;
            _v = v;
        }

        protected override Element With(Container inner) => new AlignElement(inner, _h, _v);

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            var childWidth = _h == HAlign.None ? width : Math.Min(width, Child.MaxContentWidth(ctx));
            return Wrap(Child.Layout(ctx, childWidth, height, atTop), f => new DelegateFragment(_h == HAlign.None ? f.Width : width, f.Height, (dc, box) =>
            {
                var w = _h == HAlign.None ? box.Width : Math.Min(box.Width, f.Width);
                var h = _v == VAlign.None ? box.Height : Math.Min(box.Height, f.Height);
                var x = _h == HAlign.Center ? box.X + ((box.Width - w) / 2) : _h == HAlign.Right ? box.X + box.Width - w : box.X;
                var y = _v == VAlign.Middle ? box.Y + ((box.Height - h) / 2) : _v == VAlign.Bottom ? box.Y + box.Height - h : box.Y;
                f.Draw(dc, new Box(x, y, w, h));
            }));
        }
    }

    internal sealed class ConstrainedElement : Decorator
    {
        private readonly double? _minWidth, _maxWidth, _minHeight, _maxHeight;

        public ConstrainedElement(Container inner, double? minWidth, double? maxWidth, double? minHeight, double? maxHeight)
            : base(inner)
        {
            _minWidth = minWidth;
            _maxWidth = maxWidth;
            _minHeight = minHeight;
            _maxHeight = maxHeight;
        }

        protected override Element With(Container inner) => new ConstrainedElement(inner, _minWidth, _maxWidth, _minHeight, _maxHeight);

        public override double MaxContentWidth(LayoutContext ctx)
        {
            var w = Child.MaxContentWidth(ctx);
            if (_maxWidth is double max)
            {
                w = double.IsInfinity(w) ? max : Math.Min(w, max);
            }

            return Math.Max(w, _minWidth ?? 0);
        }

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            // Content that must be taller than the space left moves on; on an empty page that
            // becomes a "does not fit" error instead of being silently cut off.
            if (_minHeight is double minH && minH > height + 0.001)
            {
                return LayoutResult.None;
            }

            var w = Math.Min(width, _maxWidth ?? width);
            var h = Math.Min(height, _maxHeight ?? height);
            return Wrap(Child.Layout(ctx, w, h, atTop), f =>
            {
                var fragmentWidth = Math.Min(w, Math.Max(f.Width, _minWidth ?? 0));
                var fragmentHeight = Math.Min(height, Math.Max(f.Height, _minHeight ?? 0));
                return new DelegateFragment(fragmentWidth, fragmentHeight, (dc, box) => f.Draw(dc, new Box(
                    box.X,
                    box.Y,
                    _maxWidth.HasValue ? Math.Min(box.Width, w) : box.Width,
                    _maxHeight.HasValue ? Math.Min(box.Height, h) : box.Height)));
            });
        }
    }

    /// <summary>Moves the child to the next page rather than splitting it, unless it is taller than a page.</summary>
    internal sealed class KeepTogetherElement : Decorator
    {
        public KeepTogetherElement(Container inner)
            : base(inner)
        {
        }

        protected override Element With(Container inner) => inner.Content;

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            var r = Child.Layout(ctx, width, height, atTop);
            return r.Status == LayoutStatus.Partial && !atTop ? LayoutResult.None : Wrap(r, f => f);
        }
    }

    /// <summary>Starts a new page unless at least the given height is left.</summary>
    internal sealed class EnsureSpaceElement : Decorator
    {
        private readonly double _space;

        public EnsureSpaceElement(Container inner, double space)
            : base(inner) => _space = space;

        protected override Element With(Container inner) => inner.Content;

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop) =>
            height < _space && !atTop ? LayoutResult.None : Wrap(Child.Layout(ctx, width, height, atTop), f => f);
    }

    internal sealed class PageBreakElement : Element
    {
        public override double MaxContentWidth(LayoutContext ctx) => 0;

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop) =>
            atTop ? LayoutResult.Full(DelegateFragment.Empty) : LayoutResult.Partial(DelegateFragment.Empty, EmptyElement.Instance);
    }

    internal sealed class HyperlinkElement : Decorator
    {
        private readonly string _uri;

        public HyperlinkElement(Container inner, string uri)
            : base(inner) => _uri = uri;

        protected override Element With(Container inner) => new HyperlinkElement(inner, _uri);

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop) =>
            Wrap(Child.Layout(ctx, width, height, atTop), f => new DelegateFragment(f.Width, f.Height, (dc, box) =>
            {
                f.Draw(dc, box);
                dc.AddLink(new Box(box.X, box.Y, Math.Min(box.Width, Math.Max(f.Width, 1)), Math.Min(box.Height, f.Height)), _uri);
            }));
    }

    internal sealed class TextStyleElement : Decorator
    {
        private readonly Func<TextStyle, TextStyle> _style;

        public TextStyleElement(Container inner, Func<TextStyle, TextStyle> style)
            : base(inner) => _style = style;

        protected override Element With(Container inner) => new TextStyleElement(inner, _style);

        public override double MaxContentWidth(LayoutContext ctx) => Scoped(ctx, () => Child.MaxContentWidth(ctx));

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop) =>
            Scoped(ctx, () => Wrap(Child.Layout(ctx, width, height, atTop), f => f));

        private T Scoped<T>(LayoutContext ctx, Func<T> action)
        {
            var saved = ctx.Style;
            ctx.Style = _style(TextStyle.Default).InheritFrom(saved);
            try
            {
                return action();
            }
            finally
            {
                ctx.Style = saved;
            }
        }
    }

    internal sealed class LineElement : Element
    {
        private readonly bool _vertical;
        private readonly double _thickness;

        public LineElement(bool vertical, double thickness)
        {
            _vertical = vertical;
            _thickness = thickness;
        }

        public PdfColor Color { get; set; } = PdfColor.Black;

        /// <summary>Dash and gap lengths in points; 0 for a solid line.</summary>
        public double Dash { get; set; }

        public double Gap { get; set; }

        public override double MaxContentWidth(LayoutContext ctx) => _vertical ? _thickness : double.PositiveInfinity;

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            if (!_vertical && _thickness > height + 0.001)
            {
                return LayoutResult.None;
            }

            var color = Color;
            return LayoutResult.Full(_vertical
                ? new DelegateFragment(_thickness, 0, (dc, box) => Draw(dc, box.Y, box.Height, (from, length) => new Box(box.X, from, _thickness, length), color))
                : new DelegateFragment(width, _thickness, (dc, box) => Draw(dc, box.X, box.Width, (from, length) => new Box(from, box.Y, length, _thickness), color)));
        }

        private void Draw(DrawContext dc, double start, double length, Func<double, double, Box> segment, PdfColor color)
        {
            if (Dash <= 0)
            {
                dc.FillRect(segment(start, length), color);
                return;
            }

            for (var at = 0.0; at < length; at += Dash + Gap)
            {
                dc.FillRect(segment(start + at, Math.Min(Dash, length - at)), color);
            }
        }
    }

    internal enum ImageScaling
    {
        FitWidth,
        FitHeight,
        FitArea,
        Natural,
    }

    internal sealed class ImageElement : Element
    {
        private readonly ImageData _image;

        public ImageElement(ImageData image) => _image = image;

        public ImageScaling Scaling { get; set; } = ImageScaling.FitWidth;

        public override double MaxContentWidth(LayoutContext ctx) => _image.NaturalWidth;

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            var ratio = _image.NaturalHeight / _image.NaturalWidth;
            double w, h;
            switch (Scaling)
            {
                case ImageScaling.Natural:
                    w = Math.Min(width, _image.NaturalWidth);
                    h = w * ratio;
                    break;
                case ImageScaling.FitHeight:
                    h = height;
                    w = h / ratio;
                    if (w > width)
                    {
                        w = width;
                        h = w * ratio;
                    }

                    break;
                case ImageScaling.FitArea:
                    w = width;
                    h = w * ratio;
                    if (h > height)
                    {
                        h = height;
                        w = h / ratio;
                    }

                    break;
                default:
                    w = width;
                    h = w * ratio;
                    break;
            }

            if (h > height + 0.001)
            {
                if (!atTop)
                {
                    return LayoutResult.None;
                }

                // Taller than a whole page: shrink it to fit rather than fail.
                h = height;
                w = h / ratio;
            }

            var image = _image;
            return LayoutResult.Full(new DelegateFragment(w, h, (dc, box) =>
                dc.Image(image, new Box(box.X, box.Y, Math.Min(w, box.Width), Math.Min(h, box.Height)))));
        }
    }
}

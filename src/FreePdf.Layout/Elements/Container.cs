using System;

namespace FreePdf.Layout.Elements
{
    /// <summary>A slot that holds at most one element. The fluent API fills it.</summary>
    internal sealed class Container : IContainer
    {
        public Container()
        {
        }

        public Container(Element child) => Child = child;

        public Element? Child { get; private set; }

        public Element Content => Child ?? EmptyElement.Instance;

        public T Set<T>(T element)
            where T : Element
        {
            if (Child != null)
            {
                throw new InvalidOperationException(
                    "This container already has content. Each container holds one element; use Column or Row to put several things in one place.");
            }

            Child = element;
            return element;
        }
    }
}

namespace FreePdf.Layout.Elements
{
    /// <summary>Refers to a container that the caller may fill after the parent was built.</summary>
    internal sealed class SlotElement : Element
    {
        private readonly Container _slot;

        public SlotElement(Container slot) => _slot = slot;

        public override double MaxContentWidth(LayoutContext ctx) => _slot.Content.MaxContentWidth(ctx);

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop) => _slot.Content.Layout(ctx, width, height, atTop);
    }
}

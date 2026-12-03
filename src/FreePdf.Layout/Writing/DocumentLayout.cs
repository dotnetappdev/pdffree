using System;
using System.Collections.Generic;
using FreePdf.Layout.Elements;

namespace FreePdf.Layout.Writing
{
    internal sealed class PageLayout
    {
        public PageLayout(PageDescriptor section, int number)
        {
            Section = section;
            Number = number;
        }

        public PageDescriptor Section { get; }

        public int Number { get; }

        public Fragment? Background { get; set; }

        public Fragment? Header { get; set; }

        public Fragment? Body { get; set; }

        public Fragment? Footer { get; set; }

        public Fragment? Foreground { get; set; }
    }

    /// <summary>Splits each section's content into pages.</summary>
    internal static class DocumentLayout
    {
        private const int MaxPages = 100_000;

        public static List<PageLayout> Run(DocumentDescriptor document)
        {
            var (pages, usedTotal) = Pass(document, null);
            if (usedTotal)
            {
                // Page counts were shown: lay out again with the real total. A total with more
                // digits than the estimate could in theory change the count; take that result.
                (pages, _) = Pass(document, pages.Count);
            }

            return pages;
        }

        private static (List<PageLayout> Pages, bool UsedTotal) Pass(DocumentDescriptor document, int? total)
        {
            var pages = new List<PageLayout>();
            var usedTotal = false;
            if (document.Sections.Count == 0)
            {
                throw new DocumentLayoutException("The document has no pages. Add one with Page(...).");
            }

            foreach (var section in document.Sections)
            {
                var style = section.Style == null ? document.Style : section.Style(TextStyle.Default).InheritFrom(document.Style);
                var size = section.SizeValue;
                var width = size.Width - section.Left - section.Right;
                var height = size.Height - section.Top - section.Bottom;
                if (width <= 0 || height <= 0)
                {
                    throw new DocumentLayoutException($"The margins leave no room on a {size} page.");
                }

                Element? remaining = section.ContentSlot.Content;
                var emptyPages = 0;
                while (remaining != null)
                {
                    if (pages.Count >= MaxPages)
                    {
                        throw new DocumentLayoutException($"The document grew past {MaxPages} pages; some content may be repeating itself.");
                    }

                    var page = new PageLayout(section, pages.Count + 1);
                    var ctx = new LayoutContext(style, page.Number, total);
                    page.Header = Fixed(ctx, section.HeaderSlot, width, height, "header");
                    page.Footer = Fixed(ctx, section.FooterSlot, width, height, "footer");
                    var bodyHeight = height - page.Header.Height - page.Footer.Height;
                    if (bodyHeight <= 0)
                    {
                        throw new DocumentLayoutException("The header and footer leave no room for content.");
                    }

                    var r = remaining.Layout(ctx, width, bodyHeight, true);
                    if (r.Status == LayoutStatus.None)
                    {
                        throw new DocumentLayoutException(
                            $"Content on page {page.Number} does not fit even on an empty page ({width:0.#} × {bodyHeight:0.#} pt). " +
                            "Check for fixed heights, images or table rows larger than the page.");
                    }

                    page.Body = r.Fragment;
                    remaining = r.Remainder;
                    emptyPages = r.Fragment!.Height <= 0.001 && remaining != null ? emptyPages + 1 : 0;
                    if (emptyPages > 3)
                    {
                        throw new DocumentLayoutException($"Content stopped making progress at page {page.Number}.");
                    }

                    page.Background = Fixed(ctx, section.BackgroundSlot, size.Width, size.Height, "background");
                    page.Foreground = Fixed(ctx, section.ForegroundSlot, size.Width, size.Height, "foreground");
                    pages.Add(page);
                    usedTotal |= ctx.UsedTotalPages;
                }
            }

            return (pages, usedTotal);
        }

        private static Fragment Fixed(LayoutContext ctx, Container slot, double width, double height, string what)
        {
            var r = slot.Content.Layout(ctx, width, height, true);
            if (r.Status != LayoutStatus.Full)
            {
                throw new DocumentLayoutException($"The page {what} does not fit on one page.");
            }

            return r.Fragment!;
        }
    }
}

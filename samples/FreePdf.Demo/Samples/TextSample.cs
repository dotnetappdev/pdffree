using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

public sealed class TextOptions
{
    public string Font { get; set; } = FontManager.Serif;
    public double Size { get; set; } = 11;
    public TextAlignment Alignment { get; set; } = TextAlignment.Justify;
    public double LineHeight { get; set; } = 1.4;
}

public static class TextSample
{
    private const string Body =
        "FreePdf lays out text itself: it measures every glyph from the font file, applies kerning, " +
        "breaks lines between words (and inside words that are longer than a line), and moves to the " +
        "next page when the page is full. Only the characters you use are embedded, so files stay small, " +
        "and every character keeps its Unicode value, so text can be searched and copied.";

    public static byte[] Build(TextOptions o) => Document.Create(doc => doc
        .Title("Text and fonts")
        .Page(page =>
        {
            page.Size(PageSize.A5).Margin(16, Unit.Millimetre);
            page.DefaultTextStyle(s => s.FontFamily(o.Font).FontSize(o.Size).LineHeight(o.LineHeight));

            page.Header().PaddingBottom(8).Text("Text and fonts").FontSize(20).Bold().FontColor("#1F4E79");

            page.Content().Column(col =>
            {
                col.Spacing(10);
                col.Item().Text(Body).Align(o.Alignment);

                col.Item().Text(t =>
                {
                    t.Align(o.Alignment);
                    t.Span("Spans can be ");
                    t.Span("bold").Bold();
                    t.Span(", ");
                    t.Span("italic").Italic();
                    t.Span(", ");
                    t.Span("coloured").FontColor("#C62828");
                    t.Span(", ");
                    t.Span("highlighted").BackgroundColor("#FFF59D");
                    t.Span(", ");
                    t.Span("underlined").Underline();
                    t.Span(" or ");
                    t.Span("struck through").Strikethrough();
                    t.Span(", and mix sizes: ");
                    t.Span("big").FontSize(o.Size * 1.8);
                    t.Span(" and ");
                    t.Span("small").FontSize(o.Size * 0.7);
                    t.Span(".");
                });

                col.Item().Text("Unicode: Grüße aus Köln · Français : « élève » · Español: ¿año? · Ελληνικά · Русский · €£¥ ½ ≠ ≤ → ✓");

                col.Item().PaddingTop(6).Text("The bundled families").Bold();
                foreach (var family in new[] { FontManager.Sans, FontManager.Serif, FontManager.Mono })
                {
                    col.Item().Text(t =>
                    {
                        t.Span(family + ": ").FontFamily(family).Bold();
                        t.Span("The quick brown fox jumps over the lazy dog. 0123456789").FontFamily(family);
                    });
                }
            });

            page.Footer().AlignCenter().Text(t =>
            {
                t.Span("Page ");
                t.CurrentPageNumber();
                t.Span(" of ");
                t.TotalPages();
            });
        }))
        .GeneratePdf();
}

using FreePdf.Documents;

namespace FreePdf.Demo.Samples;

public sealed class LetterOptions
{
    public LetterLayout Layout { get; set; } = LetterLayout.Standard;
    public int Paragraphs { get; set; } = 3;
}

public static class LetterSample
{
    private static readonly string[] Text =
    {
        "Thank you for your order of 28 November. We are pleased to confirm that all items are in stock and will be dispatched from our warehouse on Monday.",
        "As agreed, the installation team will arrive between 8 and 9 am on the day of delivery. Please make sure the site can be reached by a 7.5 tonne truck and that power is available.",
        "If anything changes on your side, call us on 0117 496 0123 and we will rearrange the date at no cost. We look forward to working with you again.",
        "Our standard terms and conditions apply. A copy is enclosed for your records; please keep it with your contract documents.",
    };

    public static byte[] Build(LetterOptions o)
    {
        var letter = Letter.Create()
            .Layout(o.Layout)
            .From(s => s.Name("Northwind Studio Ltd").Address("12 Harbour Road", "Bristol BS1 5TT").Phone("0117 496 0123").Email("hello@northwind.example"))
            .To(r => r.Name("Ms Dana Whitfield").Address("Contoso Pharmaceuticals", "400 Science Park", "Cambridge CB4 0WS"))
            .Date(new DateTime(2026, 12, 4)).Culture("en-GB")
            .Reference("Your ref", "PO-88213").Reference("Our ref", "NW/DW/117")
            .Subject("Confirmation of your order")
            .Salutation("Dear Ms Whitfield,");

        for (var i = 0; i < o.Paragraphs; i++)
        {
            letter.Paragraph(Text[i % Text.Length]);
        }

        return letter
            .Closing("Yours sincerely,")
            .Signatory("Sam Patel", "Head of Operations")
            .Enclosures("Terms and conditions", "Delivery schedule")
            .PageNumbers()
            .GeneratePdf();
    }
}

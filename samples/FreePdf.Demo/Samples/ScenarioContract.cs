using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

// A services agreement: numbered clauses and sub-clauses with hanging indents, a fee schedule table,
// and a signature block kept together so it is never split across a page break. The footer leaves
// space for initials on every page. The parties are made up, and this is not legal advice.
public static class ScenarioContract
{
    private static readonly (string Title, string[] Clauses)[] Sections =
    {
        ("Definitions", new[]
        {
            "In this Agreement, \"Services\" means the software development and support services described in Schedule 1.",
            "\"Deliverables\" means all documents, code and other materials the Supplier produces for the Customer under this Agreement.",
            "\"Business Day\" means a day other than a Saturday, Sunday or public holiday in England.",
        }),
        ("Term", new[]
        {
            "This Agreement starts on the Effective Date and continues for twelve months unless ended earlier under clause 8.",
            "It renews for further periods of twelve months unless either party gives at least sixty days' written notice before the end of the current period.",
        }),
        ("The Services", new[]
        {
            "The Supplier will provide the Services with reasonable skill and care and in line with good industry practice.",
            "The Supplier will assign suitably qualified staff and will tell the Customer in advance of any change to the named lead developer.",
            "The Customer will give the Supplier timely access to its systems, information and staff as reasonably needed.",
        }),
        ("Fees and payment", new[]
        {
            "The Customer will pay the fees set out in Schedule 1. Fees are exclusive of VAT, which is payable in addition.",
            "The Supplier will invoice monthly in arrears. Invoices are payable within thirty days of receipt.",
            "If an invoice is not paid on time, the Supplier may charge interest at 4% a year above the Bank of England base rate.",
        }),
        ("Intellectual property", new[]
        {
            "On payment in full, all rights in the Deliverables pass to the Customer.",
            "The Supplier keeps all rights in its pre-existing materials and grants the Customer a perpetual licence to use them as part of the Deliverables.",
        }),
        ("Confidentiality", new[]
        {
            "Each party will keep the other's confidential information secret and use it only to perform this Agreement.",
            "This clause survives the end of this Agreement for five years.",
        }),
        ("Liability", new[]
        {
            "Neither party limits its liability for death or personal injury caused by negligence, or for fraud.",
            "Subject to clause 7.1, each party's total liability in each year is limited to the fees paid in that year.",
        }),
        ("Termination", new[]
        {
            "Either party may end this Agreement at once by notice if the other commits a material breach and does not fix it within thirty days of being asked to.",
            "On termination the Customer will pay for all Services performed up to the date of termination.",
        }),
        ("General", new[]
        {
            "This Agreement is the entire agreement between the parties about its subject matter.",
            "This Agreement is governed by the law of England and Wales, and the courts of England have exclusive jurisdiction.",
        }),
    };

    public static byte[] Build(ScenarioOptions o)
    {
        var sections = Sections.Take(Math.Min(Sections.Length, 3 + o.Size * 2)).ToList();

        return Document.Create(doc => doc
            .Title("Services Agreement")
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(22, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(10).LineHeight(1.4).FontFamily("Liberation Serif"));

                page.Content().Column(col =>
                {
                    col.Spacing(8);
                    col.Item().AlignCenter().Text("SERVICES AGREEMENT").FontSize(18).Bold();
                    col.Item().AlignCenter().Text("Dated 1 April 2027").Italic();
                    col.Item().PaddingTop(8).Text("Parties").Bold().FontSize(12);
                    Numbered(col, "(1)", "NORTHWIND STUDIO LTD, a company registered in England with number 01234567, whose registered office is at 12 Harbour Road, Bristol BS1 5TT (the \"Supplier\"); and");
                    Numbered(col, "(2)", "CONTOSO PHARMACEUTICALS LTD, a company registered in England with number 07654321, whose registered office is at 400 Science Park, Cambridge CB4 0WS (the \"Customer\").");

                    for (var s = 0; s < sections.Count; s++)
                    {
                        var (title, clauses) = sections[s];
                        col.Item().PaddingTop(6).Row(row =>
                        {
                            row.ConstantItem(30).Text($"{s + 1}.").Bold().FontSize(12);
                            row.RelativeItem().Text(title.ToUpperInvariant()).Bold().FontSize(12);
                        });
                        for (var c = 0; c < clauses.Length; c++)
                        {
                            Numbered(col, $"{s + 1}.{c + 1}", clauses[c]);
                        }
                    }

                    col.Item().PaddingTop(10).Text("SCHEDULE 1: SERVICES AND FEES").Bold().FontSize(12);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c => c.RelativeColumn(3).RelativeColumn().RelativeColumn());
                        foreach (var h in new[] { "Service", "Rate", "Estimate" })
                        {
                            table.Cell().Background(o.Accent).Padding(5).Text(h).Bold().FontColor("#FFFFFF").FontFamily("Liberation Sans");
                        }

                        foreach (var (service, rate, estimate) in new[]
                        {
                            ("Lead developer", "£720 / day", "£86,400"), ("Developer", "£560 / day", "£134,400"),
                            ("Quality assurance", "£480 / day", "£28,800"), ("Support (business hours)", "£2,400 / month", "£28,800"),
                        })
                        {
                            table.Cell().BorderBottom(0.5, "#D1D5DB").Padding(5).Text(service);
                            table.Cell().BorderBottom(0.5, "#D1D5DB").Padding(5).Text(rate);
                            table.Cell().BorderBottom(0.5, "#D1D5DB").Padding(5).Text(estimate).AlignRight();
                        }
                    });

                    // Never split the signatures from each other or from their heading.
                    col.Item().PaddingTop(16).KeepTogether().Column(sig =>
                    {
                        sig.Item().Text("Signed by the parties on the date at the top of this Agreement.").Italic();
                        sig.Item().PaddingTop(30).Row(row =>
                        {
                            row.Spacing(30);
                            foreach (var (party, name) in new[] { ("For the Supplier", "Sam Patel, Director"), ("For the Customer", "Dana Whitfield, Head of Procurement") })
                            {
                                row.RelativeItem().Column(c =>
                                {
                                    c.Item().Text(party).Bold();
                                    c.Item().PaddingTop(34).LineHorizontal(0.75);
                                    c.Item().Text(name);
                                    c.Item().PaddingTop(16).Text("Date: ____________________");
                                });
                            }
                        });
                    });
                });

                page.Footer().BorderTop(0.5, "#9CA3AF").PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Text("Initials: Supplier ______   Customer ______").FontSize(8);
                    row.AutoItem().Text(t =>
                    {
                        t.DefaultStyle(s => s.FontSize(8));
                        t.Span("Page ");
                        t.CurrentPageNumber();
                        t.Span(" of ");
                        t.TotalPages();
                    });
                });
            }))
            .GeneratePdf();
    }

    // A hanging indent: the number in a fixed-width column, the text wrapping beside it.
    private static void Numbered(ColumnDescriptor col, string number, string text) => col.Item().Row(row =>
    {
        row.ConstantItem(30).Text(number);
        row.RelativeItem().Text(text).Justify();
    });
}

using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

// Course certificates on landscape A4, one per page. A double border comes from two nested borders
// with padding between them; a QR code lets anyone check the certificate online.
public static class ScenarioCertificates
{
    private static readonly string[] People =
    {
        "Dana Whitfield", "Sam Okafor", "Priya Shah", "Tom Brennan", "Aiko Tanaka",
        "Lucas Moreau", "Fatima Rahman", "Owen Griffiths", "Elena Rossi", "Kwame Mensah",
    };

    public static byte[] Build(ScenarioOptions o)
    {
        var names = People.Take(2 * o.Size).ToList();

        return Document.Create(doc => doc
            .Title("Certificates of completion")
            .Page(page =>
            {
                page.Size(PageSize.A4.Landscape()).Margin(12, Unit.Millimetre);
                page.PageColor("#FFFDF7");

                page.Content().Column(col =>
                {
                    for (var i = 0; i < names.Count; i++)
                    {
                        if (i > 0)
                        {
                            col.Item().PageBreak();
                        }

                        var id = $"CERT-2027-{4410 + i * 17}";
                        col.Item().Height(186, Unit.Millimetre).Border(3, o.Accent).Padding(5).Border(0.75, o.Accent)
                            .PaddingVertical(16, Unit.Millimetre).PaddingHorizontal(22, Unit.Millimetre).Column(c =>
                            {
                                c.Spacing(6);
                                c.Item().AlignCenter().Width(46).Image(o.Logo);
                                c.Item().AlignCenter().Text("FREEPDF ACADEMY").FontSize(11).Bold().FontColor(o.Accent);
                                c.Item().PaddingTop(10).AlignCenter().Text("Certificate of Completion").FontSize(34).FontFamily("Liberation Serif").Italic();
                                c.Item().AlignCenter().Text("This is to certify that").FontSize(12).FontColor("#4B5563");
                                c.Item().PaddingTop(6).AlignCenter().Text(names[i]).FontSize(30).Bold().FontFamily("Liberation Serif");
                                c.Item().AlignCenter().Width(320).LineHorizontal(0.75).LineColor("#9CA3AF");
                                c.Item().PaddingTop(6).AlignCenter().Text(t =>
                                {
                                    t.AlignCenter();
                                    t.DefaultStyle(s => s.FontSize(12).FontColor("#374151"));
                                    t.Span("has successfully completed ");
                                    t.Span("Generating PDFs with .NET").Bold();
                                    t.Line("");
                                    t.Span("16 hours of guided study, awarded on 18 June 2027");
                                });

                                c.Item().PaddingTop(24).Row(row =>
                                {
                                    row.Spacing(30);
                                    Signature(row.RelativeItem(), "Dr Helen Carter", "Director of Studies");
                                    row.ConstantItem(84).Column(qr =>
                                    {
                                        qr.Item().QrCode($"https://academy.example/verify/{id}").Color(o.Accent);
                                        qr.Item().AlignCenter().Text(id).FontSize(6.5).FontColor("#6B7280");
                                    });
                                    Signature(row.RelativeItem(), "Marcus Bell", "Course Lead");
                                });
                            });
                    }
                });
            }))
            .GeneratePdf();
    }

    private static void Signature(IContainer container, string name, string role) => container.AlignBottom().Column(c =>
    {
        c.Item().Text(name).FontFamily("Liberation Serif").Italic().FontSize(16).AlignCenter();
        c.Item().LineHorizontal(0.75);
        c.Item().PaddingTop(2).Text(role).FontSize(9).FontColor("#6B7280").AlignCenter();
    });
}

using System.Globalization;
using FreePdf.Layout;
using T = (string Test, double Value, string Units, double Low, double High);

namespace FreePdf.Demo.Samples;

// A laboratory report: patient details, results grouped by panel with reference ranges, and values
// outside the range flagged H or L in red. Each panel is kept together so it never splits across pages.
// The patient, clinic and results are made up.
public static class ScenarioLabReport
{
    private static readonly CultureInfo Gb = CultureInfo.GetCultureInfo("en-GB");

    private static readonly (string Panel, T[] Tests)[] Panels =
    {
        ("Full blood count", new T[]
        {
            ("Haemoglobin", 128.0, "g/L", 115, 165), ("White cell count", 11.8, "×10⁹/L", 4.0, 11.0),
            ("Platelets", 262, "×10⁹/L", 150, 400), ("Neutrophils", 8.1, "×10⁹/L", 2.0, 7.5),
            ("Lymphocytes", 2.4, "×10⁹/L", 1.0, 4.0), ("MCV", 88, "fL", 80, 100),
        }),
        ("Lipid profile", new T[]
        {
            ("Total cholesterol", 6.1, "mmol/L", 0, 5.0), ("LDL cholesterol", 3.9, "mmol/L", 0, 3.0),
            ("HDL cholesterol", 1.4, "mmol/L", 1.0, 3.0), ("Triglycerides", 1.6, "mmol/L", 0, 1.7),
        }),
        ("Kidney function", new T[]
        {
            ("Sodium", 139, "mmol/L", 133, 146), ("Potassium", 5.6, "mmol/L", 3.5, 5.3),
            ("Creatinine", 74, "µmol/L", 45, 84), ("eGFR", 88, "mL/min/1.73m²", 60, 200),
        }),
        ("Liver function", new T[]
        {
            ("ALT", 31, "U/L", 0, 33), ("ALP", 82, "U/L", 30, 130), ("Bilirubin", 23, "µmol/L", 0, 21), ("Albumin", 41, "g/L", 35, 50),
        }),
        ("Thyroid", new T[] { ("TSH", 2.1, "mU/L", 0.27, 4.2), ("Free T4", 15.2, "pmol/L", 12, 22) }),
        ("Diabetes", new T[] { ("HbA1c", 44.0, "mmol/mol", 20, 41), ("Fasting glucose", 5.9, "mmol/L", 3.0, 6.0) }),
        ("Iron studies", new T[] { ("Ferritin", 18.0, "µg/L", 15, 150), ("Transferrin saturation", 14, "%", 20, 50) }),
    };

    public static byte[] Build(ScenarioOptions o)
    {
        var panels = Panels.Take(Math.Min(Panels.Length, 2 + o.Size)).ToList();
        var abnormal = panels.SelectMany(p => p.Tests).Count(t => t.Value < t.Low || t.Value > t.High);

        return Document.Create(doc => doc
            .Title("Laboratory report")
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(15, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(9));

                page.Header().PaddingBottom(8).Row(row =>
                {
                    row.ConstantItem(32).Image(o.Logo);
                    row.RelativeItem().PaddingLeft(8).AlignMiddle().Column(c =>
                    {
                        c.Item().Text("Riverside Pathology").FontSize(15).Bold().FontColor(o.Accent);
                        c.Item().Text("Clinical biochemistry and haematology").FontColor("#6B7280");
                    });
                    row.AutoItem().AlignMiddle().Background("#FEE2E2").PaddingVertical(4).PaddingHorizontal(8)
                        .Text("CONFIDENTIAL").Bold().FontColor("#991B1B").FontSize(8);
                });

                page.Content().Column(col =>
                {
                    col.Spacing(12);
                    col.Item().Background("#F3F4F6").Padding(10).Table(table =>
                    {
                        table.ColumnsDefinition(c => c.RelativeColumn().RelativeColumn(1.3).RelativeColumn().RelativeColumn());
                        foreach (var (label, value) in new[]
                        {
                            ("Patient", "Dana WHITFIELD"), ("Date of birth", "14/02/1986 (40 y)"),
                            ("NHS number", "999 123 4567"), ("Sex", "Female"),
                            ("Requested by", "Dr A. Patel, Elm Surgery"), ("Collected", "02/03/2027 08:42"),
                            ("Specimen", "Blood, fasting"), ("Reported", "02/03/2027 14:10"),
                        })
                        {
                            table.Cell().PaddingVertical(2).Text(label).FontColor("#6B7280");
                            table.Cell().PaddingVertical(2).Text(value).Bold();
                        }
                    });

                    if (abnormal > 0)
                    {
                        col.Item().BorderLeft(3, "#B91C1C").Background("#FEF2F2").Padding(8)
                            .Text($"{abnormal} result{(abnormal == 1 ? " is" : "s are")} outside the reference range and marked H (high) or L (low).").FontColor("#991B1B");
                    }

                    foreach (var (panel, tests) in panels)
                    {
                        col.Item().KeepTogether().Column(section =>
                        {
                            section.Item().PaddingBottom(4).Text(panel).Bold().FontSize(11).FontColor(o.Accent);
                            section.Item().Table(table =>
                            {
                                table.ColumnsDefinition(c => c.RelativeColumn(3).RelativeColumn(1.4).ConstantColumn(28).RelativeColumn(1.6).RelativeColumn(2));
                                table.Header(h =>
                                {
                                    foreach (var title in new[] { "Test", "Result", "", "Units", "Reference range" })
                                    {
                                        h.Cell().BorderBottom(1, "#9CA3AF").PaddingVertical(3).Text(title).Bold().FontColor("#4B5563");
                                    }
                                });

                                foreach (var t in tests)
                                {
                                    var flag = t.Value > t.High ? "H" : t.Value < t.Low ? "L" : "";
                                    var shade = flag.Length > 0 ? "#FEF2F2" : "#FFFFFF";
                                    IContainer Cell() => table.Cell().Background(shade).BorderBottom(0.5, "#E5E7EB").PaddingVertical(3).PaddingHorizontal(2);
                                    Cell().Text(t.Test);
                                    Cell().Text(t.Value.ToString("0.##", Gb)).Bold(flag.Length > 0).FontColor(flag.Length > 0 ? "#B91C1C" : "#111827");
                                    Cell().Text(flag).Bold().FontColor("#B91C1C");
                                    Cell().Text(t.Units).FontColor("#6B7280");
                                    Cell().Text(t.Low == 0 ? $"< {t.High.ToString("0.##", Gb)}" : $"{t.Low.ToString("0.##", Gb)} – {t.High.ToString("0.##", Gb)}").FontColor("#6B7280");
                                }
                            });
                        });
                    }

                    col.Item().Border(0.75, "#D1D5DB").Padding(8).Column(c =>
                    {
                        c.Item().Text("Comment").Bold();
                        c.Item().Text("Raised LDL cholesterol: consider cardiovascular risk assessment. Mildly raised potassium may be due to a delay in processing; please repeat if clinically indicated.");
                        c.Item().PaddingTop(4).Text("Authorised by Dr J. Okonkwo, Consultant Chemical Pathologist").Italic().FontColor("#6B7280");
                    });
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text("Riverside Pathology is fictional. These results are made up for the FreePdf demo.").FontSize(7).FontColor("#9CA3AF");
                    row.AutoItem().Text(t =>
                    {
                        t.DefaultStyle(s => s.FontSize(7).FontColor("#6B7280"));
                        t.Span("Page ");
                        t.CurrentPageNumber();
                        t.Span(" of ");
                        t.TotalPages();
                    });
                });
            }))
            .GeneratePdf();
    }
}

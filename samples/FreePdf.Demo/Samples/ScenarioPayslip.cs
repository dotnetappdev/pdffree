using System.Globalization;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

// A UK payslip: employee details in a grid, earnings and deductions as two tables side by side,
// net pay in a highlighted box, and year-to-date totals. All figures are made up.
public static class ScenarioPayslip
{
    private static readonly CultureInfo Gb = CultureInfo.GetCultureInfo("en-GB");

    public static byte[] Build(ScenarioOptions o)
    {
        var earnings = new List<(string, decimal)> { ("Basic salary", 4_166.67m) };
        var extras = new (string, decimal)[] { ("Overtime 6.5 hrs × £36.06", 234.39m), ("On-call allowance", 150.00m), ("Performance bonus", 600.00m), ("Car allowance", 375.00m), ("Shift premium", 88.20m) };
        earnings.AddRange(extras.Take(o.Size));

        var gross = earnings.Sum(e => e.Item2);
        var deductions = new List<(string, decimal)>
        {
            ("Income tax (PAYE) · 1257L", Math.Round((gross - 1_047.50m) * 0.2m, 2)),
            ("National Insurance · A", Math.Round((gross - 1_048m) * 0.08m, 2)),
            ("Pension 5% (salary sacrifice)", Math.Round(gross * 0.05m, 2)),
            ("Student loan · Plan 2", Math.Round((gross - 2_372m) * 0.09m, 2)),
        };
        if (o.Size > 2) deductions.Add(("Cycle to work scheme", 41.67m));
        if (o.Size > 3) deductions.Add(("Give As You Earn · Oxfam", 15.00m));
        var totalDeductions = deductions.Sum(d => d.Item2);
        var net = gross - totalDeductions;

        return Document.Create(doc => doc
            .Title("Payslip March 2027")
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(16, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(9));

                page.Content().Column(col =>
                {
                    col.Spacing(12);
                    col.Item().Row(row =>
                    {
                        row.ConstantItem(36).Image(o.Logo);
                        row.RelativeItem().PaddingLeft(8).Column(c =>
                        {
                            c.Item().Text("Fabrikam Engineering plc").FontSize(15).Bold();
                            c.Item().Text("3 Canal Street, Manchester M1 3HE · PAYE ref 123/AB45678").FontColor("#6B7280");
                        });
                        row.AutoItem().AlignMiddle().Background(o.Accent).PaddingVertical(6).PaddingHorizontal(12).Text("PAYSLIP").Bold().FontColor("#FFFFFF");
                    });

                    // Employee details: a 4-column grid of label/value pairs.
                    col.Item().Border(0.75, "#D1D5DB").Padding(8).Table(table =>
                    {
                        table.ColumnsDefinition(c => c.RelativeColumn().RelativeColumn(1.4).RelativeColumn().RelativeColumn());
                        foreach (var (label, value) in new[]
                        {
                            ("Employee", "Priya Shah"), ("Employee no.", "E-00417"),
                            ("Job title", "Senior Software Engineer"), ("NI number", "QQ 12 34 56 C"),
                            ("Pay date", "31 March 2027"), ("Tax period", "Month 12"),
                            ("Pay method", "BACS · ****4021"), ("Tax code", "1257L"),
                        })
                        {
                            table.Cell().PaddingVertical(2).Text(label).FontColor("#6B7280");
                            table.Cell().PaddingVertical(2).Text(value).Bold();
                        }
                    });

                    col.Item().Row(row =>
                    {
                        row.Spacing(12);
                        Lines(row.RelativeItem(), o.Accent, "Earnings", earnings, "Gross pay", gross);
                        Lines(row.RelativeItem(), o.Accent, "Deductions", deductions, "Total deductions", totalDeductions);
                    });

                    col.Item().Background(o.Accent).Padding(12).Row(row =>
                    {
                        row.RelativeItem().AlignMiddle().Text("Net pay").FontSize(14).Bold().FontColor("#FFFFFF");
                        row.AutoItem().Text(net.ToString("C", Gb)).FontSize(22).Bold().FontColor("#FFFFFF");
                    });

                    col.Item().Text("Year to date").Bold().FontSize(11).FontColor(o.Accent);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c => c.RelativeColumn().RelativeColumn().RelativeColumn().RelativeColumn().RelativeColumn());
                        var headings = new[] { "Taxable pay", "Income tax", "Employee NI", "Pension", "Net pay" };
                        var values = new[] { gross * 12 * 0.97m, deductions[0].Item2 * 12, deductions[1].Item2 * 12, deductions[2].Item2 * 12, net * 12 * 0.98m };
                        foreach (var h in headings)
                        {
                            table.Cell().Background("#F3F4F6").Padding(5).Text(h).FontColor("#4B5563").AlignRight();
                        }

                        foreach (var v in values)
                        {
                            table.Cell().BorderBottom(0.75, "#D1D5DB").Padding(5).Text(v.ToString("N2", Gb)).Bold().AlignRight();
                        }
                    });

                    col.Item().PaddingTop(8).Text("Questions about your pay? Contact payroll@fabrikam.example. Fabrikam Engineering is a fictional employer for the FreePdf demo.")
                        .FontSize(8).FontColor("#6B7280");
                });
            }))
            .GeneratePdf();
    }

    private static void Lines(IContainer container, string accent, string title, List<(string, decimal)> lines, string totalLabel, decimal total) =>
        container.Border(0.75, "#D1D5DB").Table(table =>
        {
            table.ColumnsDefinition(c => c.RelativeColumn().ConstantColumn(70));
            table.Header(h =>
            {
                h.Cell().Background(accent).Padding(5).Text(title).Bold().FontColor("#FFFFFF");
                h.Cell().Background(accent).Padding(5).Text("£").Bold().FontColor("#FFFFFF").AlignRight();
            });
            foreach (var (label, amount) in lines)
            {
                table.Cell().BorderBottom(0.5, "#E5E7EB").Padding(5).Text(label);
                table.Cell().BorderBottom(0.5, "#E5E7EB").Padding(5).Text(amount.ToString("N2", Gb)).AlignRight();
            }

            table.Cell().Background("#F3F4F6").Padding(5).Text(totalLabel).Bold();
            table.Cell().Background("#F3F4F6").Padding(5).Text(total.ToString("N2", Gb)).Bold().AlignRight();
        });
}

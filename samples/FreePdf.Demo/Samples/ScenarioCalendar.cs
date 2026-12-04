using System.Globalization;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

// A staff rota for one month on landscape A4: a 7-column grid with weekday headings, greyed-out days
// from the neighbouring months, weekends shaded, and shifts shown as coloured chips with a legend.
public static class ScenarioCalendar
{
    private static readonly (string Name, string Color)[] Staff =
    {
        ("Dana", "#2563EB"), ("Sam", "#16A34A"), ("Priya", "#DB2777"), ("Tom", "#D97706"), ("Aiko", "#7C3AED"),
    };

    public static byte[] Build(ScenarioOptions o)
    {
        var month = new DateTime(2027, 3, 1);
        var first = month.AddDays(-(((int)month.DayOfWeek + 6) % 7)); // the Monday on or before the 1st
        var weeks = (int)Math.Ceiling(((month - first).Days + DateTime.DaysInMonth(month.Year, month.Month)) / 7.0);
        var random = new Random(3);
        var perDay = Math.Min(4, o.Size + 1); // four shifts and a note still fit a day cell

        return Document.Create(doc => doc
            .Title("Rota March 2027")
            .Page(page =>
            {
                page.Size(PageSize.A4.Landscape()).Margin(10, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(7.5));

                page.Header().PaddingBottom(6).Row(row =>
                {
                    row.RelativeItem().Text(t =>
                    {
                        t.Span(month.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("en-GB"))).FontSize(20).Bold().FontColor(o.Accent);
                        t.Span("   Help desk rota").FontSize(12).FontColor("#6B7280");
                    });
                    row.AutoItem().AlignBottom().Row(legend =>
                    {
                        legend.Spacing(8);
                        foreach (var (name, color) in Staff)
                        {
                            legend.AutoItem().Row(chip =>
                            {
                                chip.ConstantItem(9).Height(9).Background(color);
                                chip.AutoItem().PaddingLeft(3).Text(name);
                            });
                        }
                    });
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(c => c.RelativeColumn().RelativeColumn().RelativeColumn().RelativeColumn().RelativeColumn().RelativeColumn(0.8).RelativeColumn(0.8));
                    table.Header(h =>
                    {
                        foreach (var day in new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" })
                        {
                            h.Cell().Background(o.Accent).Padding(4).Text(day).Bold().FontColor("#FFFFFF").AlignCenter();
                        }
                    });

                    for (var d = 0; d < weeks * 7; d++)
                    {
                        var date = first.AddDays(d);
                        var inMonth = date.Month == month.Month;
                        var weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                        table.Cell().Height(weeks == 6 ? 74 : 88).Border(0.5, "#D1D5DB").Background(!inMonth ? "#F9FAFB" : weekend ? "#F3F4F6" : "#FFFFFF").Padding(3).Column(cell =>
                        {
                            cell.Spacing(2);
                            cell.Item().Text(date.Day.ToString()).Bold().FontSize(9).FontColor(inMonth ? "#111827" : "#D1D5DB");
                            if (!inMonth)
                            {
                                return;
                            }

                            var count = weekend ? 1 : perDay;
                            foreach (var person in Staff.OrderBy(_ => random.Next()).Take(count))
                            {
                                var shift = weekend ? "10–16" : random.Next(2) == 0 ? "08–16" : "12–20";
                                cell.Item().Background(person.Color).PaddingHorizontal(3).PaddingVertical(1).Row(r =>
                                {
                                    r.RelativeItem().Text(person.Name).Bold().FontColor("#FFFFFF");
                                    r.AutoItem().Text(shift).FontColor("#FFFFFF");
                                });
                            }

                            if (date.Day == 17)
                            {
                                cell.Item().Border(0.75, "#B91C1C").PaddingHorizontal(3).Text("Bank holiday (NI)").FontColor("#B91C1C");
                            }
                        });
                    }
                });
            }))
            .GeneratePdf();
    }
}

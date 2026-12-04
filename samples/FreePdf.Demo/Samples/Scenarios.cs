namespace FreePdf.Demo.Samples;

/// <summary>The complex-document scenarios shown on the "Complex PDFs" page (demo plumbing).</summary>
public sealed record Scenario(string Key, string Title, string Description, string SourceFile, Func<ScenarioOptions, byte[]> Build);

public static class Scenarios
{
    public static IReadOnlyList<Scenario> All { get; } = new Scenario[]
    {
        new("bank-statement", "Bank statement", "Multi-page transactions with a running balance, credits in green, a summary panel and a header that repeats on every page.", "ScenarioBankStatement.cs", ScenarioBankStatement.Build),
        new("annual-report", "Annual report", "A full-colour cover, KPI tiles, a bar-and-line chart and a doughnut chart, two-column text and a financial table with subtotals.", "ScenarioAnnualReport.cs", ScenarioAnnualReport.Build),
        new("catalogue", "Product catalogue", "A three-column grid of product cards with photos, prices, Code 128 SKUs and QR links that flows across pages.", "ScenarioCatalogue.cs", ScenarioCatalogue.Build),
        new("tickets", "Event tickets", "Three tickets per page with a tear-off stub, a dashed cut line and a QR code for the gate.", "ScenarioTickets.cs", ScenarioTickets.Build),
        new("shipping-labels", "Shipping labels", "Four labels per A4 sheet with a service band, a large routing code and a Code 128 tracking barcode.", "ScenarioShippingLabels.cs", ScenarioShippingLabels.Build),
        new("certificates", "Certificates", "Landscape certificates, one per page, with a double border, signature lines and a QR code to verify them.", "ScenarioCertificates.cs", ScenarioCertificates.Build),
        new("payslip", "Payslip", "Earnings and deductions side by side, net pay in a highlighted box and year-to-date figures.", "ScenarioPayslip.cs", ScenarioPayslip.Build),
        new("lab-report", "Lab report", "Results grouped by panel, with reference ranges and out-of-range values flagged in red.", "ScenarioLabReport.cs", ScenarioLabReport.Build),
        new("contract", "Contract", "Numbered clauses with hanging indents, a schedule table and a signature block that is never split across pages.", "ScenarioContract.cs", ScenarioContract.Build),
        new("calendar", "Rota calendar", "A landscape month grid with shifts as coloured chips and a legend.", "ScenarioCalendar.cs", ScenarioCalendar.Build),
    };
}

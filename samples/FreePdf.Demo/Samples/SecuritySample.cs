using System.Collections.Generic;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

public sealed class SecurityOptions
{
    public string UserPassword { get; set; } = "open-sesame";
    public string OwnerPassword { get; set; } = "owner-secret";
    public PdfEncryption Algorithm { get; set; } = PdfEncryption.Aes256;
    public bool AllowPrint { get; set; } = true;
    public bool AllowCopy { get; set; }
    public bool AllowModify { get; set; }
    public bool AllowAnnotate { get; set; }
}

public static class SecuritySample
{
    // A confidential salary letter, encrypted with the standard security handler. The user password opens it;
    // the owner password opens it with every permission. Leave the user password empty to let anyone open it
    // while the permissions still apply, and leave the owner password empty for a random one nobody knows.
    public static byte[] Build(SecurityOptions o) => Document.Create(doc => doc
        .Title("Salary review 2027")
        .Author("Northwind Studio Ltd, People team")
        .Encrypt(o.UserPassword, string.IsNullOrEmpty(o.OwnerPassword) ? null : o.OwnerPassword, Permissions(o), o.Algorithm)
        .Page(page =>
        {
            page.Size(PageSize.A4).Margin(2, Unit.Centimetre);
            page.Header().PaddingBottom(14).Row(row =>
            {
                row.RelativeItem().Text("Northwind Studio Ltd").FontSize(16).Bold().FontColor("#1E3A5F");
                row.AutoItem().Background("#FEE2E2").PaddingHorizontal(8).PaddingVertical(3)
                    .Text("CONFIDENTIAL").FontSize(9).Bold().FontColor("#B91C1C");
            });

            page.Content().Column(col =>
            {
                col.Spacing(10);
                col.Item().Text("Salary review 2027").FontSize(22).Bold();
                col.Item().Text("Dear Dana,");
                col.Item().Text("Following this year's review, your salary will rise from £45,000 to £48,500 a year from 1 April 2027. " +
                                "Your bonus for 2026 is £2,250, paid with your March salary.");
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(3);
                        c.RelativeColumn(2);
                    });
                    void Row(string label, string value)
                    {
                        table.Cell().BorderBottom(0.5, "#DDDDDD").PaddingVertical(5).Text(label).FontColor("#555555");
                        table.Cell().BorderBottom(0.5, "#DDDDDD").PaddingVertical(5).Text(value).AlignRight();
                    }

                    Row("Current salary", "£45,000.00");
                    Row("New salary from 1 April 2027", "£48,500.00");
                    Row("Increase", "7.8%");
                    Row("Bonus for 2026", "£2,250.00");
                });
                col.Item().Text("Please keep this letter private. If you have questions, reply to people@northwind.example.");
                col.Item().PaddingTop(8).Text("Sam Lee, Head of People");

                // How this file is protected, printed on the page so the preview shows it.
                col.Item().PaddingTop(20).Background("#F3F4F6").Padding(12).Column(box =>
                {
                    box.Spacing(3);
                    box.Item().Text("How this PDF is protected").Bold();
                    box.Item().Text($"Encryption: {(o.Algorithm == PdfEncryption.Aes256 ? "AES-256 (PDF 2.0)" : "AES-128 (PDF 1.6)")}").FontSize(10);
                    box.Item().Text(string.IsNullOrEmpty(o.UserPassword) ? "Opens without a password" : "Opens with the user password").FontSize(10);
                    box.Item().Text($"With the user password: {Describe(Permissions(o))}").FontSize(10);
                    box.Item().Text(string.IsNullOrEmpty(o.OwnerPassword)
                        ? "Owner password: random, so the restrictions cannot be lifted"
                        : "The owner password allows everything").FontSize(10);
                });
            });
        })).GeneratePdf();

    private static PdfPermissions Permissions(SecurityOptions o) =>
        (o.AllowPrint ? PdfPermissions.Print | PdfPermissions.PrintHighQuality : PdfPermissions.None)
        | (o.AllowCopy ? PdfPermissions.CopyContent : PdfPermissions.None)
        | (o.AllowModify ? PdfPermissions.Modify | PdfPermissions.Assemble : PdfPermissions.None)
        | (o.AllowAnnotate ? PdfPermissions.Annotate | PdfPermissions.FillForms : PdfPermissions.None)
        | PdfPermissions.Accessibility; // screen readers may always read it

    private static string Describe(PdfPermissions p)
    {
        var allowed = new List<string>();
        if (p.HasFlag(PdfPermissions.Print)) allowed.Add("print");
        if (p.HasFlag(PdfPermissions.CopyContent)) allowed.Add("copy text");
        if (p.HasFlag(PdfPermissions.Modify)) allowed.Add("change pages");
        if (p.HasFlag(PdfPermissions.Annotate)) allowed.Add("comment and fill in forms");
        return allowed.Count == 0 ? "view only" : "view, " + string.Join(", ", allowed);
    }
}

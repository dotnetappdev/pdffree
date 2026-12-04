using FreePdf.Documents;
using FreePdf.Layout;
using FreePdf.Layout.Barcodes;

namespace FreePdf.Demo.Samples;

public sealed class BarcodeOptions
{
    public string QrText { get; set; } = "https://github.com/dotnetappdev/pdffree";
    public QrErrorCorrection Level { get; set; } = QrErrorCorrection.Medium;
    public string BarcodeText { get; set; } = "FREEPDF-2026-0042";
    public string Color { get; set; } = "#111111";
}

public static class BarcodeSample
{
    public static byte[] Build(BarcodeOptions o) => Document.Create(doc => doc
        .Title("QR codes and barcodes")
        .Page(page =>
        {
            page.Size(PageSize.A5).Margin(14, Unit.Millimetre);
            page.Header().PaddingBottom(10).Text("QR codes and barcodes").FontSize(18).Bold();

            page.Content().Column(col =>
            {
                col.Spacing(16);
                col.Item().Row(row =>
                {
                    row.Spacing(16);
                    // QR codes are square and take the width they are given.
                    row.ConstantItem(140).QrCode(o.QrText, o.Level).Color(o.Color);
                    row.RelativeItem().AlignMiddle().Column(c =>
                    {
                        var qr = QrCode.Encode(o.QrText, o.Level);
                        c.Spacing(4);
                        c.Item().Text("QR code").Bold();
                        c.Item().Text(o.QrText).FontColor("#555555");
                        c.Item().Text($"Version {qr.Version} · {qr.Size}×{qr.Size} modules · {o.Level} error correction").FontSize(9).FontColor("#888888");
                    });
                });

                col.Item().Text("Code 128").Bold();
                col.Item().Width(260).Barcode(o.BarcodeText).BarHeight(46).Color(o.Color);

                col.Item().Text("EPC payment QR code (SEPA transfer)").Bold();
                col.Item().Row(row =>
                {
                    row.Spacing(16);
                    row.ConstantItem(100).QrCode(PaymentQr.Epc("Liffey Software Ltd", "IE29 AIBK 9311 5212 3456 78", 149.90m, "INV-2026-117", "AIBKIE2D"));
                    row.RelativeItem().AlignMiddle().Text("Euro-area banking apps scan this to pre-fill a SEPA transfer of €149.90 to Liffey Software Ltd with reference INV-2026-117.")
                        .FontColor("#555555");
                });
            });
        }))
        .GeneratePdf();
}

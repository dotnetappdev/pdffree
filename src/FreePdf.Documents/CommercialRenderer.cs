using System;
using System.Globalization;
using System.Linq;
using FreePdf.Layout;

namespace FreePdf.Documents
{
    internal static class CommercialRenderer
    {
        public static Document Render<T>(CommercialDocument<T> doc)
            where T : CommercialDocument<T>
        {
            var theme = doc.ThemeValue;
            var labels = doc.LabelsValue;
            var money = doc.Money;
            var totals = doc.CalculateTotals();
            var accent = Hex(theme.AccentColor);
            var muted = Hex(theme.MutedColor);
            var line = Hex(theme.LineColor);
            var title = doc.TitleText;

            return Document.Create(d =>
            {
                d.Title($"{title} {doc.Number}")
                    .Language(money.Culture.Name)
                    .Creator("FreePdf.Documents")
                    .DefaultTextStyle(theme.Base);
                if (!string.IsNullOrEmpty(doc.SellerValue?.NameValue))
                {
                    d.Author(doc.SellerValue!.NameValue!);
                }

                if (doc.Protection != null)
                {
                    if (doc.EInvoiceValue != null)
                    {
                        throw new InvalidOperationException("An e-invoice is PDF/A, which does not allow encryption; remove Encrypt() or EInvoice().");
                    }

                    doc.Protection(d);
                }

                if (doc.EInvoiceValue is EInvoiceProfile profile)
                {
                    var xml = doc.EInvoiceXml(profile)
                        ?? throw new InvalidOperationException("Only invoices and credit notes can be e-invoices.");
                    d.PdfA(PdfAConformance.PdfA3B)
                        .Attach("factur-x.xml", System.Text.Encoding.UTF8.GetBytes(xml), "text/xml", "Factur-X/ZUGFeRD invoice", AttachmentRelationship.Alternative)
                        .CustomXmp(CiiWriter.Xmp(profile));
                }

                d.Page(page =>
                {
                    page.Size(theme.Page).Margin(theme.MarginPoints);
                    page.Content().Column(col =>
                    {
                        col.Spacing(18);
                        col.Item().Row(row =>
                        {
                            var left = row.RelativeItem();
                            if (doc.LogoValue != null)
                            {
                                left.AlignLeft().Height(doc.LogoHeight).Image(doc.LogoValue).FitArea();
                            }
                            else if (doc.SellerValue?.NameValue != null)
                            {
                                left.Text(doc.SellerValue.NameValue).FontSize(theme.Size * 1.6).Bold();
                            }

                            row.ConstantItem(230).Column(meta =>
                            {
                                meta.Spacing(2);
                                meta.Item().PaddingBottom(6).Text(title.ToUpper(money.Culture)).FontSize(theme.Size * 2.3).Bold().FontColor(theme.AccentColor).AlignRight();
                                foreach (var (label, value) in doc.MetaRows())
                                {
                                    meta.Item().Row(r =>
                                    {
                                        r.Spacing(8); // a long value wraps in its column, clear of its label
                                        r.RelativeItem().Text(label).FontColor(theme.MutedColor).AlignRight();
                                        r.ConstantItem(115).Text(value).AlignRight();
                                    });
                                }
                            });
                        });

                        col.Item().Row(row =>
                        {
                            row.Spacing(20);
                            var captions = doc.Captions;
                            Party(row.RelativeItem(), captions.Issuer, doc.SellerValue, theme);
                            Party(row.RelativeItem(), captions.Recipient, doc.BuyerValue, theme);
                            if (doc.ShipToValue != null)
                            {
                                Party(row.RelativeItem(), captions.Delivery, doc.ShipToValue, theme);
                            }
                        });

                        col.Item().Element(c => Items(c, doc, totals, theme, labels, money));
                        col.Item().AlignRight().Width(250).KeepTogether().Element(c => Totals(c, doc, totals, theme, labels, money));

                        var qrText = doc.QrText?.Invoke(totals);
                        if (doc.NotesValue != null || doc.TermsValue != null || doc.PaymentDetails.Count > 0 || qrText != null || doc.ExemptionReason != null)
                        {
                            col.Item().KeepTogether().Row(infoRow =>
                            {
                                infoRow.Spacing(20);
                                infoRow.RelativeItem().Column(info =>
                                {
                                    info.Spacing(10);
                                    Section(info, labels.Notes, doc.NotesValue, theme);
                                    Section(info, labels.PaymentTerms, doc.TermsValue, theme);
                                    if (doc.ExemptionReason != null)
                                    {
                                        info.Item().Text(doc.ExemptionReason).Italic();
                                    }

                                    if (doc.PaymentDetails.Count > 0)
                                    {
                                        info.Item().Column(pd =>
                                        {
                                            pd.Spacing(2);
                                            pd.Item().Text(labels.PaymentDetails.ToUpper(money.Culture)).FontSize(theme.Size * 0.85).Bold().FontColor(theme.MutedColor);
                                            foreach (var (label, value) in doc.PaymentDetails)
                                            {
                                                pd.Item().Row(r =>
                                                {
                                                    r.ConstantItem(110).Text(label).FontColor(theme.MutedColor);
                                                    r.RelativeItem().Text(value);
                                                });
                                            }
                                        });
                                    }
                                });

                                if (qrText != null)
                                {
                                    infoRow.ConstantItem(92).Column(qr =>
                                    {
                                        qr.Spacing(2);
                                        qr.Item().QrCode(qrText).QuietZone(0);
                                        qr.Item().AlignCenter().Text(doc.QrCaption ?? labels.ScanToPay).FontSize(theme.Size * 0.8).FontColor(theme.MutedColor);
                                    });
                                }
                            });
                        }
                    });

                    page.Footer().PaddingTop(12).BorderTop(0.5, line).PaddingTop(6).Row(r =>
                    {
                        r.RelativeItem().Text(doc.FooterValue ?? string.Empty).FontSize(theme.Size * 0.8).FontColor(theme.MutedColor);
                        r.ConstantItem(100).Text(t =>
                        {
                            t.AlignRight();
                            t.DefaultStyle(s => s.FontSize(theme.Size * 0.8).FontColor(theme.MutedColor));
                            var parts = labels.Page.Split(new[] { "{0}", "{1}" }, StringSplitOptions.None);
                            var markers = labels.Page.IndexOf("{0}", StringComparison.Ordinal) <= labels.Page.IndexOf("{1}", StringComparison.Ordinal)
                                ? new[] { 0, 1 }
                                : new[] { 1, 0 };
                            for (var i = 0; i < parts.Length; i++)
                            {
                                t.Span(parts[i]);
                                if (i < parts.Length - 1)
                                {
                                    if (markers[Math.Min(i, 1)] == 0)
                                    {
                                        t.CurrentPageNumber();
                                    }
                                    else
                                    {
                                        t.TotalPages();
                                    }
                                }
                            }
                        });
                    });
                });
            });
        }

        private static void Party(IContainer container, string heading, PartyDescriptor? party, DocumentTheme theme)
        {
            container.Column(c =>
            {
                c.Spacing(1);
                c.Item().PaddingBottom(3).Text(heading.ToUpperInvariant()).FontSize(theme.Size * 0.85).Bold().FontColor(theme.MutedColor);
                if (party == null)
                {
                    return;
                }

                if (party.NameValue != null)
                {
                    c.Item().Text(party.NameValue).Bold();
                }

                foreach (var lineText in party.Lines(includeName: false))
                {
                    c.Item().Text(lineText);
                }

                foreach (var (label, value, _) in party.Details)
                {
                    c.Item().Text(t =>
                    {
                        if (label != null)
                        {
                            t.Span(label + " ").FontColor(theme.MutedColor);
                        }

                        t.Span(value);
                    });
                }
            });
        }

        private static void Items<T>(IContainer container, CommercialDocument<T> doc, DocumentTotals totals, DocumentTheme theme, DocumentLabels labels, Money money)
            where T : CommercialDocument<T>
        {
            var showTax = totals.Lines.Any(l => l.TaxRate > 0) && totals.Lines.Select(l => l.TaxRate).Distinct().Count() > 1;
            var showDiscount = totals.Lines.Any(l => l.DiscountPercent > 0);
            container.Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn();
                    c.ConstantColumn(theme.Size * 7);
                    c.ConstantColumn(theme.Size * 8.5);
                    if (showDiscount)
                    {
                        c.ConstantColumn(theme.Size * 6.5);
                    }

                    if (showTax)
                    {
                        c.ConstantColumn(theme.Size * 4.5);
                    }

                    c.ConstantColumn(theme.Size * 9);
                });

                table.Header(h =>
                {
                    void Head(string text, bool right) =>
                        h.Cell().Background(theme.AccentColor).PaddingVertical(6).PaddingHorizontal(6)
                            .Text(text).Bold().FontColor(PdfColor.White).Paragraph(right);

                    Head(labels.Description, false);
                    Head(labels.Quantity, true);
                    Head(labels.UnitPrice, true);
                    if (showDiscount)
                    {
                        Head(labels.Discount, true);
                    }

                    if (showTax)
                    {
                        Head(labels.Tax, true);
                    }

                    Head(labels.Amount, true);
                });

                for (var i = 0; i < totals.Lines.Count; i++)
                {
                    var item = doc.ItemList[i];
                    var lineTotal = totals.Lines[i];
                    var shade = theme.Stripes && i % 2 == 1 ? theme.StripeColor : PdfColor.Transparent;
                    IContainer Cell() => table.Cell().Background(shade).BorderBottom(theme.Stripes ? 0 : 0.5, Hex(theme.LineColor)).PaddingVertical(5).PaddingHorizontal(6);

                    Cell().Column(c =>
                    {
                        c.Item().Text(lineTotal.Description);
                        if (item.DetailValue != null)
                        {
                            c.Item().Text(item.DetailValue).FontSize(theme.Size * 0.85).FontColor(theme.MutedColor);
                        }
                    });

                    var quantity = money.Number(lineTotal.Quantity) + (item.UnitValue != null ? " " + item.UnitValue : string.Empty);
                    Cell().Text(quantity).AlignRight();
                    Cell().Text(money.Format(lineTotal.UnitPrice)).AlignRight();
                    if (showDiscount)
                    {
                        Cell().Text(lineTotal.DiscountPercent > 0 ? money.Percent(lineTotal.DiscountPercent) : string.Empty).AlignRight();
                    }

                    if (showTax)
                    {
                        Cell().Text(money.Percent(lineTotal.TaxRate)).AlignRight();
                    }

                    Cell().Text(money.Format(lineTotal.Net)).AlignRight();
                }
            });
        }

        private static void Totals<T>(IContainer container, CommercialDocument<T> doc, DocumentTotals totals, DocumentTheme theme, DocumentLabels labels, Money money)
            where T : CommercialDocument<T>
        {
            container.Column(c =>
            {
                c.Spacing(3);
                void Line(string label, decimal amount)
                {
                    c.Item().Row(r =>
                    {
                        r.RelativeItem().Text(label).FontColor(theme.MutedColor);
                        r.ConstantItem(110).Text(money.Format(amount)).AlignRight();
                    });
                }

                Line(labels.Subtotal, totals.Subtotal);
                if (totals.Discount != 0)
                {
                    Line(labels.Discount, -totals.Discount);
                }

                if (totals.Shipping != 0)
                {
                    Line(labels.Shipping, totals.Shipping);
                }

                foreach (var tax in totals.Taxes)
                {
                    Line($"{labels.Tax} {money.Percent(tax.Rate)}", tax.Amount);
                }

                c.Item().PaddingTop(4).BorderTop(1, Hex(theme.AccentColor)).PaddingTop(5).Row(r =>
                {
                    r.RelativeItem().Text(labels.Total).Bold().FontSize(theme.Size * 1.25).FontColor(theme.AccentColor);
                    r.ConstantItem(130).Text(money.Format(totals.Total)).Bold().FontSize(theme.Size * 1.25).FontColor(theme.AccentColor).AlignRight();
                });

                if (doc.ShowBalance && totals.Paid != 0)
                {
                    Line(labels.AmountPaid, totals.Paid);
                    c.Item().Background(theme.StripeColor).Padding(4).Row(r =>
                    {
                        r.RelativeItem().Text(labels.BalanceDue).Bold();
                        r.ConstantItem(110).Text(money.Format(totals.BalanceDue)).Bold().AlignRight();
                    });
                }
            });
        }

        private static void Section(ColumnDescriptor column, string heading, string? text, DocumentTheme theme)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            column.Item().Column(c =>
            {
                c.Spacing(2);
                c.Item().Text(heading.ToUpperInvariant()).FontSize(theme.Size * 0.85).Bold().FontColor(theme.MutedColor);
                c.Item().Text(text);
            });
        }

        internal static string Hex(PdfColor c) => "#" + c.Red.ToString("X2", CultureInfo.InvariantCulture) + c.Green.ToString("X2", CultureInfo.InvariantCulture) + c.Blue.ToString("X2", CultureInfo.InvariantCulture);

        private static TextSpanDescriptor Paragraph(this TextSpanDescriptor span, bool right) => right ? span.AlignRight() : span;

        private static void Element(this IContainer container, Action<IContainer> build) => container.Compose(build);
    }
}

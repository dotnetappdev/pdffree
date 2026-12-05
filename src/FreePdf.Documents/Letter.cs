using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FreePdf.Layout;

namespace FreePdf.Documents
{
    /// <summary>Where a letter puts the addresses.</summary>
    public enum LetterLayout
    {
        /// <summary>Letterhead at the top, then the recipient, date, subject and body. Any page size.</summary>
        Standard,

        /// <summary>
        /// DIN 5008 form A (A4): address field 27 mm from the top for a DL or C5/6 window envelope;
        /// fold marks at 87 mm and 192 mm and a punch mark at 148.5 mm.
        /// </summary>
        Din5008A,

        /// <summary>
        /// DIN 5008 form B (A4): address field 45 mm from the top for a DL or C5/6 window envelope;
        /// fold marks at 105 mm and 210 mm and a punch mark at 148.5 mm.
        /// </summary>
        Din5008B,
    }

    /// <summary>A business letter.</summary>
    /// <example>
    /// <code>
    /// byte[] pdf = Letter.Create()
    ///     .From(s => s.Name("Acme Ltd").Address("1 High Street", "London EC1A 1AA"))
    ///     .To(r => r.Name("Ms Jane Doe").Address("42 Market Street", "Springfield"))
    ///     .Date(new DateTime(2026, 12, 3))
    ///     .Subject("Your account")
    ///     .Salutation("Dear Ms Doe,")
    ///     .Paragraph("Thank you for your letter of 28 November.")
    ///     .Closing("Yours sincerely,")
    ///     .Signatory("John Smith", "Customer Services")
    ///     .GeneratePdf();
    /// </code>
    /// </example>
    public sealed class Letter
    {
        private const double Mm = 72 / 25.4;
        private const double TopMargin = 12 * Mm;
        private readonly List<Action<IContainer>> _body = new List<Action<IContainer>>();
        private readonly List<(string Label, string Value)> _references = new List<(string, string)>();
        private readonly List<string> _enclosures = new List<string>();
        private readonly List<string> _copies = new List<string>();
        private readonly DocumentTheme _theme = new DocumentTheme();
        private PartyDescriptor? _from;
        private PartyDescriptor? _to;
        private DateTime _date = DateTime.Today;
        private string? _subject;
        private Action<DocumentDescriptor>? _protection;
        private string? _salutation;
        private string? _closing;
        private byte[]? _signature;
        private double _signatureHeight = 40;
        private string? _signatory;
        private string? _signatoryTitle;
        private byte[]? _logo;
        private double _logoHeight = 40;
        private string? _footer;
        private bool _pageNumbers;
        private LetterLayout _layout = LetterLayout.Standard;
        private DocumentLabels _labels = DocumentLabels.English;
        private CultureInfo _culture = CultureInfo.CurrentCulture;
        private string? _dateFormat;
        private string? _marking;
        private PdfColor? _markingColor;
        private PaymentSlipDescriptor? _slip;

        private Letter()
        {
        }

        /// <summary>Starts a letter.</summary>
        public static Letter Create() => new Letter();

        /// <summary>The sender, printed in the letterhead (and the return-address line in DIN layouts).</summary>
        public Letter From(Action<PartyDescriptor> sender)
        {
            _from = PartyDescriptor.Build(sender);
            return this;
        }

        /// <summary>The recipient.</summary>
        public Letter To(Action<PartyDescriptor> recipient)
        {
            _to = PartyDescriptor.Build(recipient);
            return this;
        }

        /// <summary>The date (default: today).</summary>
        public Letter Date(DateTime date)
        {
            _date = date;
            return this;
        }

        /// <summary>A labelled reference, such as ("Our ref", "JS/123"). In DIN layouts these form the information block.</summary>
        public Letter Reference(string label, string value)
        {
            _references.Add((label, value));
            return this;
        }

        /// <summary>The subject line, printed in bold.</summary>
        public Letter Subject(string subject)
        {
            _subject = subject;
            return this;
        }

        /// <summary>The greeting, such as "Dear Ms Doe,".</summary>
        public Letter Salutation(string salutation)
        {
            _salutation = salutation;
            return this;
        }

        /// <summary>Adds a paragraph of body text. Paragraphs flow onto further pages as needed.</summary>
        public Letter Paragraph(string text)
        {
            _body.Add(c => c.Text(text));
            return this;
        }

        /// <summary>Adds custom content to the body, such as a table or a bulleted list.</summary>
        public Letter Body(Action<IContainer> content)
        {
            _body.Add(content ?? throw new ArgumentNullException(nameof(content)));
            return this;
        }

        /// <summary>A heading inside the body, such as "What happens next". It stays on the same page as the text after it.</summary>
        public Letter Heading(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            _body.Add(c => c.PaddingTop(_theme.Size * 0.3).EnsureSpace(_theme.Size * 6).Text(text).Bold().FontSize(_theme.Size * 1.15).FontColor(_theme.AccentColor));
            return this;
        }

        /// <summary>A bulleted list.</summary>
        public Letter Bullets(params string[] items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            var copy = (string[])items.Clone();
            _body.Add(c => c.Column(list =>
            {
                list.Spacing(_theme.Size * 0.3);
                foreach (var item in copy)
                {
                    list.Item().Row(r =>
                    {
                        r.ConstantItem(_theme.Size * 1.4).PaddingLeft(_theme.Size * 0.3).Text("•");
                        r.RelativeItem().Text(item);
                    });
                }
            }));
            return this;
        }

        /// <summary>A shaded panel of key facts, such as the charges on a bill or the details of a decision.</summary>
        /// <example>
        /// <code>
        /// letter.Summary(s => s.Title("Your bill").Row("Annual charge", "£2,148.60").Row("Discount", "−£537.15").Total("To pay", "£1,611.45"));
        /// </code>
        /// </example>
        public Letter Summary(Action<SummaryDescriptor> summary)
        {
            var d = new SummaryDescriptor();
            (summary ?? throw new ArgumentNullException(nameof(summary)))(d);
            _body.Add(c => c.KeepTogether().Background(_theme.StripeColor).Border(0.5, _theme.LineColor).Padding(_theme.Size).Column(col =>
            {
                col.Spacing(_theme.Size * 0.35);
                if (d.TitleValue != null)
                {
                    col.Item().PaddingBottom(_theme.Size * 0.2).Text(d.TitleValue).Bold().FontColor(_theme.AccentColor);
                }

                foreach (var (label, value, total) in d.Rows)
                {
                    var item = total ? col.Item().BorderTop(0.75, CommercialRenderer.Hex(_theme.AccentColor)).PaddingTop(_theme.Size * 0.4) : col.Item();
                    item.Row(r =>
                    {
                        var left = r.RelativeItem().Text(label);
                        var right = r.AutoItem().Text(value).AlignRight();
                        if (total)
                        {
                            left.Bold();
                            right.Bold();
                        }
                    });
                }
            }));
            return this;
        }

        /// <summary>
        /// A boxed notice with a coloured edge, for something the reader must not miss, such as a deadline or their right to appeal.
        /// </summary>
        /// <param name="title">The bold first line.</param>
        /// <param name="text">The notice text.</param>
        /// <param name="color">The edge colour as hex (default: the theme's accent colour).</param>
        public Letter Callout(string title, string text, string? color = null)
        {
            if (title == null)
            {
                throw new ArgumentNullException(nameof(title));
            }

            var edge = color != null ? PdfColor.FromHex(color) : (PdfColor?)null;
            _body.Add(c => c.KeepTogether().BorderLeft(3, CommercialRenderer.Hex(edge ?? _theme.AccentColor)).Background(_theme.StripeColor)
                .PaddingVertical(_theme.Size * 0.8).PaddingHorizontal(_theme.Size * 1.1).Column(col =>
                {
                    col.Spacing(_theme.Size * 0.3);
                    col.Item().Text(title).Bold();
                    if (!string.IsNullOrEmpty(text))
                    {
                        col.Item().Text(text);
                    }
                }));
            return this;
        }

        /// <summary>
        /// A protective marking, such as "OFFICIAL" or "OFFICIAL-SENSITIVE", printed centred at the top and bottom of every page.
        /// </summary>
        /// <param name="text">The marking.</param>
        /// <param name="color">Its colour as hex (default black).</param>
        public Letter Marking(string text, string? color = null)
        {
            _marking = string.IsNullOrWhiteSpace(text) ? throw new ArgumentException("The marking is empty.", nameof(text)) : text;
            _markingColor = color != null ? PdfColor.FromHex(color) : (PdfColor?)null;
            return this;
        }

        /// <summary>A tear-off payment slip after the signature, under a dashed cut line.</summary>
        /// <example>
        /// <code>
        /// letter.PaymentSlip(p => p.Title("Payment slip").Line("Account", "40091827").Amount("Amount due", "£161.15").Barcode("40091827"));
        /// </code>
        /// </example>
        public Letter PaymentSlip(Action<PaymentSlipDescriptor> slip)
        {
            var d = new PaymentSlipDescriptor();
            (slip ?? throw new ArgumentNullException(nameof(slip)))(d);
            _slip = d;
            return this;
        }

        /// <summary>The complimentary close, such as "Yours sincerely,".</summary>
        public Letter Closing(string closing)
        {
            _closing = closing;
            return this;
        }

        /// <summary>A scanned signature (JPEG or PNG; a PNG with transparency looks best).</summary>
        public Letter Signature(byte[] image, double height = 40)
        {
            _signature = image ?? throw new ArgumentNullException(nameof(image));
            _signatureHeight = height;
            return this;
        }

        /// <summary>The name (and optionally job title) under the signature.</summary>
        public Letter Signatory(string name, string? title = null)
        {
            _signatory = name;
            _signatoryTitle = title;
            return this;
        }

        /// <summary>Lists enclosures after the signature.</summary>
        public Letter Enclosures(params string[] items)
        {
            _enclosures.AddRange(items ?? throw new ArgumentNullException(nameof(items)));
            return this;
        }

        /// <summary>Lists people who receive a copy.</summary>
        public Letter CarbonCopy(params string[] names)
        {
            _copies.AddRange(names ?? throw new ArgumentNullException(nameof(names)));
            return this;
        }

        /// <summary>A JPEG or PNG logo for the letterhead.</summary>
        public Letter Logo(byte[] image, double height = 40)
        {
            _logo = image ?? throw new ArgumentNullException(nameof(image));
            _logoHeight = height;
            return this;
        }

        /// <summary>Small print at the bottom of every page, such as registration details.</summary>
        public Letter Footer(string text)
        {
            _footer = text;
            return this;
        }

        /// <summary>Prints "Page x of y" in the footer.</summary>
        public Letter PageNumbers(bool show = true)
        {
            _pageNumbers = show;
            return this;
        }

        /// <summary>The page layout (default <see cref="LetterLayout.Standard"/>).</summary>
        public Letter Layout(LetterLayout layout)
        {
            _layout = layout;
            return this;
        }

        /// <summary>
        /// Protects the PDF with a password, encrypting it with AES (the PDF standard security handler).
        /// </summary>
        /// <param name="userPassword">The password that opens it; an empty string opens without one, with the <paramref name="permissions"/> still applying.</param>
        /// <param name="ownerPassword">The password that lifts every restriction. Null uses a random one nobody knows.</param>
        /// <param name="permissions">What someone with the user password may do (default: everything).</param>
        /// <param name="algorithm">AES-256 (the default) or AES-128 for older readers.</param>
        public Letter Encrypt(string userPassword, string? ownerPassword = null,
            PdfPermissions permissions = PdfPermissions.All, PdfEncryption algorithm = PdfEncryption.Aes256)
        {
            Action<DocumentDescriptor> protect = d => d.Encrypt(userPassword, ownerPassword, permissions, algorithm);
            Document.Create(protect); // checks the arguments now rather than when the PDF is generated
            _protection = protect;
            return this;
        }

        /// <summary>Changes colours, font, page size or margins.</summary>
        public Letter Theme(Action<DocumentTheme> theme)
        {
            (theme ?? throw new ArgumentNullException(nameof(theme)))(_theme);
            return this;
        }

        /// <summary>Uses another set of labels, such as <see cref="DocumentLabels.German"/>.</summary>
        public Letter Labels(DocumentLabels labels)
        {
            _labels = (labels ?? throw new ArgumentNullException(nameof(labels))).Copy();
            return this;
        }

        /// <summary>The culture for the date, such as <c>de-DE</c>.</summary>
        public Letter Culture(string name)
        {
            _culture = CultureInfo.GetCultureInfo(name);
            return this;
        }

        /// <summary>A .NET date format such as <c>dd.MM.yyyy</c>.</summary>
        public Letter DateFormat(string pattern)
        {
            _dateFormat = pattern;
            return this;
        }

        /// <summary>Generates the PDF.</summary>
        public byte[] GeneratePdf() => ToDocument().GeneratePdf();

        /// <summary>Generates the PDF into a stream.</summary>
        public void GeneratePdf(Stream output) => ToDocument().GeneratePdf(output);

        /// <summary>Generates the PDF into a file.</summary>
        public void GeneratePdf(string path) => ToDocument().GeneratePdf(path);

        /// <summary>Builds the layout document, so it can be adjusted or generated later.</summary>
        public Document ToDocument()
        {
            var din = _layout != LetterLayout.Standard;
            var formA = _layout == LetterLayout.Din5008A;
            var date = new Money("EUR", _culture).Date(_date, _dateFormat);
            var muted = CommercialRenderer.Hex(_theme.MutedColor);

            return Document.Create(d =>
            {
                d.Title(_subject ?? "Letter").Language(_culture.Name).Creator("FreePdf.Documents").DefaultTextStyle(s => _theme.Base(s).LineHeight(1.3));
                if (_from?.NameValue != null)
                {
                    d.Author(_from.NameValue);
                }

                _protection?.Invoke(d);

                d.Page(page =>
                {
                    if (din)
                    {
                        page.Size(PageSize.A4).MarginLeft(25 * Mm).MarginRight(20 * Mm).MarginTop(TopMargin).MarginBottom(20 * Mm);
                    }
                    else
                    {
                        page.Size(_theme.Page).Margin(_theme.MarginPoints);
                    }

                    if (din || _marking != null)
                    {
                        PageMarks(page.Background(), din ? PageSize.A4 : _theme.Page, din ? FoldMarkPositions(formA) : new List<(double, double)>());
                    }

                    page.Content().Column(col =>
                    {
                        if (din)
                        {
                            DinHeader(col, formA, date);
                        }
                        else
                        {
                            StandardHeader(col, date);
                        }

                        col.Item().Column(body =>
                        {
                            body.Spacing(_theme.Size * 0.9);
                            if (_subject != null)
                            {
                                body.Item().PaddingBottom(_theme.Size).Text(_subject).Bold();
                            }

                            if (_salutation != null)
                            {
                                body.Item().Text(_salutation);
                            }

                            foreach (var part in _body)
                            {
                                body.Item().Compose(part);
                            }

                            body.Item().KeepTogether().Column(sign =>
                            {
                                if (_closing != null)
                                {
                                    sign.Item().PaddingTop(_theme.Size * 0.5).Text(_closing);
                                }

                                if (_signature != null)
                                {
                                    sign.Item().PaddingVertical(4).Height(_signatureHeight).Image(_signature).FitArea();
                                }
                                else if (_closing != null || _signatory != null)
                                {
                                    sign.Item().Height(_theme.Size * 3.5);
                                }

                                if (_signatory != null)
                                {
                                    sign.Item().Text(_signatory);
                                }

                                if (_signatoryTitle != null)
                                {
                                    sign.Item().Text(_signatoryTitle).FontColor(_theme.MutedColor);
                                }
                            });

                            if (_enclosures.Count > 0)
                            {
                                body.Item().PaddingTop(_theme.Size).Column(c =>
                                {
                                    c.Item().Text(_labels.Enclosures).Bold();
                                    foreach (var e in _enclosures)
                                    {
                                        c.Item().Text(e);
                                    }
                                });
                            }

                            if (_copies.Count > 0)
                            {
                                body.Item().Text(_labels.CarbonCopy + ": " + string.Join(", ", _copies));
                            }

                            if (_slip != null)
                            {
                                body.Item().PaddingTop(_theme.Size * 1.5).Compose(SlipContent);
                            }
                        });
                    });

                    if (_footer != null || _pageNumbers)
                    {
                        page.Footer().PaddingTop(10).Row(r =>
                        {
                            r.RelativeItem().Text(_footer ?? string.Empty).FontSize(_theme.Size * 0.8).FontColor(_theme.MutedColor);
                            if (_pageNumbers)
                            {
                                r.ConstantItem(90).Text(t =>
                                {
                                    t.AlignRight();
                                    t.DefaultStyle(s => s.FontSize(_theme.Size * 0.8).FontColor(_theme.MutedColor));
                                    var parts = _labels.Page.Split(new[] { "{0}", "{1}" }, StringSplitOptions.None);
                                    t.Span(parts[0]);
                                    t.CurrentPageNumber();
                                    if (parts.Length > 1)
                                    {
                                        t.Span(parts[1]);
                                        t.TotalPages();
                                    }

                                    if (parts.Length > 2)
                                    {
                                        t.Span(parts[2]);
                                    }
                                });
                            }
                        });
                    }
                });
            });
        }

        private void StandardHeader(ColumnDescriptor col, string date)
        {
            col.Item().PaddingBottom(30).Row(row =>
            {
                var left = row.RelativeItem();
                if (_logo != null)
                {
                    left.AlignLeft().Height(_logoHeight).Image(_logo).FitArea();
                }
                else if (_from?.NameValue != null)
                {
                    left.Text(_from.NameValue).FontSize(_theme.Size * 1.6).Bold().FontColor(_theme.AccentColor);
                }

                if (_from != null)
                {
                    row.ConstantItem(200).Column(c =>
                    {
                        foreach (var line in _from.Lines(includeName: _logo != null))
                        {
                            c.Item().Text(line).FontColor(_theme.MutedColor).AlignRight();
                        }

                        foreach (var (label, value, _) in _from.Details)
                        {
                            c.Item().Text((label != null ? label + " " : string.Empty) + value).FontColor(_theme.MutedColor).AlignRight();
                        }
                    });
                }
            });

            col.Item().PaddingBottom(20).Column(c =>
            {
                foreach (var line in _to?.Lines() ?? Enumerable.Empty<string>())
                {
                    c.Item().Text(line);
                }
            });

            col.Item().PaddingBottom(20).Column(c =>
            {
                c.Item().Text(date);
                foreach (var (label, value) in _references)
                {
                    c.Item().Text(t =>
                    {
                        t.Span(label + ": ").FontColor(_theme.MutedColor);
                        t.Span(value);
                    });
                }
            });
        }

        private void DinHeader(ColumnDescriptor col, bool formA, string date)
        {
            // Positions are measured from the top of the page; the letterhead fills the space
            // between the top margin and the address field (15 mm in form A, 33 mm in form B).
            var letterhead = ((formA ? 27 : 45) * Mm) - TopMargin;
            col.Item().Height(letterhead).PaddingBottom(2 * Mm).Row(row =>
            {
                var left = row.RelativeItem();
                if (_logo != null)
                {
                    left.AlignLeft().Height(Math.Min(_logoHeight, letterhead - (2 * Mm))).Image(_logo).FitArea();
                }

                if (_from?.NameValue != null)
                {
                    row.AutoItem().AlignBottom().Text(_from.NameValue).FontSize(_theme.Size * 1.4).Bold().FontColor(_theme.AccentColor);
                }
            });

            col.Item().Height(45 * Mm).Row(row =>
            {
                // Address field: 85 mm wide from 20 mm, text inset 5 mm (so it starts at the 25 mm margin).
                row.ConstantItem(80 * Mm).Column(field =>
                {
                    field.Item().Height(17.7 * Mm).AlignBottom().PaddingBottom(1.5 * Mm).Text(
                        string.Join(" · ", _from?.Lines() ?? Enumerable.Empty<string>())).FontSize(7).Underline().FontColor(_theme.MutedColor);
                    field.Item().Height(27.3 * Mm).Column(recipient =>
                    {
                        foreach (var line in _to?.Lines() ?? Enumerable.Empty<string>())
                        {
                            recipient.Item().Text(line).LineHeight(1.15);
                        }
                    });
                });

                // Information block from 125 mm, starting 5 mm below the top of the address field.
                row.ConstantItem(20 * Mm);
                row.RelativeItem().PaddingTop(5 * Mm).Column(info =>
                {
                    info.Spacing(1);
                    foreach (var (label, value) in _references)
                    {
                        InfoLine(info, label, value);
                    }

                    if (_from != null)
                    {
                        foreach (var (label, value, kind) in _from.Details)
                        {
                            InfoLine(info, label ?? KindLabel(kind), value);
                        }
                    }

                    InfoLine(info, _labels.Date, date);
                });
            });

            // The subject starts 8.46 mm (two blank lines) below the address field.
            col.Item().Height(8.46 * Mm);
        }

        private string KindLabel(ContactKind kind) => kind switch
        {
            ContactKind.Phone => _labels.Phone,
            ContactKind.Email => _labels.Email,
            ContactKind.Website => _labels.Website,
            _ => string.Empty,
        };

        private void InfoLine(ColumnDescriptor info, string label, string value) => info.Item().Row(r =>
        {
            r.ConstantItem(26 * Mm).Text(label).FontSize(_theme.Size * 0.85).FontColor(_theme.MutedColor);
            r.RelativeItem().Text(value).FontSize(_theme.Size * 0.85);
        });

        private static List<(double At, double Length)> FoldMarkPositions(bool formA) =>
            new[] { ((formA ? 87 : 105) * Mm, 5.0), (148.5 * Mm, 8.0), ((formA ? 192 : 210) * Mm, 5.0) }.OrderBy(m => m.Item1).ToList();

        // Draws, measured from the top of the page: the protective marking in the top and bottom margins,
        // and the fold and punch marks at the left edge.
        private void PageMarks(IContainer background, PageSize size, List<(double At, double Length)> marks)
        {
            var band = 10 * Mm;
            var markingColor = _markingColor ?? PdfColor.Black;
            background.Column(c =>
            {
                var y = 0.0;
                if (_marking != null)
                {
                    c.Item().Height(band).AlignMiddle().Text(_marking).Bold().FontSize(_theme.Size).FontColor(markingColor).AlignCenter();
                    y = band;
                }

                foreach (var (at, length) in marks)
                {
                    c.Item().Height(at - y);
                    c.Item().PaddingLeft(3 * Mm).Width(length * Mm).LineHorizontal(0.4).LineColor("#9CA3AF");
                    y = at + 0.4;
                }

                if (_marking != null)
                {
                    c.Item().Height(size.Height - band - y);
                    c.Item().Height(band).AlignMiddle().Text(_marking).Bold().FontSize(_theme.Size).FontColor(markingColor).AlignCenter();
                }
            });
        }

        private void SlipContent(IContainer container)
        {
            var slip = _slip!;
            var small = _theme.Size * 0.8;
            container.KeepTogether().Column(col =>
            {
                col.Item().Row(r =>
                {
                    r.RelativeItem().AlignMiddle().LineHorizontal(0.6).LineColor(_theme.MutedColor).Dashed();
                    r.AutoItem().PaddingHorizontal(6).Text(slip.CutLineText ?? _labels.DetachAndReturn).FontSize(small).FontColor(_theme.MutedColor);
                    r.RelativeItem().AlignMiddle().LineHorizontal(0.6).LineColor(_theme.MutedColor).Dashed();
                });

                col.Item().PaddingTop(_theme.Size).Border(0.75, _theme.LineColor).Padding(_theme.Size).Row(row =>
                {
                    row.Spacing(_theme.Size);
                    row.RelativeItem().Column(details =>
                    {
                        details.Spacing(_theme.Size * 0.3);
                        if (slip.TitleValue != null)
                        {
                            details.Item().Text(slip.TitleValue).Bold().FontSize(_theme.Size * 1.1).FontColor(_theme.AccentColor);
                        }

                        if (_to?.NameValue != null)
                        {
                            details.Item().Text(_to.NameValue);
                        }

                        foreach (var (label, value, strong) in slip.Lines)
                        {
                            details.Item().Row(r =>
                            {
                                r.ConstantItem(35 * Mm).AlignBottom().Text(label).FontColor(_theme.MutedColor);
                                var text = r.RelativeItem().Text(value);
                                if (strong)
                                {
                                    text.Bold().FontSize(_theme.Size * 1.3);
                                }
                            });
                        }

                        if (slip.BarcodeValue != null)
                        {
                            details.Item().PaddingTop(_theme.Size * 0.4).Width(70 * Mm).Barcode(slip.BarcodeValue).BarHeight(11, Unit.Millimetre);
                        }

                        if (slip.InstructionsValue != null)
                        {
                            details.Item().PaddingTop(_theme.Size * 0.3).Text(slip.InstructionsValue).FontSize(small).FontColor(_theme.MutedColor);
                        }
                    });

                    if (slip.QrValue != null)
                    {
                        row.ConstantItem(30 * Mm).Column(qr =>
                        {
                            qr.Item().QrCode(slip.QrValue).QuietZone(0);
                            if (slip.QrCaption != null)
                            {
                                qr.Item().PaddingTop(3).Text(slip.QrCaption).FontSize(small).FontColor(_theme.MutedColor).AlignCenter();
                            }
                        });
                    }
                });
            });
        }
    }
}

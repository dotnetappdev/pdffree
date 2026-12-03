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

                d.Page(page =>
                {
                    if (din)
                    {
                        page.Size(PageSize.A4).MarginLeft(25 * Mm).MarginRight(20 * Mm).MarginTop(TopMargin).MarginBottom(20 * Mm);
                        FoldMarks(page.Background(), formA);
                    }
                    else
                    {
                        page.Size(_theme.Page).Margin(_theme.MarginPoints);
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

                        foreach (var (label, value) in _from.Details)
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
                        foreach (var (label, value) in _from.Details)
                        {
                            InfoLine(info, label ?? string.Empty, value);
                        }
                    }

                    InfoLine(info, _labels.Date, date);
                });
            });

            // The subject starts 8.46 mm (two blank lines) below the address field.
            col.Item().Height(8.46 * Mm);
        }

        private void InfoLine(ColumnDescriptor info, string label, string value) => info.Item().Row(r =>
        {
            r.ConstantItem(26 * Mm).Text(label).FontSize(_theme.Size * 0.85).FontColor(_theme.MutedColor);
            r.RelativeItem().Text(value).FontSize(_theme.Size * 0.85);
        });

        private static void FoldMarks(IContainer background, bool formA)
        {
            var first = (formA ? 87 : 105) * Mm;
            var second = (formA ? 192 : 210) * Mm;
            var punch = 148.5 * Mm;
            var marks = new[] { (first, 5.0), (punch, 8.0), (second, 5.0) }.OrderBy(m => m.Item1).ToList();
            background.PaddingLeft(3 * Mm).Column(c =>
            {
                var y = 0.0;
                foreach (var (at, length) in marks)
                {
                    c.Item().Height(at - y);
                    c.Item().Width(length * Mm).LineHorizontal(0.4).LineColor("#9CA3AF");
                    y = at + 0.4;
                }
            });
        }
    }
}

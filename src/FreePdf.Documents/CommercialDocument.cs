using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FreePdf.Layout;

namespace FreePdf.Documents
{
    /// <summary>
    /// The fluent builder shared by <see cref="Invoice"/>, <see cref="Quote"/>,
    /// <see cref="CreditNote"/> and <see cref="Receipt"/>.
    /// </summary>
    /// <typeparam name="TSelf">The concrete document type, so every method returns it.</typeparam>
    public abstract class CommercialDocument<TSelf>
        where TSelf : CommercialDocument<TSelf>
    {
        private readonly List<LineItemDescriptor> _items = new List<LineItemDescriptor>();
        private readonly List<(string Label, string Value)> _paymentDetails = new List<(string, string)>();
        private readonly List<(string Label, string Value)> _extraMeta = new List<(string, string)>();
        private decimal _discountPercent;
        private decimal _discountAmount;
        private decimal _shipping;
        private decimal _shippingTaxRate;
        private decimal? _paid;
        private string _currency = "USD";
        private CultureInfo _culture = CultureInfo.CurrentCulture;
        private string? _dateFormat;

        /// <summary>Starts a document with its number.</summary>
        protected CommercialDocument(string number)
        {
            if (string.IsNullOrWhiteSpace(number))
            {
                throw new ArgumentException("A document number is required.", nameof(number));
            }

            Number = number;
        }

        /// <summary>The document number.</summary>
        public string Number { get; }

        /// <summary>The issue date (default: today).</summary>
        protected DateTime IssueDate { get; private set; } = DateTime.Today;

        /// <summary>The labels in use.</summary>
        protected DocumentLabels Words { get; private set; } = DocumentLabels.English;

        /// <summary>Formats amounts and dates.</summary>
        internal Money Money => new Money(_currency, _culture);

        internal DocumentTheme ThemeValue { get; } = new DocumentTheme();

        internal PartyDescriptor? SellerValue { get; private set; }

        internal PartyDescriptor? BuyerValue { get; private set; }

        internal PartyDescriptor? ShipToValue { get; private set; }

        internal string? ReferenceValue { get; private set; }

        internal string? NotesValue { get; private set; }

        internal string? TermsValue { get; private set; }

        internal string? FooterValue { get; private set; }

        internal string? TitleOverride { get; private set; }

        internal byte[]? LogoValue { get; private set; }

        internal double LogoHeight { get; private set; } = 48;

        internal decimal DefaultRate { get; private set; }

        internal IReadOnlyList<LineItemDescriptor> ItemList => _items;

        internal IReadOnlyList<(string Label, string Value)> PaymentDetails => _paymentDetails;

        internal IReadOnlyList<(string Label, string Value)> ExtraMeta => _extraMeta;

        internal Func<DocumentTotals, string>? QrText { get; private set; }

        internal string? QrCaption { get; private set; }

        internal DateTime IssueDateValue => IssueDate;

        internal string? IbanValue { get; private set; }

        internal DateTime? DeliveryDateValue { get; private set; }

        internal string? BicValue { get; private set; }

        internal string? ExemptionReason { get; private set; }

        internal EInvoiceProfile? EInvoiceValue { get; private set; }

        internal Action<DocumentDescriptor>? Protection { get; private set; }

        /// <summary>The e-invoice XML for this document, or null when it is not an e-invoice.</summary>
        internal virtual string? EInvoiceXml(EInvoiceProfile profile) => null;

        private TSelf This => (TSelf)this;

        /// <summary>The date the document was issued (default: today).</summary>
        public TSelf Issued(DateTime date)
        {
            IssueDate = date;
            return This;
        }

        /// <summary>Who issues the document.</summary>
        public TSelf Seller(Action<PartyDescriptor> seller)
        {
            SellerValue = PartyDescriptor.Build(seller);
            return This;
        }

        /// <summary>Who the document is for.</summary>
        public TSelf Buyer(Action<PartyDescriptor> buyer)
        {
            BuyerValue = PartyDescriptor.Build(buyer);
            return This;
        }

        /// <summary>A delivery address, if it differs from the buyer's.</summary>
        public TSelf ShipTo(Action<PartyDescriptor> shipTo)
        {
            ShipToValue = PartyDescriptor.Build(shipTo);
            return This;
        }

        /// <summary>The buyer's reference, such as a purchase order number.</summary>
        public TSelf Reference(string reference)
        {
            ReferenceValue = reference;
            return This;
        }

        /// <summary>Another labelled line in the header block, such as "Customer no.".</summary>
        public TSelf Meta(string label, string value)
        {
            _extraMeta.Add((label, value));
            return This;
        }

        /// <summary>
        /// The ISO 4217 currency code, such as GBP, EUR or USD (default USD), and optionally the
        /// culture whose number format is used (default: the current culture).
        /// </summary>
        public TSelf Currency(string code, CultureInfo? culture = null)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                throw new ArgumentException("A currency code is required.", nameof(code));
            }

            _currency = code.Trim().ToUpperInvariant();
            if (culture != null)
            {
                _culture = culture;
            }

            return This;
        }

        /// <summary>The culture for number and date formats, such as <c>en-GB</c> or <c>de-DE</c>.</summary>
        public TSelf Culture(string name) => Culture(CultureInfo.GetCultureInfo(name));

        /// <inheritdoc cref="Culture(string)"/>
        public TSelf Culture(CultureInfo culture)
        {
            _culture = culture ?? throw new ArgumentNullException(nameof(culture));
            return This;
        }

        /// <summary>A .NET date format such as <c>dd/MM/yyyy</c> (default: "3 December 2026", or "December 3, 2026" for en-US).</summary>
        public TSelf DateFormat(string pattern)
        {
            _dateFormat = pattern;
            return This;
        }

        /// <summary>The tax rate in percent for lines that do not set their own.</summary>
        public TSelf TaxRate(decimal percent)
        {
            if (percent < 0 || percent > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(percent), "Tax rates are percentages between 0 and 100.");
            }

            DefaultRate = percent;
            return This;
        }

        /// <summary>Adds a line.</summary>
        public TSelf Item(string description, decimal quantity, decimal unitPrice, decimal? taxRate = null)
        {
            var item = new LineItemDescriptor().Description(description).Quantity(quantity).UnitPrice(unitPrice);
            if (taxRate is decimal rate)
            {
                item.TaxRate(rate);
            }

            _items.Add(item);
            return This;
        }

        /// <summary>Adds a line with every option: detail text, unit, discount and tax rate.</summary>
        public TSelf Item(Action<LineItemDescriptor> item)
        {
            var descriptor = new LineItemDescriptor();
            (item ?? throw new ArgumentNullException(nameof(item)))(descriptor);
            _items.Add(descriptor);
            return This;
        }

        /// <summary>Adds every line in a list, in order.</summary>
        /// <example><c>invoice.Items(order.Lines)</c>, where <c>Lines</c> is a <c>List&lt;LineItem&gt;</c>.</example>
        public TSelf Items(IEnumerable<LineItem> items)
        {
            foreach (var item in items ?? throw new ArgumentNullException(nameof(items)))
            {
                _items.Add((item ?? throw new ArgumentException("The list contains a null line.", nameof(items))).ToDescriptor());
            }

            return This;
        }

        /// <summary>Adds the lines given, in order.</summary>
        public TSelf Items(params LineItem[] items) => Items((IEnumerable<LineItem>)items);

        /// <summary>Adds a line for each element of your own collection, turned into a <see cref="LineItem"/>.</summary>
        /// <example><c>invoice.Items(cart, c =&gt; new LineItem(c.Name, c.Quantity, c.Price) { Detail = c.Sku })</c></example>
        public TSelf Items<T>(IEnumerable<T> source, Func<T, LineItem> select)
        {
            if (select is null)
            {
                throw new ArgumentNullException(nameof(select));
            }

            foreach (var element in source ?? throw new ArgumentNullException(nameof(source)))
            {
                _items.Add((select(element) ?? throw new InvalidOperationException("The selector returned null.")).ToDescriptor());
            }

            return This;
        }

        /// <summary>Adds a line for each element of your own collection, described with the fluent line builder.</summary>
        /// <example><c>invoice.Items(cart, (c, line) =&gt; line.Description(c.Name).Quantity(c.Quantity).UnitPrice(c.Price))</c></example>
        public TSelf Items<T>(IEnumerable<T> source, Action<T, LineItemDescriptor> map)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            foreach (var element in source ?? throw new ArgumentNullException(nameof(source)))
            {
                var descriptor = new LineItemDescriptor();
                map(element, descriptor);
                _items.Add(descriptor);
            }

            return This;
        }

        /// <summary>A discount on the whole document, in percent of the subtotal.</summary>
        public TSelf Discount(decimal percent)
        {
            if (percent < 0 || percent > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(percent), "Discounts are percentages between 0 and 100.");
            }

            _discountPercent = percent;
            _discountAmount = 0;
            return This;
        }

        /// <summary>A discount on the whole document, as a fixed amount.</summary>
        public TSelf DiscountAmount(decimal amount)
        {
            _discountAmount = amount >= 0 ? amount : throw new ArgumentOutOfRangeException(nameof(amount));
            _discountPercent = 0;
            return This;
        }

        /// <summary>A shipping charge, taxed at <paramref name="taxRate"/> percent.</summary>
        public TSelf Shipping(decimal amount, decimal taxRate = 0)
        {
            _shipping = amount;
            _shippingTaxRate = taxRate;
            return This;
        }

        /// <summary>An amount already paid, such as a deposit.</summary>
        public TSelf Paid(decimal amount)
        {
            _paid = amount;
            return This;
        }

        /// <summary>A note to the reader, such as a thank-you.</summary>
        public TSelf Notes(string notes)
        {
            NotesValue = notes;
            return This;
        }

        /// <summary>Payment terms, such as "Payment within 30 days".</summary>
        public TSelf PaymentTerms(string terms)
        {
            TermsValue = terms;
            return This;
        }

        /// <summary>A line of payment details, such as ("IBAN", "GB33 BUKB …").</summary>
        public TSelf PaymentDetail(string label, string value)
        {
            _paymentDetails.Add((label, value));
            return This;
        }

        /// <summary>
        /// A QR code next to the payment details, such as a payment link. Its text can depend on the
        /// totals, for example to include the balance due.
        /// </summary>
        /// <param name="text">Builds the QR code's text from the totals.</param>
        /// <param name="caption">A short line under the code; defaults to the "Scan to pay" label.</param>
        public TSelf PaymentQrCode(Func<DocumentTotals, string> text, string? caption = null)
        {
            QrText = text ?? throw new ArgumentNullException(nameof(text));
            QrCaption = caption;
            return This;
        }

        /// <summary>A QR code next to the payment details, such as a payment link.</summary>
        /// <param name="text">The QR code's text.</param>
        /// <param name="caption">A short line under the code; defaults to the "Scan to pay" label.</param>
        public TSelf PaymentQrCode(string text, string? caption = null)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            return PaymentQrCode(_ => text, caption);
        }

        /// <summary>
        /// An EPC QR code (GiroCode) for the balance due, which banking apps in the euro area scan to
        /// pre-fill a SEPA transfer. The document must be in euros. Also adds the IBAN and BIC to the
        /// payment details. The reference defaults to the document number.
        /// </summary>
        /// <param name="iban">The IBAN to pay into.</param>
        /// <param name="bic">The BIC, if any.</param>
        /// <param name="beneficiary">The account holder; defaults to the seller's name.</param>
        /// <param name="reference">The payment reference; defaults to the document number.</param>
        public TSelf SepaQrCode(string iban, string? bic = null, string? beneficiary = null, string? reference = null)
        {
            if (!PaymentQr.IsValidIban(iban))
            {
                throw new ArgumentException($"'{iban}' is not a valid IBAN.", nameof(iban));
            }

            PaymentAccount(iban, bic);
            return PaymentQrCode(totals =>
            {
                if (!string.Equals(_currency, "EUR", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"An EPC QR code is for euro payments; this document is in {_currency}.");
                }

                var name = beneficiary ?? SellerValue?.NameValue
                    ?? throw new InvalidOperationException("Set the seller's name or pass a beneficiary for the EPC QR code.");
                var amount = ShowBalance ? totals.BalanceDue : totals.Total;
                return PaymentQr.Epc(name, iban, amount >= 0.01m ? amount : (decimal?)null, reference ?? Number, bic);
            });
        }

        /// <summary>
        /// When the goods or services were delivered, shown under the date. E-invoices without one
        /// give the issue date as the delivery date.
        /// </summary>
        public TSelf DeliveryDate(DateTime date)
        {
            DeliveryDateValue = date;
            return This;
        }

        /// <summary>
        /// The bank account to pay into. Adds the IBAN and BIC to the payment details, and e-invoices
        /// name SEPA credit transfer to this account as the means of payment.
        /// </summary>
        /// <param name="iban">The IBAN; its check digits are verified.</param>
        /// <param name="bic">The BIC, if any.</param>
        public TSelf PaymentAccount(string iban, string? bic = null)
        {
            if (!PaymentQr.IsValidIban(iban))
            {
                throw new ArgumentException($"'{iban}' is not a valid IBAN.", nameof(iban));
            }

            if (IbanValue == null)
            {
                PaymentDetail("IBAN", iban);
                if (!string.IsNullOrEmpty(bic))
                {
                    PaymentDetail("BIC", bic!);
                }
            }

            IbanValue = iban;
            BicValue = bic;
            return This;
        }

        /// <summary>
        /// Why 0% lines carry no VAT, such as "Kleinunternehmer gemäß § 19 UStG". Printed under the
        /// totals, and e-invoices then mark those lines exempt (category E) instead of zero-rated (Z).
        /// </summary>
        public TSelf TaxExemption(string reason)
        {
            ExemptionReason = string.IsNullOrWhiteSpace(reason) ? throw new ArgumentException("Give the reason for the exemption.", nameof(reason)) : reason;
            return This;
        }

        /// <summary>
        /// Makes the PDF an e-invoice: PDF/A-3b with Factur-X / ZUGFeRD 2 XML embedded, which
        /// accounting systems read instead of the printed page. Needs structured addresses
        /// (<see cref="PartyDescriptor.PostalAddress"/>) for seller and buyer, and the seller's VAT number.
        /// </summary>
        /// <param name="profile">How much the XML carries; EN 16931 is the usual choice.</param>
        protected TSelf EnableEInvoice(EInvoiceProfile profile)
        {
            EInvoiceValue = profile;
            return This;
        }

        /// <summary>A JPEG or PNG logo shown at the top left, <paramref name="height"/> points tall.</summary>
        public TSelf Logo(byte[] image, double height = 48)
        {
            LogoValue = image ?? throw new ArgumentNullException(nameof(image));
            LogoHeight = height;
            return This;
        }

        /// <summary>Small print at the bottom of every page, such as company registration details.</summary>
        public TSelf Footer(string text)
        {
            FooterValue = text;
            return This;
        }

        /// <summary>Replaces the title (for example "Tax invoice" or "Pro forma invoice").</summary>
        public TSelf Title(string title)
        {
            TitleOverride = title;
            return This;
        }

        /// <summary>
        /// Protects the PDF with a password, encrypting it with AES (the PDF standard security handler).
        /// </summary>
        /// <param name="userPassword">The password that opens it; an empty string opens without one, with the <paramref name="permissions"/> still applying.</param>
        /// <param name="ownerPassword">The password that lifts every restriction. Null uses a random one nobody knows.</param>
        /// <param name="permissions">What someone with the user password may do (default: everything).</param>
        /// <param name="algorithm">AES-256 (the default) or AES-128 for older readers.</param>
        /// <remarks>E-invoices are PDF/A, which does not allow encryption, so this cannot be combined with <c>EInvoice()</c>.</remarks>
        public TSelf Encrypt(string userPassword, string? ownerPassword = null,
            PdfPermissions permissions = PdfPermissions.All, PdfEncryption algorithm = PdfEncryption.Aes256)
        {
            Action<DocumentDescriptor> protect = d => d.Encrypt(userPassword, ownerPassword, permissions, algorithm);
            Document.Create(protect); // checks the arguments now rather than when the PDF is generated
            Protection = protect;
            return This;
        }

        /// <summary>Changes colours, font, page size or margins.</summary>
        public TSelf Theme(Action<DocumentTheme> theme)
        {
            (theme ?? throw new ArgumentNullException(nameof(theme)))(ThemeValue);
            return This;
        }

        /// <summary>Uses another set of labels, such as <see cref="DocumentLabels.German"/>.</summary>
        public TSelf Labels(DocumentLabels labels)
        {
            Words = (labels ?? throw new ArgumentNullException(nameof(labels))).Copy();
            return This;
        }

        /// <summary>Changes individual labels, such as <c>l => l.Tax = "GST"</c>.</summary>
        public TSelf Labels(Action<DocumentLabels> change)
        {
            var copy = Words.Copy();
            (change ?? throw new ArgumentNullException(nameof(change)))(copy);
            Words = copy;
            return This;
        }

        /// <summary>Calculates the line amounts, discount, tax per rate, total and balance.</summary>
        public DocumentTotals CalculateTotals()
        {
            var money = Money;
            var lines = _items.Select(i => new LineTotal(
                i.DescriptionValue,
                i.QuantityValue,
                i.UnitPriceValue,
                i.DiscountPercent,
                i.TaxRateValue ?? DefaultRate,
                money.Round(i.QuantityValue * i.UnitPriceValue * (1 - (i.DiscountPercent / 100))))).ToList();

            var subtotal = lines.Sum(l => l.Net);
            var discount = _discountPercent > 0 ? money.Round(subtotal * _discountPercent / 100) : Math.Min(_discountAmount, Math.Max(0, subtotal));
            var shipping = money.Round(_shipping);

            // Spread the discount over the rates in proportion to their lines, giving the last rate
            // the remainder, so the parts add up to the discount exactly.
            var groups = lines.GroupBy(l => l.TaxRate).OrderBy(g => g.Key).Select(g => (Rate: g.Key, Net: g.Sum(l => l.Net))).ToList();
            if (shipping != 0 && groups.All(g => g.Rate != _shippingTaxRate))
            {
                groups.Add((_shippingTaxRate, 0m));
                groups.Sort((x, y) => x.Rate.CompareTo(y.Rate));
            }

            var breakdown = new List<RateBreakdown>();
            var allocated = 0m;
            var lastWithLines = groups.FindLastIndex(g => g.Net != 0);
            for (var i = 0; i < groups.Count; i++)
            {
                var (rate, net) = groups[i];
                var share = i == lastWithLines ? discount - allocated : subtotal == 0 ? 0 : money.Round(discount * net / subtotal);
                allocated += share;
                var ship = rate == _shippingTaxRate ? shipping : 0;
                var basis = net - share + ship;
                breakdown.Add(new RateBreakdown(rate, net, share, ship, basis, money.Round(basis * rate / 100)));
            }

            var taxes = breakdown.Where(r => r.Rate > 0).Select(r => new TaxTotal(r.Rate, r.Basis, r.Tax)).ToList();

            var totalBeforePaid = subtotal - discount + shipping + taxes.Sum(t => t.Amount);
            return new DocumentTotals(lines, subtotal, discount, shipping, taxes, _paid ?? DefaultPaid(totalBeforePaid)) { Breakdown = breakdown };
        }

        /// <summary>Builds the layout document, so it can be adjusted or generated later.</summary>
        public Document ToDocument() => CommercialRenderer.Render(this);

        /// <summary>Generates the PDF.</summary>
        public byte[] GeneratePdf() => ToDocument().GeneratePdf();

        /// <summary>Generates the PDF into a stream.</summary>
        public void GeneratePdf(Stream output) => ToDocument().GeneratePdf(output);

        /// <summary>Generates the PDF into a file.</summary>
        public void GeneratePdf(string path) => ToDocument().GeneratePdf(path);

        /// <summary>The title, such as "Invoice".</summary>
        protected abstract string DefaultTitle(DocumentLabels labels);

        /// <summary>Extra labelled lines for the header block, such as the due date.</summary>
        protected virtual IEnumerable<(string Label, DateTime? Date, string? Text)> KindMeta(DocumentLabels labels) =>
            Enumerable.Empty<(string, DateTime?, string?)>();

        /// <summary>What counts as paid when <see cref="Paid"/> was not called.</summary>
        protected virtual decimal DefaultPaid(decimal total) => 0;

        /// <summary>Whether to show the paid amount and balance due under the total.</summary>
        protected virtual bool ShowsBalance => true;

        /// <summary>The captions over the three address boxes: issuer, recipient and delivery address.</summary>
        protected virtual (string Issuer, string Recipient, string Delivery) PartyCaptions(DocumentLabels labels) =>
            (labels.From, labels.BillTo, labels.ShipTo);

        internal (string Issuer, string Recipient, string Delivery) Captions => PartyCaptions(Words);

        internal bool ShowBalance => ShowsBalance;

        internal string TitleText => TitleOverride ?? DefaultTitle(Words);

        internal DocumentLabels LabelsValue => Words;

        internal IEnumerable<(string Label, string Value)> MetaRows()
        {
            var money = Money;
            yield return (Words.Number, Number);
            yield return (Words.Date, money.Date(IssueDate, _dateFormat));
            foreach (var (label, date, text) in KindMeta(Words))
            {
                var value = date is DateTime d ? money.Date(d, _dateFormat) : text;
                if (!string.IsNullOrEmpty(value))
                {
                    yield return (label, value!);
                }
            }

            if (DeliveryDateValue is DateTime delivered)
            {
                yield return (Words.DeliveryDate, money.Date(delivered, _dateFormat));
            }

            if (!string.IsNullOrEmpty(ReferenceValue))
            {
                yield return (Words.Reference, ReferenceValue!);
            }

            foreach (var extra in _extraMeta)
            {
                yield return extra;
            }
        }
    }

    /// <summary>An invoice.</summary>
    /// <example>
    /// <code>
    /// byte[] pdf = Invoice.Create("INV-2026-0042")
    ///     .Issued(new DateTime(2026, 12, 3)).DueInDays(30)
    ///     .Seller(s => s.Name("Acme Ltd").Address("1 High Street", "London EC1A 1AA").TaxId("GB123456789"))
    ///     .Buyer(b => b.Name("Globex Corporation").Contact("Jane Doe").Address("42 Market Street", "Springfield"))
    ///     .Currency("GBP", CultureInfo.GetCultureInfo("en-GB")).TaxRate(20)
    ///     .Item("Website design", 1, 1500m)
    ///     .Item(i => i.Description("Support").Detail("December").Quantity(10, "hrs").UnitPrice(80))
    ///     .PaymentDetail("Sort code", "12-34-56").PaymentDetail("Account", "12345678")
    ///     .GeneratePdf();
    /// </code>
    /// </example>
    public sealed class Invoice : CommercialDocument<Invoice>
    {
        private DateTime? _due;
        private int? _dueDays;

        private Invoice(string number)
            : base(number)
        {
        }

        /// <summary>Starts an invoice.</summary>
        public static Invoice Create(string number) => new Invoice(number);

        /// <summary>The payment due date.</summary>
        public Invoice Due(DateTime date)
        {
            _due = date;
            _dueDays = null;
            return this;
        }

        /// <summary>The payment due date, as a number of days after the issue date.</summary>
        public Invoice DueInDays(int days)
        {
            _dueDays = days;
            _due = null;
            return this;
        }

        /// <summary>
        /// Makes the PDF a Factur-X / ZUGFeRD 2 e-invoice: PDF/A-3b with the invoice's CII XML
        /// embedded as factur-x.xml. Seller and buyer need a <see cref="PartyDescriptor.PostalAddress"/>,
        /// the seller a VAT number, and an amount due needs a due date or payment terms.
        /// </summary>
        /// <param name="profile">How much the XML carries (default EN 16931).</param>
        public Invoice EInvoice(EInvoiceProfile profile = EInvoiceProfile.EN16931) => EnableEInvoice(profile);

        /// <summary>The invoice as UN/CEFACT CII XML (the Factur-X / ZUGFeRD format), for sending on its own.</summary>
        /// <param name="profile">How much the XML carries (default EN 16931).</param>
        /// <exception cref="InvalidOperationException">Data the standard requires is missing.</exception>
        public string ToCiiXml(EInvoiceProfile profile = EInvoiceProfile.EN16931) => CiiWriter.Write(this, profile, "380", DueDate, null);

        internal override string? EInvoiceXml(EInvoiceProfile profile) => ToCiiXml(profile);

        private DateTime? DueDate => _due ?? (_dueDays is int days ? IssueDate.AddDays(days) : (DateTime?)null);

        /// <inheritdoc />
        protected override string DefaultTitle(DocumentLabels labels) => labels.Invoice;

        /// <inheritdoc />
        protected override IEnumerable<(string Label, DateTime? Date, string? Text)> KindMeta(DocumentLabels labels)
        {
            var due = _due ?? (_dueDays is int days ? IssueDate.AddDays(days) : (DateTime?)null);
            if (due != null)
            {
                yield return (labels.DueDate, due, null);
            }
        }
    }

    /// <summary>A quote (estimate): like an invoice, with a validity date and no payment balance.</summary>
    public sealed class Quote : CommercialDocument<Quote>
    {
        private DateTime? _validUntil;

        private Quote(string number)
            : base(number)
        {
        }

        /// <summary>Starts a quote.</summary>
        public static Quote Create(string number) => new Quote(number);

        /// <summary>The last day the quote is valid.</summary>
        public Quote ValidUntil(DateTime date)
        {
            _validUntil = date;
            return this;
        }

        /// <inheritdoc />
        protected override bool ShowsBalance => false;

        /// <inheritdoc />
        protected override string DefaultTitle(DocumentLabels labels) => labels.Quote;

        /// <inheritdoc />
        protected override IEnumerable<(string Label, DateTime? Date, string? Text)> KindMeta(DocumentLabels labels)
        {
            if (_validUntil != null)
            {
                yield return (labels.ValidUntil, _validUntil, null);
            }
        }
    }

    /// <summary>A credit note: amounts credited back against an earlier invoice.</summary>
    public sealed class CreditNote : CommercialDocument<CreditNote>
    {
        private string? _original;

        private CreditNote(string number)
            : base(number)
        {
        }

        /// <summary>Starts a credit note.</summary>
        public static CreditNote Create(string number) => new CreditNote(number);

        /// <summary>The number of the invoice this credit note corrects.</summary>
        public CreditNote OriginalInvoice(string invoiceNumber)
        {
            _original = invoiceNumber;
            return this;
        }

        /// <inheritdoc />
        protected override bool ShowsBalance => false;

        /// <summary>Makes the PDF a Factur-X / ZUGFeRD 2 e-invoice (a credit note, type 381). See <see cref="Invoice.EInvoice"/>.</summary>
        /// <param name="profile">How much the XML carries (default EN 16931).</param>
        public CreditNote EInvoice(EInvoiceProfile profile = EInvoiceProfile.EN16931) => EnableEInvoice(profile);

        /// <summary>The credit note as UN/CEFACT CII XML (the Factur-X / ZUGFeRD format).</summary>
        /// <param name="profile">How much the XML carries (default EN 16931).</param>
        /// <exception cref="InvalidOperationException">Data the standard requires is missing.</exception>
        public string ToCiiXml(EInvoiceProfile profile = EInvoiceProfile.EN16931) => CiiWriter.Write(this, profile, "381", null, _original);

        internal override string? EInvoiceXml(EInvoiceProfile profile) => ToCiiXml(profile);

        /// <inheritdoc />
        protected override string DefaultTitle(DocumentLabels labels) => labels.CreditNote;

        /// <inheritdoc />
        protected override IEnumerable<(string Label, DateTime? Date, string? Text)> KindMeta(DocumentLabels labels)
        {
            if (_original != null)
            {
                yield return (labels.OriginalInvoice, null, _original);
            }
        }
    }

    /// <summary>A receipt: proof of payment. Unless <c>Paid</c> says otherwise, the total counts as paid.</summary>
    public sealed class Receipt : CommercialDocument<Receipt>
    {
        private DateTime? _paidOn;
        private string? _method;

        private Receipt(string number)
            : base(number)
        {
        }

        /// <summary>Starts a receipt.</summary>
        public static Receipt Create(string number) => new Receipt(number);

        /// <summary>When the payment was received.</summary>
        public Receipt PaidOn(DateTime date)
        {
            _paidOn = date;
            return this;
        }

        /// <summary>How it was paid, such as "Visa •••• 4242".</summary>
        public Receipt PaymentMethod(string method)
        {
            _method = method;
            return this;
        }

        /// <inheritdoc />
        protected override string DefaultTitle(DocumentLabels labels) => labels.Receipt;

        /// <inheritdoc />
        protected override decimal DefaultPaid(decimal total) => total;

        /// <inheritdoc />
        protected override IEnumerable<(string Label, DateTime? Date, string? Text)> KindMeta(DocumentLabels labels)
        {
            if (_paidOn != null)
            {
                yield return (labels.PaidOn, _paidOn, null);
            }

            if (_method != null)
            {
                yield return (labels.PaymentMethod, null, _method);
            }
        }
    }

    /// <summary>
    /// A purchase order: what you are ordering from a supplier, at what price, and where and when to deliver it.
    /// You are the issuer, so the top of the page and the first address box show <see cref="From"/>, the second box
    /// the <see cref="Supplier"/>, and the third the delivery address. No balance is shown: nothing is paid yet.
    /// </summary>
    /// <example>
    /// <code>
    /// PurchaseOrder.Create("PO-2026-0318")
    ///     .From(f => f.Name("Contoso Ltd").Address("1 High Street", "Leeds LS1 4AP"))
    ///     .Supplier(s => s.Name("Fabrikam Office Supplies").Address("Unit 4, Mill Lane", "Bradford BD1 2QQ"))
    ///     .DeliverTo(d => d.Name("Contoso warehouse").Address("Gate B, Ring Road", "Leeds LS12 6EP"))
    ///     .DeliverBy(new DateTime(2026, 12, 18))
    ///     .Items(order.Lines)
    ///     .GeneratePdf();
    /// </code>
    /// </example>
    public sealed class PurchaseOrder : CommercialDocument<PurchaseOrder>
    {
        private DateTime? _deliverBy;

        private PurchaseOrder(string number)
            : base(number)
        {
        }

        /// <summary>Starts a purchase order.</summary>
        public static PurchaseOrder Create(string number) => new PurchaseOrder(number);

        /// <summary>You, the business placing the order (the same as <c>Seller</c> on other documents: the issuer).</summary>
        public PurchaseOrder From(Action<PartyDescriptor> issuer) => Seller(issuer);

        /// <summary>The supplier the order is placed with (the same as <c>Buyer</c> on other documents: the recipient).</summary>
        public PurchaseOrder Supplier(Action<PartyDescriptor> supplier) => Buyer(supplier);

        /// <summary>Where the goods should be delivered, if not to the address in <see cref="From"/>.</summary>
        public PurchaseOrder DeliverTo(Action<PartyDescriptor> address) => ShipTo(address);

        /// <summary>The date the goods are needed by.</summary>
        public PurchaseOrder DeliverBy(DateTime date)
        {
            _deliverBy = date;
            return this;
        }

        /// <inheritdoc />
        protected override bool ShowsBalance => false;

        /// <inheritdoc />
        protected override string DefaultTitle(DocumentLabels labels) => labels.PurchaseOrder;

        /// <inheritdoc />
        protected override (string Issuer, string Recipient, string Delivery) PartyCaptions(DocumentLabels labels) =>
            (labels.From, labels.Supplier, labels.DeliverTo);

        /// <inheritdoc />
        protected override IEnumerable<(string Label, DateTime? Date, string? Text)> KindMeta(DocumentLabels labels)
        {
            if (_deliverBy != null)
            {
                yield return (labels.DeliverBy, _deliverBy, null);
            }
        }
    }
}

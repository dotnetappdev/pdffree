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

        /// <summary>Adds a line for each element of a collection, such as the lines of an order.</summary>
        public TSelf Items<T>(IEnumerable<T> source, Action<T, LineItemDescriptor> map)
        {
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
            var factor = subtotal == 0 ? 0 : (subtotal - discount) / subtotal;
            var shipping = money.Round(_shipping);

            var bases = new SortedDictionary<decimal, decimal>();
            foreach (var group in lines.GroupBy(l => l.TaxRate))
            {
                bases[group.Key] = group.Sum(l => l.Net) * factor;
            }

            if (shipping != 0)
            {
                bases[_shippingTaxRate] = (bases.TryGetValue(_shippingTaxRate, out var b) ? b : 0) + shipping;
            }

            var taxes = bases.Where(p => p.Key > 0)
                .Select(p => new TaxTotal(p.Key, money.Round(p.Value), money.Round(p.Value * p.Key / 100)))
                .ToList();

            var totalBeforePaid = subtotal - discount + shipping + taxes.Sum(t => t.Amount);
            return new DocumentTotals(lines, subtotal, discount, shipping, taxes, _paid ?? DefaultPaid(totalBeforePaid));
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
}

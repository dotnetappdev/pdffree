using System;
using System.Collections.Generic;

namespace FreePdf.Documents
{
    /// <summary>Describes one line of an invoice, quote, credit note or receipt.</summary>
    public sealed class LineItemDescriptor
    {
        internal string DescriptionValue { get; private set; } = string.Empty;

        internal string? DetailValue { get; private set; }

        internal decimal QuantityValue { get; private set; } = 1;

        internal string? UnitValue { get; private set; }

        internal decimal UnitPriceValue { get; private set; }

        internal decimal? TaxRateValue { get; private set; }

        internal decimal DiscountPercent { get; private set; }

        internal string? UnitCodeValue { get; private set; }

        /// <summary>
        /// The UN/ECE Recommendation 20 unit code for e-invoices, such as <c>HUR</c> (hour) or
        /// <c>KGM</c> (kilogram). Without it the code is guessed from the unit name, or <c>C62</c> (one).
        /// </summary>
        public LineItemDescriptor UnitCode(string code)
        {
            UnitCodeValue = string.IsNullOrWhiteSpace(code) ? throw new ArgumentException("Give a unit code such as HUR.", nameof(code)) : code.Trim().ToUpperInvariant();
            return this;
        }

        /// <summary>What is being charged for.</summary>
        public LineItemDescriptor Description(string description)
        {
            DescriptionValue = description ?? throw new ArgumentNullException(nameof(description));
            return this;
        }

        /// <summary>A second, smaller line under the description, such as a date range or SKU.</summary>
        public LineItemDescriptor Detail(string detail)
        {
            DetailValue = detail;
            return this;
        }

        /// <summary>The quantity (default 1). Negative quantities are allowed for refunds.</summary>
        public LineItemDescriptor Quantity(decimal quantity, string? unit = null)
        {
            QuantityValue = quantity;
            UnitValue = unit;
            return this;
        }

        /// <summary>The price of one unit, before tax.</summary>
        public LineItemDescriptor UnitPrice(decimal price)
        {
            UnitPriceValue = price;
            return this;
        }

        /// <summary>The tax rate in percent, such as 20 for 20% VAT. Defaults to the document's default rate.</summary>
        public LineItemDescriptor TaxRate(decimal percent)
        {
            if (percent < 0 || percent > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(percent), "Tax rates are percentages between 0 and 100.");
            }

            TaxRateValue = percent;
            return this;
        }

        /// <summary>A discount on this line in percent.</summary>
        public LineItemDescriptor Discount(decimal percent)
        {
            if (percent < 0 || percent > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(percent), "Discounts are percentages between 0 and 100.");
            }

            DiscountPercent = percent;
            return this;
        }
    }

    /// <summary>
    /// One line as plain data, for building a document from a list: <c>invoice.Items(lines)</c>.
    /// Only <see cref="Description"/> and <see cref="UnitPrice"/> are needed; the rest have defaults.
    /// </summary>
    /// <example>
    /// <code>
    /// var lines = new List&lt;LineItem&gt;
    /// {
    ///     new LineItem("Website design", 1, 1500m),
    ///     new LineItem("Support", 10, 80m) { Unit = "hrs", Detail = "December" },
    /// };
    /// Invoice.Create("INV-1").Items(lines);
    /// </code>
    /// </example>
    public sealed class LineItem
    {
        /// <summary>An empty line; set the properties.</summary>
        public LineItem()
        {
        }

        /// <summary>A line with a description, a quantity and a unit price.</summary>
        public LineItem(string description, decimal quantity, decimal unitPrice)
        {
            Description = description;
            Quantity = quantity;
            UnitPrice = unitPrice;
        }

        /// <summary>What is being charged for.</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>A second, smaller line under the description, such as a date range or SKU.</summary>
        public string? Detail { get; set; }

        /// <summary>The quantity (default 1). Negative quantities are allowed for refunds.</summary>
        public decimal Quantity { get; set; } = 1;

        /// <summary>The unit, such as "hrs" or "kg".</summary>
        public string? Unit { get; set; }

        /// <summary>The price of one unit, before tax.</summary>
        public decimal UnitPrice { get; set; }

        /// <summary>The tax rate in percent; null uses the document's default rate.</summary>
        public decimal? TaxRate { get; set; }

        /// <summary>A discount on this line in percent.</summary>
        public decimal Discount { get; set; }

        /// <summary>The UN/ECE Recommendation 20 unit code for e-invoices, such as HUR; null guesses it from <see cref="Unit"/>.</summary>
        public string? UnitCode { get; set; }

        /// <summary>The same checks as the fluent <see cref="LineItemDescriptor"/>.</summary>
        internal LineItemDescriptor ToDescriptor()
        {
            var d = new LineItemDescriptor().Description(Description ?? throw new InvalidOperationException("A line item needs a description."))
                .Quantity(Quantity, Unit).UnitPrice(UnitPrice).Discount(Discount);
            if (Detail != null)
            {
                d.Detail(Detail);
            }

            if (TaxRate is decimal rate)
            {
                d.TaxRate(rate);
            }

            if (UnitCode != null)
            {
                d.UnitCode(UnitCode);
            }

            return d;
        }
    }

    /// <summary>A calculated line: its net amount and tax rate.</summary>
    public sealed class LineTotal
    {
        internal LineTotal(string description, decimal quantity, decimal unitPrice, decimal discount, decimal taxRate, decimal net)
        {
            Description = description;
            Quantity = quantity;
            UnitPrice = unitPrice;
            DiscountPercent = discount;
            TaxRate = taxRate;
            Net = net;
        }

        /// <summary>The description.</summary>
        public string Description { get; }

        /// <summary>The quantity.</summary>
        public decimal Quantity { get; }

        /// <summary>The unit price.</summary>
        public decimal UnitPrice { get; }

        /// <summary>The line discount in percent.</summary>
        public decimal DiscountPercent { get; }

        /// <summary>The tax rate in percent.</summary>
        public decimal TaxRate { get; }

        /// <summary>Quantity × unit price less the line discount, rounded to the currency.</summary>
        public decimal Net { get; }
    }

    /// <summary>The tax charged at one rate.</summary>
    public sealed class TaxTotal
    {
        internal TaxTotal(decimal rate, decimal taxableAmount, decimal amount)
        {
            Rate = rate;
            TaxableAmount = taxableAmount;
            Amount = amount;
        }

        /// <summary>The rate in percent.</summary>
        public decimal Rate { get; }

        /// <summary>The amount the rate applies to, after discounts and including shipping taxed at this rate.</summary>
        public decimal TaxableAmount { get; }

        /// <summary>The tax.</summary>
        public decimal Amount { get; }
    }

    /// <summary>
    /// The totals of a document. Each line is rounded to the currency; tax is calculated per rate
    /// on the sum of the lines at that rate (after any document discount) and then rounded.
    /// </summary>
    public sealed class DocumentTotals
    {
        internal DocumentTotals(IReadOnlyList<LineTotal> lines, decimal subtotal, decimal discount, decimal shipping, IReadOnlyList<TaxTotal> taxes, decimal paid)
        {
            Lines = lines;
            Subtotal = subtotal;
            Discount = discount;
            Shipping = shipping;
            Taxes = taxes;
            foreach (var t in taxes)
            {
                Tax += t.Amount;
            }

            Total = subtotal - discount + shipping + Tax;
            Paid = paid;
            BalanceDue = Total - paid;
        }

        /// <summary>The calculated lines, in order.</summary>
        public IReadOnlyList<LineTotal> Lines { get; }

        /// <summary>The sum of the lines' net amounts.</summary>
        public decimal Subtotal { get; }

        /// <summary>The document-level discount.</summary>
        public decimal Discount { get; }

        /// <summary>Shipping, before tax.</summary>
        public decimal Shipping { get; }

        /// <summary>Tax per rate, lowest rate first; rates of 0% are left out.</summary>
        public IReadOnlyList<TaxTotal> Taxes { get; }

        /// <summary>All tax.</summary>
        public decimal Tax { get; }

        /// <summary>Subtotal − discount + shipping + tax.</summary>
        public decimal Total { get; }

        /// <summary>What has been paid already.</summary>
        public decimal Paid { get; }

        /// <summary>Total − paid.</summary>
        public decimal BalanceDue { get; }

        /// <summary>Every rate, 0% included, with its share of lines, discount and shipping.</summary>
        internal IReadOnlyList<RateBreakdown> Breakdown { get; set; } = Array.Empty<RateBreakdown>();
    }

    internal sealed class RateBreakdown
    {
        public RateBreakdown(decimal rate, decimal lines, decimal discount, decimal shipping, decimal basis, decimal tax)
        {
            Rate = rate;
            Lines = lines;
            Discount = discount;
            Shipping = shipping;
            Basis = basis;
            Tax = tax;
        }

        public decimal Rate { get; }

        public decimal Lines { get; }

        public decimal Discount { get; }

        public decimal Shipping { get; }

        public decimal Basis { get; }

        public decimal Tax { get; }
    }
}

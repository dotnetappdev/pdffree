using System;
using System.Collections.Generic;

namespace FreePdf.Documents
{
    /// <summary>A shaded panel of key facts in a letter, such as the charges on a bill or the details of a decision.</summary>
    public sealed class SummaryDescriptor
    {
        internal SummaryDescriptor()
        {
        }

        internal string? TitleValue { get; private set; }

        internal List<(string Label, string Value, bool Total)> Rows { get; } = new List<(string, string, bool)>();

        /// <summary>A heading at the top of the panel.</summary>
        public SummaryDescriptor Title(string title)
        {
            TitleValue = title ?? throw new ArgumentNullException(nameof(title));
            return this;
        }

        /// <summary>A label on the left and its value on the right.</summary>
        public SummaryDescriptor Row(string label, string value)
        {
            Rows.Add((label ?? throw new ArgumentNullException(nameof(label)), value ?? string.Empty, false));
            return this;
        }

        /// <summary>A bold row under a rule, such as the amount to pay.</summary>
        public SummaryDescriptor Total(string label, string value)
        {
            Rows.Add((label ?? throw new ArgumentNullException(nameof(label)), value ?? string.Empty, true));
            return this;
        }
    }

    /// <summary>
    /// A tear-off slip at the end of a letter, under a dashed cut line: the payer returns it with their payment,
    /// or it is scanned at a counter.
    /// </summary>
    public sealed class PaymentSlipDescriptor
    {
        internal PaymentSlipDescriptor()
        {
        }

        internal string? TitleValue { get; private set; }

        internal List<(string Label, string Value, bool Strong)> Lines { get; } = new List<(string, string, bool)>();

        internal string? BarcodeValue { get; private set; }

        internal string? QrValue { get; private set; }

        internal string? QrCaption { get; private set; }

        internal string? InstructionsValue { get; private set; }

        internal string? CutLineText { get; private set; }

        /// <summary>The slip's heading, such as "Payment slip".</summary>
        public PaymentSlipDescriptor Title(string title)
        {
            TitleValue = title ?? throw new ArgumentNullException(nameof(title));
            return this;
        }

        /// <summary>A labelled line, such as the account or reference number.</summary>
        public PaymentSlipDescriptor Line(string label, string value)
        {
            Lines.Add((label ?? throw new ArgumentNullException(nameof(label)), value ?? string.Empty, false));
            return this;
        }

        /// <summary>The amount to pay, printed large.</summary>
        public PaymentSlipDescriptor Amount(string label, string value)
        {
            Lines.Add((label ?? throw new ArgumentNullException(nameof(label)), value ?? string.Empty, true));
            return this;
        }

        /// <summary>A Code 128 barcode under the details, usually the payment reference (printable ASCII only).</summary>
        public PaymentSlipDescriptor Barcode(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                throw new ArgumentException("The barcode text is empty.", nameof(text));
            }

            Layout.Barcodes.Code128.Encode(text);
            BarcodeValue = text;
            return this;
        }

        /// <summary>A QR code on the right, such as a payment link.</summary>
        public PaymentSlipDescriptor QrCode(string text, string? caption = null)
        {
            if (string.IsNullOrEmpty(text))
            {
                throw new ArgumentException("The QR code text is empty.", nameof(text));
            }

            QrValue = text;
            QrCaption = caption;
            return this;
        }

        /// <summary>Small print on the slip, such as other ways to pay.</summary>
        public PaymentSlipDescriptor Instructions(string text)
        {
            InstructionsValue = text;
            return this;
        }

        /// <summary>Replaces the text on the cut line (default <see cref="DocumentLabels.DetachAndReturn"/>).</summary>
        public PaymentSlipDescriptor CutLine(string text)
        {
            CutLineText = text;
            return this;
        }
    }
}

using System;
using System.Collections.Generic;

namespace FreePdf.Documents
{
    /// <summary>A person or organisation: a seller, customer, sender or recipient.</summary>
    public sealed class PartyDescriptor
    {
        internal string? NameValue { get; private set; }

        internal string? ContactValue { get; private set; }

        internal List<string> AddressLines { get; } = new List<string>();

        internal List<(string? Label, string Value)> Details { get; } = new List<(string?, string)>();

        /// <summary>The name of the person or organisation.</summary>
        public PartyDescriptor Name(string name)
        {
            NameValue = name;
            return this;
        }

        /// <summary>A contact person (shown as "Attn: …" under the name).</summary>
        public PartyDescriptor Contact(string contact)
        {
            ContactValue = contact;
            return this;
        }

        /// <summary>Address lines, in the order they should be printed.</summary>
        public PartyDescriptor Address(params string[] lines)
        {
            foreach (var line in lines ?? throw new ArgumentNullException(nameof(lines)))
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    AddressLines.Add(line);
                }
            }

            return this;
        }

        /// <summary>An email address.</summary>
        public PartyDescriptor Email(string email) => Detail(null, email);

        /// <summary>A phone number.</summary>
        public PartyDescriptor Phone(string phone) => Detail(null, phone);

        /// <summary>A website.</summary>
        public PartyDescriptor Website(string website) => Detail(null, website);

        /// <summary>A tax or VAT number, shown with <paramref name="label"/> (default "VAT no.").</summary>
        public PartyDescriptor TaxId(string taxId, string label = "VAT no.") => Detail(label, taxId);

        /// <summary>A company registration number, shown with <paramref name="label"/>.</summary>
        public PartyDescriptor RegistrationNumber(string number, string label = "Company no.") => Detail(label, number);

        /// <summary>Any other labelled line, such as a customer number.</summary>
        public PartyDescriptor Detail(string? label, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                Details.Add((label, value));
            }

            return this;
        }

        internal IEnumerable<string> Lines(bool includeName = true)
        {
            if (includeName && !string.IsNullOrEmpty(NameValue))
            {
                yield return NameValue!;
            }

            if (!string.IsNullOrEmpty(ContactValue))
            {
                yield return ContactValue!;
            }

            foreach (var line in AddressLines)
            {
                yield return line;
            }
        }

        internal static PartyDescriptor Build(Action<PartyDescriptor> build)
        {
            var party = new PartyDescriptor();
            (build ?? throw new ArgumentNullException(nameof(build)))(party);
            return party;
        }
    }
}

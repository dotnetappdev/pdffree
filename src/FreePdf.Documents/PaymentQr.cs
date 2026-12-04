using System;
using System.Globalization;
using System.Text;

namespace FreePdf.Documents
{
    /// <summary>Builds the text of payment QR codes that banking apps understand.</summary>
    public static class PaymentQr
    {
        /// <summary>
        /// An EPC QR code payload (EPC069-12, also called GiroCode): a SEPA credit transfer in euros
        /// that banking apps in the euro area pre-fill when scanned.
        /// </summary>
        /// <param name="beneficiary">The account holder's name, at most 70 characters.</param>
        /// <param name="iban">The IBAN; spaces are allowed. Its check digits are verified.</param>
        /// <param name="amount">The amount in euros, 0.01 to 999,999,999.99, or null to let the payer enter it.</param>
        /// <param name="remittance">
        /// The payment reference, at most 140 characters. An ISO 11649 creditor reference (RF…) is
        /// sent as a structured reference; anything else as free text.
        /// </param>
        /// <param name="bic">The BIC. Optional within the EEA.</param>
        /// <exception cref="ArgumentException">A value is missing, too long or not valid.</exception>
        public static string Epc(string beneficiary, string iban, decimal? amount = null, string? remittance = null, string? bic = null)
        {
            if (string.IsNullOrWhiteSpace(beneficiary) || beneficiary.Trim().Length > 70)
            {
                throw new ArgumentException("The beneficiary name must be 1 to 70 characters.", nameof(beneficiary));
            }

            var cleanIban = Compact(iban);
            if (!IsValidIban(cleanIban))
            {
                throw new ArgumentException($"'{iban}' is not a valid IBAN.", nameof(iban));
            }

            var cleanBic = bic == null ? string.Empty : Compact(bic);
            if (cleanBic.Length != 0 && cleanBic.Length != 8 && cleanBic.Length != 11)
            {
                throw new ArgumentException("A BIC has 8 or 11 characters.", nameof(bic));
            }

            if (amount is decimal a && (a < 0.01m || a > 999999999.99m || decimal.Round(a, 2) != a))
            {
                throw new ArgumentException("The amount must be 0.01 to 999,999,999.99 euros with at most two decimals.", nameof(amount));
            }

            remittance = remittance?.Trim();
            string structured = string.Empty, text = string.Empty;
            if (!string.IsNullOrEmpty(remittance))
            {
                var compact = Compact(remittance!);
                if (compact.StartsWith("RF", StringComparison.Ordinal) && compact.Length <= 25 && Mod97(compact.Substring(4) + compact.Substring(0, 4)) == 1)
                {
                    structured = compact;
                }
                else if (remittance!.Length <= 140)
                {
                    text = remittance;
                }
                else
                {
                    throw new ArgumentException("The remittance text can be at most 140 characters.", nameof(remittance));
                }
            }

            var sb = new StringBuilder();
            sb.Append("BCD\n002\n1\nSCT\n")
                .Append(cleanBic).Append('\n')
                .Append(beneficiary.Trim()).Append('\n')
                .Append(cleanIban).Append('\n')
                .Append(amount is decimal value ? "EUR" + value.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty).Append('\n')
                .Append('\n') // purpose code
                .Append(structured).Append('\n')
                .Append(text);
            return sb.ToString().TrimEnd('\n');
        }

        /// <summary>Whether an IBAN's country code, length and check digits are plausible (ISO 13616, mod 97).</summary>
        /// <param name="iban">The IBAN, with or without spaces.</param>
        public static bool IsValidIban(string iban)
        {
            if (iban == null)
            {
                return false;
            }

            var s = Compact(iban);
            if (s.Length < 15 || s.Length > 34 || !char.IsLetter(s[0]) || !char.IsLetter(s[1]) || !char.IsDigit(s[2]) || !char.IsDigit(s[3]))
            {
                return false;
            }

            return Mod97(s.Substring(4) + s.Substring(0, 4)) == 1;
        }

        private static string Compact(string s) => s.Replace(" ", string.Empty).ToUpperInvariant();

        private static int Mod97(string s)
        {
            var rem = 0;
            foreach (var c in s)
            {
                int v;
                if (c >= '0' && c <= '9')
                {
                    v = c - '0';
                    rem = (rem * 10 + v) % 97;
                }
                else if (c >= 'A' && c <= 'Z')
                {
                    v = c - 'A' + 10;
                    rem = (rem * 100 + v) % 97;
                }
                else
                {
                    return -1;
                }
            }

            return rem;
        }
    }
}

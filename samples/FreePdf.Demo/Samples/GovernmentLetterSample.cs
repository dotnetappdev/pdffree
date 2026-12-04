using FreePdf.Documents;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

public enum GovernmentTemplate
{
    CouncilTaxBill,
    TaxAssessment,
    BenefitDecision,
    LicenceFeeNotice,
}

public sealed class GovernmentLetterOptions
{
    public GovernmentTemplate Template { get; set; } = GovernmentTemplate.CouncilTaxBill;
    public string Recipient { get; set; } = "Ms Dana Whitfield";
    public string Reference { get; set; } = "40091827";
    public bool Marking { get; set; }
    public bool PaymentSlip { get; set; } = true;
}

// All organisations, people and addresses in these letters are made up.
public static class GovernmentLetterSample
{
    public static byte[] Build(GovernmentLetterOptions o) => o.Template switch
    {
        GovernmentTemplate.TaxAssessment => TaxAssessment(o),
        GovernmentTemplate.BenefitDecision => BenefitDecision(o),
        GovernmentTemplate.LicenceFeeNotice => LicenceFeeNotice(o),
        _ => CouncilTaxBill(o),
    };

    // A council tax bill: the charge, the instalments and a payment slip with a barcode.
    private static byte[] CouncilTaxBill(GovernmentLetterOptions o)
    {
        var letter = Letter.Create()
            .From(s => s.Name("Kingsbridge Borough Council").Address("Revenues Service, Civic Centre", "Kingsbridge KB1 2AA")
                .Phone("0300 123 4567").Website("kingsbridge.example/counciltax"))
            .To(r => r.Name(o.Recipient).Address("Flat 3, 17 Orchard Lane", "Kingsbridge KB4 7QT"))
            .Date(new DateTime(2027, 3, 8)).Culture("en-GB")
            .Reference("Account number", o.Reference)
            .Reference("Property reference", "KB-004-117-0003")
            .Theme(t => t.Accent("#0B5F55"))
            .Subject("Council Tax bill for 1 April 2027 to 31 March 2028")
            .Summary(s => s
                .Title("Your Council Tax")
                .Row("Valuation band", "D")
                .Row("Kingsbridge Borough Council", "£1,722.48")
                .Row("Police and Crime Commissioner", "£286.20")
                .Row("Fire and Rescue Authority", "£139.92")
                .Row("Single person discount (25%)", "−£537.15")
                .Total("Total charge for the year", "£1,611.45"))
            .Heading("When to pay")
            .Paragraph("You have chosen to pay in 10 monthly instalments by Direct Debit. We will take these amounts from your bank account:")
            .Body(c => c.Table(table =>
            {
                table.ColumnsDefinition(cols => cols.RelativeColumn().RelativeColumn().RelativeColumn().RelativeColumn());
                var months = new[] { "1 Apr", "1 May", "1 Jun", "1 Jul", "1 Aug", "1 Sep", "1 Oct", "1 Nov", "1 Dec", "1 Jan" };
                for (var i = 0; i < months.Length; i += 2)
                {
                    for (var j = i; j < i + 2; j++)
                    {
                        table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).Text(months[j]);
                        table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).PaddingRight(18).Text(j == 0 ? "£161.25" : "£161.13").AlignRight();
                    }
                }
            }))
            .Callout("Has anything changed?", "Tell us within 21 days if you move, if someone moves in or out, or if you think your band is wrong. You may have to pay a penalty if you don't.")
            .Heading("Help with paying")
            .Bullets(
                "If you are on a low income you may get Council Tax Support. Apply at kingsbridge.example/support.",
                "Students, carers and people with a severe mental impairment may not have to pay.",
                "If you are struggling to pay, call us before you miss a payment and we will agree a plan.")
            .Closing("Yours faithfully,")
            .Signatory("Head of Revenues and Benefits")
            .Footer("Kingsbridge Borough Council · Civic Centre, Kingsbridge KB1 2AA · This is a fictional council for the FreePdf demo.")
            .PageNumbers();

        if (o.Marking)
        {
            letter.Marking("OFFICIAL");
        }

        if (o.PaymentSlip)
        {
            letter.PaymentSlip(p => p
                .Title("Council Tax payment slip")
                .Line("Account number", o.Reference)
                .Line("First instalment", "1 April 2027")
                .Amount("Amount", "£161.25")
                .Barcode(BarcodeText(o.Reference))
                .QrCode("https://pay.kingsbridge.example/ct/" + Uri.EscapeDataString(o.Reference), "Pay online")
                .Instructions("Pay at any Post Office or PayPoint with this slip, by phone on 0300 123 4567, or online."));
        }

        return letter.GeneratePdf();
    }

    // A US-style notice of assessment on Letter paper: the balance due, the deadline and appeal rights.
    private static byte[] TaxAssessment(GovernmentLetterOptions o)
    {
        var letter = Letter.Create()
            .From(s => s.Name("Westmark Department of Revenue").Address("Individual Income Tax Division", "PO Box 4100", "Port Ellis, WM 50120")
                .Phone("(555) 010-4100").Website("revenue.westmark.example"))
            .To(r => r.Name(o.Recipient.ToUpperInvariant()).Address("2207 CEDAR HOLLOW RD", "LAKEVIEW WM 50433-1187"))
            .Date(new DateTime(2027, 6, 14)).Culture("en-US")
            .Reference("Notice number", "NA-2027-" + o.Reference)
            .Reference("Tax year", "2026")
            .Reference("Taxpayer ID", "XXX-XX-4417")
            .Theme(t => t.Accent("#1D3F73").PageSize(PageSize.Letter))
            .Subject("Notice of assessment: amount due $1,284.37")
            .Salutation("Dear Taxpayer,")
            .Heading("Why we are writing")
            .Paragraph("We reviewed your 2026 Westmark individual income tax return and changed it. The wage and withholding information your employer sent us does not match the amounts on your return, so you owe additional tax.")
            .Summary(s => s
                .Title("How we calculated the amount due")
                .Row("Tax on your return", "$3,912.00")
                .Row("Corrected tax", "$5,064.00")
                .Row("Additional tax", "$1,152.00")
                .Row("Interest to July 14, 2027", "$74.77")
                .Row("Late-payment penalty", "$57.60")
                .Total("Amount due", "$1,284.37"))
            .Callout("Pay by July 14, 2027", "If you pay the full amount by this date, no further interest or penalties will be added.", "#B42318")
            .Heading("What you need to do")
            .Bullets(
                "If you agree, pay the amount due online, or mail a check with the payment voucher below.",
                "If you can't pay in full, you can request a payment plan online or by phone.",
                "Keep this notice for your records.")
            .Heading("If you disagree")
            .Paragraph("You have the right to appeal. Send a written protest within 60 days of the date of this notice, with copies of any documents that support your position. If we don't hear from you, this assessment becomes final.")
            .Closing("Sincerely,")
            .Signatory("Individual Income Tax Division")
            .Footer("Westmark is a fictional state for the FreePdf demo.")
            .PageNumbers();

        if (o.Marking)
        {
            letter.Marking("CONFIDENTIAL TAX INFORMATION", "#B42318");
        }

        if (o.PaymentSlip)
        {
            letter.PaymentSlip(p => p
                .Title("Payment voucher")
                .CutLine("Detach and mail with your payment")
                .Line("Notice number", "NA-2027-" + o.Reference)
                .Line("Due date", "July 14, 2027")
                .Amount("Amount due", "$1,284.37")
                .Barcode(BarcodeText("NA2027" + o.Reference))
                .QrCode("https://revenue.westmark.example/pay?notice=" + Uri.EscapeDataString(o.Reference), "Pay online")
                .Instructions("Make your check payable to Westmark Department of Revenue. Write your notice number on it. Do not send cash."));
        }

        return letter.GeneratePdf();
    }

    // A decision letter with a protective marking, the award and the right to ask for the decision to be looked at again.
    private static byte[] BenefitDecision(GovernmentLetterOptions o)
    {
        var letter = Letter.Create()
            .From(s => s.Name("Department for Community Support").Address("Housing Support Centre", "Riverside House, Mill Street", "Norbridge NB2 9XX")
                .Phone("0800 555 0199").Website("communitysupport.example"))
            .To(r => r.Name(o.Recipient).Address("17 Orchard Lane", "Kingsbridge KB4 7QT"))
            .Date(new DateTime(2027, 2, 22)).Culture("en-GB")
            .Reference("Our reference", "HS/" + o.Reference)
            .Reference("Claim date", "3 February 2027")
            .Theme(t => t.Accent("#4C2A85"))
            .Subject("Decision on your claim for Housing Support")
            .Salutation("Dear " + o.Recipient + ",")
            .Paragraph("We have looked at your claim for Housing Support and decided that you can get it from 3 February 2027.")
            .Summary(s => s
                .Title("What you will get")
                .Row("Weekly rent we can help with", "£212.50")
                .Row("Minus: amount from your income", "−£46.80")
                .Total("Housing Support each week", "£165.70"))
            .Paragraph("We will pay this into your bank account every 4 weeks, starting on 10 March 2027. The first payment of £662.80 includes the weeks back to your claim date.")
            .Heading("Changes you must tell us about")
            .Bullets(
                "your income or working hours go up or down",
                "someone moves into or out of your home",
                "your rent changes or you move house",
                "your savings go above £6,000")
            .Paragraph("If you don't tell us about a change straight away, you may be paid too much and have to pay it back.")
            .Callout("If you think this decision is wrong",
                "You can ask us to look at it again. You must ask within one month of the date of this letter. Call us on 0800 555 0199 or write to the address above, and tell us why you think the decision is wrong.")
            .Closing("Yours sincerely,")
            .Signatory("Decision Maker", "Housing Support Centre")
            .Enclosures("Breakdown of your award")
            .Footer("The Department for Community Support is fictional, made up for the FreePdf demo.")
            .PageNumbers();

        if (o.Marking)
        {
            letter.Marking("OFFICIAL-SENSITIVE");
        }

        return letter.GeneratePdf();
    }

    // A licence fee notice from an Irish council in the window-envelope layout (DIN 5008 form B, which fits a DL
    // window envelope), with appeal rights and a SEPA payment QR code that banking apps can scan.
    private static byte[] LicenceFeeNotice(GovernmentLetterOptions o)
    {
        var letter = Letter.Create()
            .Layout(LetterLayout.Din5008B)
            .Culture("en-IE")
            .From(s => s.Name("Fenmore County Council").Address("Roads and Transportation", "County Hall", "Fenmore F45 KX20")
                .Phone("021 496 0320").Email("roads@fenmore.example"))
            .To(r => r.Name(o.Recipient).Address("12 Linden Terrace", "Fenmore F45 TR61"))
            .Date(new DateTime(2027, 4, 19))
            .Reference("Our reference", "RL-" + o.Reference)
            .Reference("Contact", "Ms Clare Keane")
            .Theme(t => t.Accent("#8A1C1C"))
            .Subject("Notice of fees: scaffolding licence for 12 Linden Terrace")
            .Salutation("Dear Sir or Madam,")
            .Paragraph("You were granted a licence to place scaffolding on the public footpath outside 12 Linden Terrace from 1 to 30 April 2027. Under the council's Roads Licensing Bye-Laws, the following fees are now due:")
            .Summary(s => s
                .Title("Fees due")
                .Row("Use of the footpath, 18 m² × 30 days × €0.50", "€270.00")
                .Row("Administration fee", "€35.00")
                .Total("To pay", "€305.00"))
            .Paragraph("Please pay by 19 May 2027, quoting your reference, to the council's account shown below.")
            .Heading("Your right to appeal")
            .Paragraph("If you think these fees are wrong, you can appeal in writing within one month of the date of this notice to Fenmore County Council, County Hall, Fenmore F45 KX20.")
            .Callout("Please note", "Making an appeal does not pause the fees. Please pay by the due date; we will refund you if your appeal succeeds.")
            .Closing("Yours faithfully,")
            .Signatory("Clare Keane", "Roads Licensing Officer")
            .Footer("Fenmore County Council · IBAN IE64 IRCE 9205 0112 3456 78 · BIC IRCEIE2D · A fictional council for the FreePdf demo")
            .PageNumbers();

        if (o.Marking)
        {
            letter.Marking("OFFICIAL");
        }

        if (o.PaymentSlip)
        {
            letter.PaymentSlip(p => p
                .Title("Bank transfer")
                .CutLine("Payment details for your bank transfer")
                .Line("Pay to", "Fenmore County Council")
                .Line("IBAN", "IE64 IRCE 9205 0112 3456 78")
                .Line("Reference", "RL-" + o.Reference)
                .Amount("Amount", "€305.00")
                .QrCode(PaymentQr.Epc("Fenmore County Council", "IE64IRCE92050112345678", 305.00m, "RL-" + o.Reference, "IRCEIE2D"), "Scan with your banking app"));
        }

        return letter.GeneratePdf();
    }

    // Code 128 takes printable ASCII only, so anything else typed into the reference box is left out of the barcode.
    private static string BarcodeText(string reference)
    {
        var text = new string(reference.Where(ch => ch >= 32 && ch <= 126).ToArray());
        return text.Length > 0 ? text : "0";
    }
}

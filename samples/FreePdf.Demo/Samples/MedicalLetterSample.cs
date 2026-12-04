using FreePdf.Documents;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

public enum MedicalTemplate
{
    ClinicLetter,
    DischargeSummary,
    Referral,
    Appointment,
    TestResults,
}

public sealed class MedicalLetterOptions
{
    public MedicalTemplate Template { get; set; } = MedicalTemplate.ClinicLetter;
    public string Patient { get; set; } = "Mrs Eleanor Hughes";
    public string HospitalNumber { get; set; } = "RGH 0457 2291";
    public bool Confidential { get; set; } = true;
    public bool CopyToPatient { get; set; } = true;
    public bool LargePrint { get; set; }
}

// Medical letters built with Letter.Create(): a clinic letter, a discharge summary, a referral, an appointment letter
// with a reply slip and a results letter with a chart drawn on a canvas. The hospital, practice, clinicians and patient
// are all made up, and the clinical content is illustrative only: it is not medical advice.
public static class MedicalLetterSample
{
    private const string Hospital = "Riverside General Hospital";
    private const string Practice = "Northgate Medical Practice";
    private const string Accent = "#005F83";
    private const string Fictional = "A fictional hospital and patient for the FreePdf demo. Not medical advice.";

    public static byte[] Build(MedicalLetterOptions o)
    {
        var letter = o.Template switch
        {
            MedicalTemplate.DischargeSummary => DischargeSummary(o),
            MedicalTemplate.Referral => Referral(o),
            MedicalTemplate.Appointment => Appointment(o),
            MedicalTemplate.TestResults => TestResults(o),
            _ => ClinicLetter(o),
        };

        if (o.Confidential)
        {
            letter.Marking("CONFIDENTIAL: PATIENT INFORMATION", "#B42318");
        }

        return letter.GeneratePdf();
    }

    private static Letter Start(MedicalLetterOptions o, string accent) => Letter.Create()
        .Culture("en-GB")
        .Theme(t =>
        {
            t.Accent(accent);
            if (o.LargePrint)
            {
                t.Font(FontManager.Sans, 14); // large print, for patients who ask for it
            }
        })
        .PageNumbers();

    private static void HospitalSender(PartyDescriptor s, string department) => s
        .Name(Hospital).Address(department, "Riverside Road", "Ashford Vale AV2 9RG")
        .Phone("01632 960 400").Website("riverside-hospital.example");

    // A consultant's letter to the GP after an outpatient appointment, copied to the patient.
    private static Letter ClinicLetter(MedicalLetterOptions o)
    {
        var letter = Start(o, Accent)
            .From(s => HospitalSender(s, "Diabetes and Endocrinology Outpatients"))
            .To(r => r.Name("Dr Priya Raman").Address(Practice, "14 Northgate Street", "Ashford Vale AV1 3NP"))
            .Date(new DateTime(2026, 11, 18))
            .Reference("Hospital no.", o.HospitalNumber)
            .Reference("Clinic date", "16 November 2026")
            .Subject($"Re: {o.Patient}, born 3 May 1961")
            .Salutation("Dear Dr Raman,")
            .Summary(s => s
                .Title("Seen today")
                .Row("HbA1c", "58 mmol/mol (target 53 or below)")
                .Row("Blood pressure", "142/86 mmHg")
                .Row("eGFR", "52 mL/min/1.73m²")
                .Row("Allergies", "Penicillin (rash)"))
            .Heading("Diagnoses")
            .Bullets("Type 2 diabetes, diagnosed 2014", "Hypertension", "Chronic kidney disease, stage 3a")
            .Heading("Medication changes")
            .Body(c => MedicationTable(c,
                ("Empagliflozin", "10 mg once a day", "Started"),
                ("Metformin", "1 g twice a day", "Unchanged"),
                ("Gliclazide", "80 mg twice a day", "Reduced from 160 mg"),
                ("Ramipril", "5 mg once a day", "Increased from 2.5 mg")))
            .Heading("History and examination")
            .Paragraph($"I saw {o.Patient} in the diabetes clinic today. Her HbA1c has improved from 64 to 58 mmol/mol since we last met, but she has had two hypoglycaemic episodes in the early evening, both after missed lunches. She has no chest pain, breathlessness or ankle swelling. Her feet are in good condition, with normal sensation to monofilament and palpable pulses.")
            .Paragraph("Given her kidney function and the hypos, I have started empagliflozin, which should also help protect her kidneys, and reduced her gliclazide. I have increased her ramipril as her blood pressure is above target.")
            .Heading("Plan")
            .Bullets(
                "Please check her urea and electrolytes in two weeks, after the ramipril increase.",
                "She knows to stop empagliflozin if she becomes unwell and cannot eat or drink, and to restart when well (sick day rules).",
                "Retinal screening is due in January; she has been sent an invitation.",
                "Review in this clinic in 4 months with HbA1c, lipids and urine albumin-to-creatinine ratio.")
            .Closing("Yours sincerely,")
            .Signatory("Dr Marcus Bell", "Consultant in Diabetes and Endocrinology · GMC 7001234")
            .Footer($"{Hospital} · Riverside Road, Ashford Vale AV2 9RG · {Fictional}");

        if (o.CopyToPatient)
        {
            letter.CarbonCopy($"{o.Patient} (patient), 22 Willow Close, Ashford Vale AV3 4LT");
        }

        return letter;
    }

    // A discharge summary sent to the GP the day the patient goes home.
    private static Letter DischargeSummary(MedicalLetterOptions o)
    {
        var letter = Start(o, "#7A1F5C")
            .From(s => HospitalSender(s, "Ward 7B, Respiratory Medicine"))
            .To(r => r.Name("Dr Priya Raman").Address(Practice, "14 Northgate Street", "Ashford Vale AV1 3NP"))
            .Date(new DateTime(2026, 11, 21))
            .Reference("Hospital no.", o.HospitalNumber)
            .Reference("Ward", "7B Respiratory")
            .Subject($"Discharge summary: {o.Patient}, born 3 May 1961")
            .Summary(s => s
                .Title("Admission")
                .Row("Admitted", "15 November 2026, via A&E")
                .Row("Discharged", "21 November 2026, to her home")
                .Row("Length of stay", "6 days")
                .Row("Consultant", "Dr Hannah Okafor, Respiratory"))
            .Heading("Diagnosis")
            .Paragraph("Community-acquired pneumonia, right lower lobe (CURB-65 score 2). Other problems: type 2 diabetes, hypertension and chronic kidney disease stage 3a.")
            .Heading("What happened in hospital")
            .Paragraph($"{o.Patient} came in with three days of fever, a productive cough and breathlessness. A chest X-ray showed right lower lobe consolidation. Because of her penicillin allergy she was treated with intravenous clarithromycin and then oral doxycycline. Her oxygen requirement settled by day 3, and her blood glucose, which was high while she was unwell, is back to her usual range.")
            .Heading("Medicines on discharge")
            .Body(c => MedicationTable(c,
                ("Doxycycline", "100 mg once a day", "New: 3 more days, then stop"),
                ("Empagliflozin", "10 mg once a day", "Paused in hospital, restarted"),
                ("Metformin", "1 g twice a day", "Unchanged"),
                ("Gliclazide", "80 mg twice a day", "Unchanged"),
                ("Ramipril", "5 mg once a day", "Unchanged")))
            .Heading("Actions for the GP")
            .Bullets(
                "Repeat chest X-ray in 6 weeks to make sure the consolidation has cleared.",
                "Check urea and electrolytes within 1 week: her creatinine rose slightly during the admission.",
                "Please offer pneumococcal and seasonal flu vaccines if she has not had them.")
            .Callout("Advice given to the patient",
                "Come back or call 999 if you become more breathless, have chest pain, cough up blood, or feel confused or very drowsy. Tiredness and a cough can last for several weeks after pneumonia.",
                "#B42318")
            .Closing("With best wishes,")
            .Signatory("Dr Tom Ashworth", "Foundation Year 2 Doctor, for Dr Hannah Okafor")
            .Enclosures("Chest X-ray report, 15 November 2026", "Blood results during the admission")
            .Footer($"{Hospital} · Ward 7B · {Fictional}");

        if (o.CopyToPatient)
        {
            letter.CarbonCopy($"{o.Patient} (patient)");
        }

        return letter;
    }

    // A GP's urgent referral to a hospital clinic.
    private static Letter Referral(MedicalLetterOptions o)
    {
        var letter = Start(o, "#0F6B3A")
            .From(s => s.Name(Practice).Address("14 Northgate Street", "Ashford Vale AV1 3NP")
                .Phone("01632 960 118").Website("northgate-practice.example"))
            .To(r => r.Name("Rapid Access Chest Pain Clinic").Address("Cardiology Department", Hospital, "Riverside Road", "Ashford Vale AV2 9RG"))
            .Date(new DateTime(2026, 11, 9))
            .Reference("Practice ref.", "NMP/REF/26/3381")
            .Reference("Hospital no.", o.HospitalNumber)
            .Subject($"Urgent referral: {o.Patient}, born 3 May 1961")
            .Callout("Urgent: please see within 2 weeks",
                "New exertional chest pain with diabetes and kidney disease. ECG today (enclosed): no acute changes.",
                "#B42318")
            .Salutation("Dear Colleague,")
            .Paragraph($"Thank you for seeing {o.Patient}, a 65-year-old retired teacher, with three weeks of central chest tightness on walking uphill. It comes on after about 200 metres, spreads to her left arm and eases after 2 to 3 minutes of rest. She has had no pain at rest and has not fainted.")
            .Heading("Findings today")
            .Body(c => c.Table(table =>
            {
                table.ColumnsDefinition(cols => cols.RelativeColumn().RelativeColumn().RelativeColumn().RelativeColumn());
                foreach (var (label, value) in new[]
                {
                    ("Blood pressure", "148/88 mmHg"), ("Pulse", "78, regular"), ("Oxygen saturation", "97% on air"), ("BMI", "31.4"),
                    ("ECG", "Sinus rhythm"), ("Cholesterol", "5.9 mmol/L"),
                })
                {
                    table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).Text(label).FontColor("#6B7280");
                    table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).PaddingRight(10).Text(value);
                }
            }))
            .Heading("Background")
            .Bullets(
                "Type 2 diabetes since 2014, on metformin, gliclazide and empagliflozin.",
                "Hypertension and chronic kidney disease stage 3a (eGFR 52).",
                "Ex-smoker, 20 pack-years, stopped 2009. Father had a heart attack at 58.",
                "Allergy: penicillin (rash).")
            .Heading("What I have done")
            .Paragraph("I have started aspirin 75 mg, atorvastatin 40 mg and a glyceryl trinitrate spray, and explained when to call 999. She can attend at short notice.")
            .Closing("Yours sincerely,")
            .Signatory("Dr Priya Raman", "General Practitioner · GMC 7105588")
            .Footer($"{Practice} · 14 Northgate Street, Ashford Vale AV1 3NP · {Fictional}");

        if (o.CopyToPatient)
        {
            letter.CarbonCopy($"{o.Patient} (patient)");
        }

        return letter;
    }

    // An appointment letter to the patient, with a reply slip to return.
    private static Letter Appointment(MedicalLetterOptions o) => Start(o, Accent)
        .From(s => HospitalSender(s, "Outpatient Appointments Centre"))
        .To(r => r.Name(o.Patient).Address("22 Willow Close", "Ashford Vale AV3 4LT"))
        .Date(new DateTime(2026, 11, 12))
        .Reference("Hospital no.", o.HospitalNumber)
        .Reference("Booking ref.", "APT-883 412")
        .Subject("Your appointment at the Rapid Access Chest Pain Clinic")
        .Salutation($"Dear {o.Patient},")
        .Paragraph("Your GP has asked us to see you in the Rapid Access Chest Pain Clinic. We have booked this appointment for you:")
        .Summary(s => s
            .Title("Your appointment")
            .Row("Date", "Tuesday 24 November 2026")
            .Row("Time", "9:40am. Please arrive 15 minutes early")
            .Row("Clinic", "Cardiology Outpatients, Clinic C")
            .Row("Where", "Main entrance, then follow the yellow signs to Level 2")
            .Row("You will see", "Dr Samuel Adeyemi, Consultant Cardiologist")
            .Total("How long", "Up to 3 hours"))
        .Heading("Before your appointment")
        .Bullets(
            "Wear comfortable clothes and flat shoes: you may be asked to walk on a treadmill.",
            "Take your usual medicines, and bring them or a list of them with you.",
            "Do not have caffeine (tea, coffee, cola, chocolate) for 12 hours before.",
            "Bring your glyceryl trinitrate spray if you have one.")
        .Callout("If you get chest pain before your appointment",
            "If the pain lasts more than 15 minutes, comes on at rest, or does not go after using your spray twice, call 999.",
            "#B42318")
        .Heading("If you can't come")
        .Paragraph("Please let us know as soon as you can, so we can offer your appointment to someone else and book you a new one. Call 01632 960 455 (Monday to Friday, 8am to 6pm) or scan the code on the slip below. If you need an interpreter, transport or help getting around the hospital, please tell us when you call.")
        .Closing("Yours sincerely,")
        .Signatory("Outpatient Appointments Centre")
        .Footer($"{Hospital} · Riverside Road, Ashford Vale AV2 9RG · {Fictional}")
        .PaymentSlip(p => p
            .Title("Appointment reply slip")
            .CutLine("Cut here and return in the envelope provided")
            .Line("Hospital no.", o.HospitalNumber)
            .Line("Appointment", "Tue 24 Nov 2026, 9:40am, Clinic C")
            .Line("Reply (tick one)", "[   ] I will attend      [   ] I need a new appointment")
            .Barcode(o.HospitalNumber.Replace(" ", ""))
            .QrCode("https://riverside-hospital.example/appointments/APT-883412", "Manage online")
            .Instructions("Tick one box and return this slip, or call 01632 960 455."));

    // A results letter to the patient, in plain English, with a trend chart drawn on a canvas.
    private static Letter TestResults(MedicalLetterOptions o)
    {
        var history = new[] { ("Jun 25", 68.0), ("Oct 25", 64.0), ("Feb 26", 61.0), ("Jun 26", 58.0), ("Nov 26", 52.0) };

        var letter = Start(o, Accent)
            .From(s => s.Name(Practice).Address("14 Northgate Street", "Ashford Vale AV1 3NP")
                .Phone("01632 960 118").Website("northgate-practice.example"))
            .To(r => r.Name(o.Patient).Address("22 Willow Close", "Ashford Vale AV3 4LT"))
            .Date(new DateTime(2026, 12, 2))
            .Reference("Hospital no.", o.HospitalNumber)
            .Subject("Your blood test results")
            .Salutation($"Dear {o.Patient},")
            .Paragraph("Here are the results of the blood tests you had on 26 November for your diabetes review. Most are in the normal range, and your diabetes control has improved again. There is one result we would like to recheck.")
            .Body(c => c.Table(table =>
            {
                table.ColumnsDefinition(cols => cols.RelativeColumn(2.2).RelativeColumn().RelativeColumn(1.3).RelativeColumn(1.2));
                table.Header(h =>
                {
                    foreach (var title in new[] { "Test", "Result", "Normal range", "" })
                    {
                        h.Cell().BorderBottom(1.2, Accent).PaddingVertical(4).Text(title).Bold();
                    }
                });
                foreach (var (test, result, range, flag) in new[]
                {
                    ("HbA1c (average blood sugar)", "52 mmol/mol", "53 or below for you", "On target"),
                    ("Kidney function (eGFR)", "49", "Above 60", "Recheck"),
                    ("Potassium", "4.6 mmol/L", "3.5 to 5.3", "Normal"),
                    ("Total cholesterol", "4.1 mmol/L", "Below 5.0", "Normal"),
                    ("Haemoglobin", "128 g/L", "115 to 165", "Normal"),
                    ("Liver function (ALT)", "24 U/L", "Below 33", "Normal"),
                })
                {
                    var colour = flag switch { "Recheck" => "#B45309", "On target" => "#15803D", _ => "#374151" };
                    table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).Text(test);
                    table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).Text(result).Bold();
                    table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).Text(range).FontColor("#6B7280");
                    table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).Text(flag).Bold().FontColor(colour);
                }
            }))
            .Heading("Your HbA1c over time")
            .Body(c => c.Canvas(o.LargePrint ? 130 : 85, cv => TrendChart(cv, history, target: 53)))
            .Bullets(
                "Your HbA1c is now 52, within your target. Well done: keep going with your current medicines.",
                "Your kidney function has dipped a little (52 to 49). This is often temporary after an illness, but we would like to check it again.")
            .Callout("What you need to do",
                "Please book a blood test for early January: call 01632 960 118 or book online. You do not need to fast. Any questions? Book a call with the practice nurse.",
                Accent)
            .Closing("Yours sincerely,")
            .Signatory("Dr Priya Raman", "General Practitioner")
            .Footer($"{Practice} · 14 Northgate Street, Ashford Vale AV1 3NP · {Fictional}");

        return letter;
    }

    // Medicines as a table, with the change in colour: new and increased in green, reduced or paused in amber.
    private static void MedicationTable(IContainer container, params (string Drug, string Dose, string Change)[] rows) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(cols => cols.RelativeColumn(1.2).RelativeColumn(1.4).RelativeColumn(1.6));
            table.Header(h =>
            {
                foreach (var title in new[] { "Medicine", "Dose", "Change" })
                {
                    h.Cell().BorderBottom(1.2, "#374151").PaddingVertical(4).Text(title).Bold();
                }
            });
            foreach (var (drug, dose, change) in rows)
            {
                var colour = change.StartsWith("Unchanged", StringComparison.Ordinal) ? "#6B7280"
                    : change.StartsWith("Reduced", StringComparison.Ordinal) || change.StartsWith("Paused", StringComparison.Ordinal) ? "#B45309"
                    : "#15803D";
                table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).Text(drug).Bold();
                table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).Text(dose);
                table.Cell().BorderBottom(0.5, "#D1D5DB").PaddingVertical(3).Text(change).FontColor(colour);
            }
        });

    // A line chart of results with the target range shaded in green.
    private static void TrendChart(CanvasDescriptor c, (string Label, double Value)[] points, double target)
    {
        const double left = 30, right = 10, top = 8, bottom = 18, min = 40, max = 75;
        double plotW = c.Width - left - right, plotH = c.Height - top - bottom;
        double X(int i) => left + plotW * i / (points.Length - 1);
        double Y(double v) => top + plotH * (max - v) / (max - min);

        // The target range, the axis labels and grid lines.
        c.Rectangle(left, Y(target), plotW, Y(min) - Y(target)).Fill("#DCFCE7");
        c.Text(c.Width - right - 4, Y(min) - 4, $"Your target: {target:0} or below", TextAnchor.BottomRight).FontSize(7).FontColor("#15803D");
        for (var v = min; v <= max; v += 10)
        {
            c.Line(left, Y(v), left + plotW, Y(v)).Stroke("#E5E7EB", 0.5);
            c.Text(left - 5, Y(v), v.ToString("0"), TextAnchor.MiddleRight).FontSize(7).FontColor("#6B7280");
        }

        c.Line(left, Y(target), left + plotW, Y(target)).Stroke("#15803D", 0.75).Dashed(3, 2);

        // The results: a line with a marker and the value at each point.
        var line = points.Select((p, i) => (X(i), Y(p.Value))).ToList();
        c.Polyline(line).Stroke(Accent, 1.75).Join(LineJoin.Round);
        for (var i = 0; i < points.Length; i++)
        {
            var onTarget = points[i].Value <= target;
            c.Circle(X(i), Y(points[i].Value), 3.2).Fill(onTarget ? "#15803D" : "#FFFFFF").Stroke(onTarget ? "#15803D" : Accent, 1.5);
            c.Text(X(i), Y(points[i].Value) - 6, points[i].Value.ToString("0"), TextAnchor.BottomCenter).FontSize(7.5).Bold();
            c.Text(X(i), c.Height - bottom + 5, points[i].Label, TextAnchor.TopCenter).FontSize(7).FontColor("#6B7280");
        }
    }
}

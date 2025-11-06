using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SFB; // For Windows file save popup (StandaloneFileBrowser)
using iTextSharp.text;
using iTextSharp.text.pdf;


public class SubcontractorInvoice : MonoBehaviour
{
    [Header("UI References")]
    public TMP_InputField subcontractorInput; // 👈 Type subcontractor name here
    public RectTransform suggestionParent;    // 👈 Parent for suggestion buttons
    public GameObject suggestionButtonPrefab; // 👈 Prefab for each suggestion
    public TMP_InputField startDateInput;
    public TMP_InputField endDateInput;
    public Button fetchButton;
    public GameObject TablePanel;

    private DatabaseReference dbRef;
    private Dictionary<string, string> subcontractorMap = new Dictionary<string, string>(); // name → id
    private string selectedSubcontractorId = null;
    private string selectedSubcontractorName = null;
    private double selectedPayableRate = 0;

    private double grandTotalPay = 0;
    private double grandTotalHours = 0;
    [Header("Invoice UI")]
    public Transform subcontractorPayrollContainer; // Parent with VerticalLayoutGroup
    public GameObject subcontractorRowPrefab;       // Row prefab (like GuardRowUI)
    public GameObject summaryRowPrefab;             // For final total summary
    private List<SubcontractorInvoiceRecord> invoiceRecords = new List<SubcontractorInvoiceRecord>();
    private double vatAmount = 0;
    private bool isVatApplicable = false;
    public Button saveInvoiceButton;


    private void Start()
    {
        Debug.Log("🚀 SubcontractorInvoice started. Initializing...");
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        if (fetchButton != null)
        {
            fetchButton.onClick.AddListener(OnFetchInvoice);
            Debug.Log("✅ Fetch button listener added.");
        }

        subcontractorInput.onValueChanged.AddListener(OnSubcontractorTyping);
        if (saveInvoiceButton != null)
        {
            saveInvoiceButton.onClick.AddListener(SaveInvoiceFiles);
            Debug.Log("✅ Save Invoice button listener added.");
        }

        // Auto-load subcontractor names
        StartCoroutine(LoadSubcontractorNames());
    }

    // 🧱 STEP 1: Load all subcontractors from Firebase
    private IEnumerator LoadSubcontractorNames()
    {
        Debug.Log("📡 Fetching subcontractor names from Firebase...");
        var task = dbRef.Child("subcontractors").GetValueAsync();
        yield return new WaitUntil(() => task.IsCompleted);

        if (task.Result == null || !task.Result.Exists)
        {
            Debug.LogWarning("⚠️ No subcontractors found in the database.");
            yield break;
        }

        subcontractorMap.Clear();
        int count = 0;

        foreach (DataSnapshot node in task.Result.Children)
        {
            string id = node.Key;
            string name = node.Child("name")?.Value?.ToString() ?? id; // ✅ fixed name
            if (!subcontractorMap.ContainsKey(name))
            {
                subcontractorMap.Add(name, id);
                count++;
            }
        }

        Debug.Log($"✅ Loaded {count} subcontractor names for autocomplete.");
    }

    // 🧱 STEP 2: Handle typing and display autocomplete suggestions
    private void OnSubcontractorTyping(string typedText)
    {
        foreach (Transform child in suggestionParent)
            Destroy(child.gameObject);

        if (string.IsNullOrEmpty(typedText) || subcontractorMap.Count == 0)
        {
            Debug.Log("ℹ️ No text typed or subcontractor list empty — skipping suggestions.");
            return;
        }

        Debug.Log($"🔍 Searching for subcontractors matching: {typedText}");
        int suggestionCount = 0;

        foreach (var pair in subcontractorMap)
        {
            if (pair.Key.ToLower().Contains(typedText.ToLower()))
            {
                GameObject btnObj = Instantiate(suggestionButtonPrefab, suggestionParent);
                TMP_Text txt = btnObj.GetComponentInChildren<TMP_Text>();
                if (txt != null) txt.text = pair.Key;

                string capturedName = pair.Key;
                string capturedId = pair.Value;

                btnObj.GetComponent<Button>().onClick.AddListener(() =>
                {
                    subcontractorInput.text = capturedName;
                    selectedSubcontractorId = capturedId;
                    selectedSubcontractorName = capturedName;
                    Debug.Log($"✅ Selected subcontractor: {capturedName} (ID: {capturedId})");

                    // Fetch payableRate immediately
                    StartCoroutine(FetchSubcontractorPayableRate(capturedId));

                    foreach (Transform child in suggestionParent)
                        Destroy(child.gameObject); // hide suggestions
                });

                suggestionCount++;
                if (suggestionCount >= 10) break;
            }
        }

        Debug.Log($"🧾 Displayed {suggestionCount} suggestions.");
    }

    // 🧱 STEP 3: Fetch payable rate of selected subcontractor
    private IEnumerator FetchSubcontractorPayableRate(string subcontractorId)
    {
        var rateTask = dbRef.Child("subcontractors").Child(subcontractorId).GetValueAsync();
        yield return new WaitUntil(() => rateTask.IsCompleted);

        if (rateTask.Result != null && rateTask.Result.Exists)
        {
            DataSnapshot subNode = rateTask.Result;

            // ✅ Payable Rate
            if (subNode.Child("payableRate").Exists)
            {
                double.TryParse(subNode.Child("payableRate").Value.ToString(), out selectedPayableRate);
            }
            else
            {
                selectedPayableRate = 0;
                Debug.LogWarning($"⚠️ No payableRate found for subcontractor {selectedSubcontractorName}");
            }

            // ✅ VAT Check
            string vatValue = subNode.Child("vat").Value?.ToString() ?? "No";
            isVatApplicable = !vatValue.Equals("No", StringComparison.OrdinalIgnoreCase);

            Debug.Log($"💰 Payable Rate: {selectedPayableRate}");
            Debug.Log($"🧾 VAT Status for '{selectedSubcontractorName}': {vatValue} → " +
                      (isVatApplicable ? "Applying 20% VAT" : "No VAT Applied"));
        }
        else
        {
            selectedPayableRate = 0;
            isVatApplicable = false;
            Debug.LogWarning($"⚠️ No data found for subcontractor {selectedSubcontractorName}");
        }
    }


    // 🧱 STEP 4: Fetch data when button clicked
    private void OnFetchInvoice()
    {
        Debug.Log("🟢 Fetch button clicked.");
        TablePanel.SetActive(true);

        if (string.IsNullOrEmpty(selectedSubcontractorId))
        {
            Debug.LogWarning("⚠️ Please select a subcontractor from suggestions before fetching data.");
            return;
        }

        if (!DateTime.TryParse(startDateInput.text.Trim(), out DateTime startDate) ||
            !DateTime.TryParse(endDateInput.text.Trim(), out DateTime endDate))
        {
            Debug.LogWarning("⚠️ Invalid date format. Please use yyyy-MM-dd.");
            return;
        }

        if (endDate < startDate)
        {
            Debug.LogWarning("⚠️ End date cannot be before start date.");
            return;
        }

        // 🧹 Reset everything
        grandTotalPay = 0;
        grandTotalHours = 0;
        invoiceRecords.Clear();

        if (subcontractorPayrollContainer != null)
        {
            foreach (Transform child in subcontractorPayrollContainer)
                Destroy(child.gameObject);
        }

        Debug.Log($"📅 Fetching guards under subcontractor '{selectedSubcontractorName}' from {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}");
        StartCoroutine(FetchGuardsUnderSubcontractor(selectedSubcontractorId, selectedSubcontractorName, startDate, endDate));
    }


    // 🧱 STEP 5: Fetch guards under subcontractor
    private IEnumerator FetchGuardsUnderSubcontractor(string subcontractorId, string subcontractorName, DateTime startDate, DateTime endDate)
    {
        Debug.Log($"🔁 Fetching guard list for subcontractor: {subcontractorName} ({subcontractorId})");

        var subTask = dbRef.Child("subcontractors").Child(subcontractorId).Child("guards").GetValueAsync();
        yield return new WaitUntil(() => subTask.IsCompleted);

        if (subTask.Result == null || !subTask.Result.Exists)
        {
            Debug.LogWarning($"⚠️ Subcontractor {subcontractorName} has no assigned guards.");
            yield break;
        }

        int guardCount = 0;
        foreach (DataSnapshot guardEntry in subTask.Result.Children)
        {
            string guardId = guardEntry.Value?.ToString();
            if (string.IsNullOrEmpty(guardId))
            {
                Debug.LogWarning("⚠️ Skipping invalid guard ID (empty).");
                continue;
            }

            guardCount++;
            Debug.Log($"👷 Fetching data for Guard ID: {guardId}");
            yield return StartCoroutine(FetchGuardAttendance(guardId, startDate, endDate));
        }

        Debug.Log($"✅ Processed {guardCount} guard(s) for subcontractor '{subcontractorName}'.");

        // ✅ Final summary
        Debug.Log("==============================================");
        Debug.Log($"📊 TOTAL SUMMARY for {subcontractorName}");
        Debug.Log($"🕒 Total Worked Hours: {grandTotalHours:F2}");
        Debug.Log($"💵 Total Pay: £{grandTotalPay:F2}");
        Debug.Log("==============================================");
        DisplaySubcontractorInvoiceUI();

    }
    private void DisplaySubcontractorInvoiceUI()
    {
        if (subcontractorPayrollContainer == null || subcontractorRowPrefab == null)
        {
            Debug.LogWarning("⚠️ Subcontractor invoice UI references not assigned.");
            return;
        }

        // 🧹 Clear old rows
        foreach (Transform child in subcontractorPayrollContainer)
            Destroy(child.gameObject);

        // 🧾 Create header row
        GameObject headerObj = Instantiate(subcontractorRowPrefab, subcontractorPayrollContainer);
        var headerUI = headerObj.GetComponent<SubcontractorRowUI>();
        if (headerUI != null)
            headerUI.Setup("", "", "", "", "", "", "", 0, 0, 0, 0, true);

        // 🧾 Create data rows
        foreach (var record in invoiceRecords)
        {
            GameObject rowObj = Instantiate(subcontractorRowPrefab, subcontractorPayrollContainer);
            var rowUI = rowObj.GetComponent<SubcontractorRowUI>();

            if (rowUI != null)
            {
                rowUI.Setup(
                    record.Assignment,
                    record.GuardName,
                    record.Date,
                    record.Weekday, // 🆕
                    record.CheckIn,
                    record.CheckOut,
                    record.WorkedHours.ToString("F2"),
                    record.BreakTime,
                    record.PayableRate,
                    record.TravelAllowance,
                    record.TotalPay,
                    false
                );
            }
        }

        // ➕ Summary Row
        if (summaryRowPrefab != null)
        {
            GameObject summaryObj = Instantiate(summaryRowPrefab, subcontractorPayrollContainer);
            var summaryText = summaryObj.GetComponentInChildren<TextMeshProUGUI>();

            if (summaryText != null)
            {
                vatAmount = isVatApplicable ? grandTotalPay * 0.20 : 0;
                double totalWithVat = grandTotalPay + vatAmount;

                summaryText.text =
                    $"Total Worked Hours: {grandTotalHours:F2}\n";

                if (isVatApplicable)
                {
                    summaryText.text +=
                     $"Total Payment: £{grandTotalPay:F2}\n"+
                     $"VAT (20%): £{vatAmount:F2}\n" +
                        $"<b>Gross Amount: £{totalWithVat:F2}</b>";
                }
                else
                {
                    summaryText.text += $"Gross Payment: £{grandTotalPay:F2}";
                }
            }

        }

        Debug.Log($"✅ Displayed {invoiceRecords.Count} subcontractor invoice rows in layout.");
    }

    // 🧱 STEP 6: Fetch guard attendance + job + financial details
    private IEnumerator FetchGuardAttendance(string guardId, DateTime startDate, DateTime endDate)
    {
        var guardNameTask = dbRef.Child("guardusers").Child(guardId).Child("name").GetValueAsync();
        yield return new WaitUntil(() => guardNameTask.IsCompleted);
        string guardName = guardNameTask.Result?.Value?.ToString() ?? "Unknown Guard";

        Debug.Log($"📋 Fetching attendance for guard {guardName} ({guardId})");

        var attendanceTask = dbRef.Child("attendance").Child(guardId).GetValueAsync();
        yield return new WaitUntil(() => attendanceTask.IsCompleted);

        if (attendanceTask.Result == null || !attendanceTask.Result.Exists)
        {
            Debug.Log($"ℹ️ No attendance records found for guard {guardName}.");
            yield break;
        }

        foreach (DataSnapshot jobNode in attendanceTask.Result.Children)
        {
            string jobId = jobNode.Key;

            // 🧱 Fetch job info (assignmentDetails, breakTime, travelAllowance)
            var jobTask = dbRef.Child("jobs").Child(jobId).GetValueAsync();
            yield return new WaitUntil(() => jobTask.IsCompleted);

            if (jobTask.Result == null || !jobTask.Result.Exists)
            {
                Debug.LogWarning($"⚠️ Job {jobId} not found in database.");
                continue;
            }

            DataSnapshot jobData = jobTask.Result;
            string assignmentDetails = jobData.Child("assignmentDetails").Value?.ToString() ?? "N/A";
            string breakTimeStr = jobData.Child("breakTime").Value?.ToString() ?? "0";
            double.TryParse(breakTimeStr, out double breakTime);
            double travelAllowance = 0;

            if (jobData.Child("timeSlots").Exists)
            {
                foreach (DataSnapshot slotNode in jobData.Child("timeSlots").Children)
                {
                    double.TryParse(slotNode.Child("travelAllowance").Value?.ToString(), out travelAllowance);
                    break; // use only first slot
                }
            }

            // 🗓 Loop through attendance dates
            foreach (DataSnapshot dateNode in jobNode.Children)
            {
                string dateKey = dateNode.Key;
                if (!TryParseAnyDate(dateKey, out DateTime attDate))
                {
                    Debug.LogWarning($"⚠️ Invalid date format: {dateKey}");
                    continue;
                }

                // ✅ Filter by date range
                if (attDate.Date < startDate.Date || attDate.Date > endDate.Date)
                {
                    Debug.Log($"⏩ Skipping {dateKey} — outside range {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}");
                    continue;
                }

                string checkInFull = dateNode.Child("checkIn").Value?.ToString() ?? "N/A";
                string checkOutFull = dateNode.Child("checkOut").Value?.ToString() ?? "N/A";
                string checkIn = ExtractTime(checkInFull);
                string checkOut = ExtractTime(checkOutFull);

                string workedHoursStr = dateNode.Child("workedHours").Value?.ToString() ?? "0";
                double.TryParse(workedHoursStr, out double workedHours);

                double totalPay = (workedHours - breakTime) * selectedPayableRate + travelAllowance;

                grandTotalPay += totalPay;
                grandTotalHours += (workedHours - breakTime);

                Debug.Log(
                    $"🧾 {attDate:yyyy-MM-dd} | Guard: {guardName}\n" +
                    $"📋 Assignment: {assignmentDetails}\n" +
                    $"💼 Job: {jobId}\n" +
                    $"🕓 In: {checkIn} | Out: {checkOut}\n" +
                    $"⏱ Worked: {workedHours:F2} | Break: {breakTime:F2}\n" +
                    $"🚗 TravelAllowance: {travelAllowance:F2}\n" +
                    $"💰 PayableRate: {selectedPayableRate:F2}\n" +
                    $"💵 TotalPay: £{totalPay:F2}\n" +
                    $"----------------------------------------------"
                );

                invoiceRecords.Add(new SubcontractorInvoiceRecord
                {
                    Assignment = assignmentDetails,
                    GuardName = guardName,
                    Date = attDate.ToString("yyyy-MM-dd"),
                    Weekday = attDate.ToString("ddd"), // 🆕 Abbreviated (Mon, Tue, Wed...)
                    CheckIn = checkIn,
                    CheckOut = checkOut,
                    WorkedHours = workedHours,
                    BreakTime = breakTime,
                    TravelAllowance = travelAllowance,
                    PayableRate = selectedPayableRate,
                    TotalPay = totalPay
                });

            }
        }
    }
    private bool TryParseAnyDate(string input, out DateTime date)
    {
        string[] formats = { "yyyy-MM-dd", "dd-MM-yyyy", "MM/dd/yyyy", "yyyy/MM/dd", "dd/MM/yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss" };
        return DateTime.TryParseExact(input, formats, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out date);
    }


    private string ExtractTime(string fullString)
    {
        if (string.IsNullOrEmpty(fullString)) return "N/A";
        if (DateTime.TryParse(fullString, out DateTime parsed))
            return parsed.ToString("hh:mm tt"); // ✅ Only time, e.g., 09:41 AM
        return fullString.Length >= 5 ? fullString.Substring(0, 5) : fullString;
    }
    private void SaveInvoiceFiles()
    {
        if (invoiceRecords.Count == 0)
        {
            Debug.LogWarning("⚠️ No invoice data available to save!");
            return;
        }

        string defaultFileName = $"Invoice_{selectedSubcontractorName}_{DateTime.Now:yyyyMMdd}";
        string path = StandaloneFileBrowser.SaveFilePanel("Save Invoice", "", defaultFileName, "csv");

        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("❌ Save cancelled by user.");
            return;
        }

        // Ensure CSV extension
        if (!path.EndsWith(".csv"))
            path += ".csv";

        string pdfPath = Path.ChangeExtension(path, ".pdf");

        Debug.Log($"💾 Saving invoice files:\n📄 CSV: {path}\n📘 PDF: {pdfPath}");

        try
        {
            SaveAsCSV(path);
            SaveAsPDF(pdfPath);
            Debug.Log("✅ Both CSV and PDF saved successfully!");
        }
        catch (Exception ex)
        {
            Debug.LogError($"❌ Error saving invoice files: {ex.Message}");
        }
    }
    private void SaveAsCSV(string filePath)
    {
        StringBuilder sb = new StringBuilder();

        sb.AppendLine("Assignment,Guard,Date,Weekday,CheckIn,CheckOut,WorkedHours,BreakTime,TravelAllowance,PayableRate,TotalPay");

        foreach (var record in invoiceRecords)
        {
            sb.AppendLine($"{record.Assignment},{record.GuardName},{record.Date},{record.Weekday}," +
                          $"{record.CheckIn},{record.CheckOut},{record.WorkedHours:F2},{record.BreakTime:F2}," +
                          $"{record.TravelAllowance:F2},{record.PayableRate:F2},{record.TotalPay:F2}");
        }

        sb.AppendLine();
        sb.AppendLine("SUMMARY");
        sb.AppendLine($"Total Worked Hours,,{grandTotalHours:F2}");
        sb.AppendLine($"Total Payment,,£{grandTotalPay:F2}");

        if (isVatApplicable)
        {
            double vat = grandTotalPay * 0.20;
            sb.AppendLine($"VAT (20%),,£{vat:F2}");
            sb.AppendLine($"Gross Amount,,£{grandTotalPay + vat:F2}");
        }

        File.WriteAllText(filePath, sb.ToString());
        Debug.Log($"✅ CSV file saved at: {filePath}");
    }
    private void SaveAsPDF(string filePath)
    {
        Document doc = new Document(PageSize.A4, 25, 25, 30, 30);
        PdfWriter.GetInstance(doc, new FileStream(filePath, FileMode.Create));
        doc.Open();

        var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 16);
        var headerFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 10);
        var normalFont = FontFactory.GetFont(FontFactory.HELVETICA, 10);

        doc.Add(new Paragraph($"Subcontractor Invoice - {selectedSubcontractorName}", titleFont));
        doc.Add(new Paragraph($"Date Range: {startDateInput.text} to {endDateInput.text}", normalFont));
        doc.Add(new Paragraph($"Generated On: {DateTime.Now:yyyy-MM-dd HH:mm}", normalFont));
        doc.Add(new Paragraph("\n"));

        PdfPTable table = new PdfPTable(11);
        table.WidthPercentage = 100;
        string[] headers = { "Assignment", "Guard", "Date", "Day", "In", "Out", "Worked", "Break", "Travel", "Rate", "Total" };

        foreach (string h in headers)
        {
            PdfPCell cell = new PdfPCell(new Phrase(h, headerFont));
            cell.BackgroundColor = BaseColor.LIGHT_GRAY;
            table.AddCell(cell);
        }

        foreach (var record in invoiceRecords)
        {
            table.AddCell(new Phrase(record.Assignment, normalFont));
            table.AddCell(new Phrase(record.GuardName, normalFont));
            table.AddCell(new Phrase(record.Date, normalFont));
            table.AddCell(new Phrase(record.Weekday, normalFont));
            table.AddCell(new Phrase(record.CheckIn, normalFont));
            table.AddCell(new Phrase(record.CheckOut, normalFont));
            table.AddCell(new Phrase(record.WorkedHours.ToString("F2"), normalFont));
            table.AddCell(new Phrase(record.BreakTime.ToString("F2"), normalFont));
            table.AddCell(new Phrase(record.TravelAllowance.ToString("F2"), normalFont));
            table.AddCell(new Phrase(record.PayableRate.ToString("F2"), normalFont));
            table.AddCell(new Phrase("£" + record.TotalPay.ToString("F2"), normalFont));
        }

        doc.Add(table);
        doc.Add(new Paragraph("\n"));

        // Summary
        double vat = isVatApplicable ? grandTotalPay * 0.20 : 0;
        double gross = grandTotalPay + vat;

        Paragraph summary = new Paragraph($"SUMMARY\n", headerFont);
        summary.Add($"Total Worked Hours: {grandTotalHours:F2}\n");
        summary.Add($"Total Payment: £{grandTotalPay:F2}\n");
        if (isVatApplicable)
        {
            summary.Add($"VAT (20%): £{vat:F2}\n");
            summary.Add($"Gross Amount: £{gross:F2}");
        }
        else
        {
            summary.Add($"Gross Payment: £{grandTotalPay:F2}");
        }

        doc.Add(summary);
        doc.Close();

        Debug.Log($"✅ PDF file saved at: {filePath}");
    }


}
[System.Serializable]
public class SubcontractorInvoiceRecord
{
    public string Assignment;
    public string GuardName;
    public string Date;
    public string Weekday; // 🆕
    public string CheckIn;
    public string CheckOut;
    public double WorkedHours;
    public double BreakTime;
    public double TravelAllowance;
    public double PayableRate;
    public double TotalPay;
}



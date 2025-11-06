using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System.IO;
using System.Text;
using SFB;
using iTextSharp.text;
using iTextSharp.text.pdf;
using System.Runtime.InteropServices.ComTypes;
using System.Collections;
public class ClientInvoice : MonoBehaviour
{
    private DatabaseReference dbRef;

    [Header("UI References")]
    [SerializeField] private Transform contentParent;   // Vertical Layout Group parent
    [SerializeField] private GameObject clientButtonPrefab; // Prefab with Button + TMP child
      [Header("Job Panel References")]
    [SerializeField] private GameObject jobPanel;           // Panel to show jobs
    [SerializeField] private Transform jobListParent;       // Vertical Layout Group for jobs
    [SerializeField] private GameObject jobButtonPrefab;    // Prefab for job button
    [SerializeField] private Button closeJobPanelButton;    // Close button
    public TextMeshProUGUI jobDetailsText;

    [SerializeField] private Transform guardContentParent;   // Parent for guard buttons
    [SerializeField] private GameObject guardButtonPrefab; // Prefab with Button + TMP child
    [SerializeField] private GameObject guardTotalsPrefab; // Prefab with Button + TMP child
    public TextMeshProUGUI jobInfoText;
    public GameObject InvoicePanel;
    [SerializeField] private Transform jobRowListParent;       // Vertical Layout Group for jobs
    [SerializeField] private GameObject jobRowPrefab;    // Prefab for job button
    [SerializeField] private GameObject summaryRowPrefab;    // Prefab for job button
    [SerializeField] private Transform guardPayrollContainer;       // Vertical Layout Group for jobs
    [SerializeField] private GameObject guardPayRowPrefab;
    public GameObject GuardsTable;
    private HashSet<string> specialDates = new HashSet<string>();

    [Header("Date Filter UI")]
    public Button filterButton;
    // 🧭 Global date filters
    private DateTime? filterStartDate = null;
    private DateTime? filterEndDate = null;
    private List<AttendanceRecord> allAttendanceRecords = new List<AttendanceRecord>();
    private List<GuardPayrollRecord> cachedPayrollRecords = new List<GuardPayrollRecord>();
    private Dictionary<string, string> guardNames = new();
    private string currentClientCompany;
    private string currentClientContact;
    private string currentClientAddress;
    private List<GameObject> activeSuggestions = new();
    // 👇 Example usage — parsing from TMP_InputFields
    public TMP_InputField payrollStartInput;
    public TMP_InputField payrollEndInput;
    public Button payrollSaveButton;
    public TMP_InputField searchInput;
    public Transform suggestionListParent;
    public GameObject suggestionPrefab;

    // 🗓️ Payroll date range filters
    private DateTime payrollStartDate;
    private DateTime payrollEndDate;
    private bool isFilterActive = false;
    public TMP_Dropdown completedGuardsDropdown;
    private Dictionary<int, (string guardId, string jobId, string slotName)> dropdownGuardJobMap
           = new Dictionary<int, (string, string, string)>(); private List<TMP_Dropdown.OptionData> guardOptions = new List<TMP_Dropdown.OptionData>();

    public TMP_InputField startDateInput;
    public TMP_InputField endDateInput;
    private DateTime startDate;
    private DateTime endDate;

    public Button showButton;
    private string selectedGuardId;
    private List<(string jobId, string slotName)> selectedGuardJobs;

    public TMP_InputField clientSearchInput;
    private Dictionary<string, string> clientMap = new Dictionary<string, string>();
    private string selectedClientId = "";
    public Transform suggestionclientListParent;
    public GameObject suggestionclientPrefab;
    [Header("Client Date Range Filter")]
    public TMP_InputField clientStartDateInput;
    public TMP_InputField clientEndDateInput;
    public Button clientShowButton;

    private DateTime? clientFilterStartDate = null;
    private DateTime? clientFilterEndDate = null;

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        if (filterButton != null)
            filterButton.onClick.AddListener(OnSaveClientFilterButtonClicked);

        if (payrollSaveButton != null)
            payrollSaveButton.onClick.AddListener(ApplyDateFilter);

        searchInput.onValueChanged.AddListener(OnSearchValueChanged);
        showButton.onClick.AddListener(OnShowButtonClicked);
        if (clientShowButton != null)
            clientShowButton.onClick.AddListener(OnClientShowButtonClicked);
    }
    private void LoadSpecialDates()
    {
        dbRef.Child("specialdates").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                specialDates.Clear();
                foreach (var snap in task.Result.Children)
                {
                    if (snap.Value != null && snap.Value.ToString().ToLower() == "true")
                    {
                        specialDates.Add(snap.Key); // date string like "2025-08-19"
                    }
                }
                Debug.Log($"✅ Loaded {specialDates.Count} special dates");
            }
        });
    }
    public void OnSaveClientFilterButtonClicked()
    {
        if (!DateTime.TryParse(startDateInput.text, out DateTime startDate) ||
            !DateTime.TryParse(endDateInput.text, out DateTime endDate))
        {
            Debug.LogWarning("⚠️ Invalid date format. Use YYYY-MM-DD.");
            return;
        }

        Debug.Log($"📅 Filtering records from {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}");

        // 🧮 Filter records
        var filtered = allAttendanceRecords
            .Where(r => DateTime.TryParse(r.dateKey, out DateTime parsed) &&
                        parsed >= startDate && parsed <= endDate)
            .ToList();

        if (filtered.Count == 0)
        {
            Debug.Log("⚠️ No records found in this date range.");
            return;
        }

        // 🏢 Get client info (assuming you've already fetched and cached these somewhere)
        string clientCompany = currentClientCompany ?? "Unknown Company";
        string clientContact = currentClientContact ?? "Unknown Contact";
        string clientAddress = currentClientAddress ?? "No Address";

        // 📂 Ask user where to save (without extension yet)
        string defaultName = $"Invoice_{startDate:yyyyMMdd}_{endDate:yyyyMMdd}";
        string savePath = StandaloneFileBrowser.SaveFilePanel("Save Report", "", defaultName, "csv");

        if (string.IsNullOrEmpty(savePath))
        {
            Debug.Log("❌ Save cancelled by user.");
            return;
        }

        // --- CSV CREATION ---
        StringBuilder csv = new StringBuilder();

        // 🏢 Add header info
        csv.AppendLine($"Company Name:, {clientCompany}");
        csv.AppendLine($"Contact Name:, {clientContact}");
        csv.AppendLine($"Address:, {clientAddress}");
        csv.AppendLine($"Report Period:, {startDate:yyyy-MM-dd} → {endDate:yyyy-MM-dd}");
        csv.AppendLine();
        csv.AppendLine("Site Details,Guard,Day,Date,Bookon,Bookoff,Hours,Charge Rate,Travel Allowance,Daily Payment");

        double totalWorkedHours = 0;
        double totalDailyPayment = 0;
        double totalTravelAllowance = 0;
        int totalDaysCounted = 0;

        foreach (var r in filtered)
        {
            double workedHoursVal = JobRowUI.ParseWorkedHours(r.workedHours);
            totalWorkedHours += workedHoursVal;
            totalDailyPayment += r.dailyPayment;
            totalTravelAllowance += r.travelAllowance;
            totalDaysCounted++;

            csv.AppendLine($"{r.assignmentDetails},{r.guardName},{r.dayStr},{r.dateKey},{r.checkInTime},{r.checkOutTime},{r.workedHours},{r.clientRate},{r.travelAllowance},{r.dailyPayment}");
        }

        double vat = totalDailyPayment * 0.2;
        double grossTotal = totalDailyPayment + vat;

        // 🧾 Add summary to CSV
        csv.AppendLine();
        csv.AppendLine($"Total Shifts Found,{totalDaysCounted}");
        csv.AppendLine($"Total Hours,{totalWorkedHours:F2}");
        csv.AppendLine($"Total Travel Allowance,£{totalTravelAllowance:F2}");
        csv.AppendLine($"Total Amount,£{totalDailyPayment:F2}");
        csv.AppendLine($"V.A.T (20%),£{vat:F2}");
        csv.AppendLine($"Gross Amount,£{grossTotal:F2}");

        File.WriteAllText(savePath, csv.ToString(), Encoding.UTF8);
        Debug.Log($"✅ CSV saved at: {savePath}");

        // --- PDF CREATION ---
        string pdfPath = Path.ChangeExtension(savePath, ".pdf");

        try
        {
            using (FileStream fs = new FileStream(pdfPath, FileMode.Create))
            {
                Document doc = new Document(PageSize.A4, 36, 36, 54, 54);
                PdfWriter.GetInstance(doc, fs);
                doc.Open();

                var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 16);
                var normalFont = FontFactory.GetFont(FontFactory.HELVETICA, 10);
                var boldFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 10);

                // 🏢 Client details block
                doc.Add(new Paragraph($"Client Company: {clientCompany}", boldFont));
                doc.Add(new Paragraph($"Contact Name: {clientContact}", normalFont));
                doc.Add(new Paragraph($"Address: {clientAddress}", normalFont));
                doc.Add(new Paragraph($"Report Period: {startDate:yyyy-MM-dd} → {endDate:yyyy-MM-dd}", normalFont));
                doc.Add(new Paragraph("\n"));

                // 🧾 Report Title
                doc.Add(new Paragraph("Client Invoice", titleFont));
                doc.Add(new Paragraph("\n"));

                PdfPTable table = new PdfPTable(10);
                table.WidthPercentage = 100;

                string[] headers = { "Site", "Guard", "Day", "Date", "BookOn", "BookOff", "Hours", "Rate", "Allowance", "Payment" };
                foreach (var h in headers)
                    table.AddCell(new Phrase(h, boldFont));

                foreach (var r in filtered)
                {
                    table.AddCell(new Phrase(r.assignmentDetails, normalFont));
                    table.AddCell(new Phrase(r.guardName, normalFont));
                    table.AddCell(new Phrase(r.dayStr, normalFont));
                    table.AddCell(new Phrase(r.dateKey, normalFont));
                    table.AddCell(new Phrase(r.checkInTime, normalFont));
                    table.AddCell(new Phrase(r.checkOutTime, normalFont));
                    table.AddCell(new Phrase(r.workedHours, normalFont));
                    table.AddCell(new Phrase($"£{r.clientRate:F2}", normalFont));
                    table.AddCell(new Phrase($"£{r.travelAllowance:F2}", normalFont));
                    table.AddCell(new Phrase($"£{r.dailyPayment:F2}", normalFont));
                }

                doc.Add(table);
                doc.Add(new Paragraph("\n"));
                doc.Add(new Paragraph($"Total Hours: {totalWorkedHours:F2}", normalFont));
                doc.Add(new Paragraph($"Total Amount: £{totalDailyPayment:F2}", normalFont));
                doc.Add(new Paragraph($"V.A.T (20%): £{vat:F2}", normalFont));
                doc.Add(new Paragraph($"Gross Amount: £{grossTotal:F2}", boldFont));

                doc.Close();
            }

            Debug.Log($"📄 PDF saved at: {pdfPath}");
        }
        catch (Exception ex)
        {
            Debug.LogError($"❌ Failed to save PDF: {ex.Message}");
        }
    }

    // helper to safely quote CSV fields that may contain commas/quotes
    private string CsvEscape(string s)
    {
        if (s == null) return "\"\"";
        return $"\"{s.Replace("\"", "\"\"")}\"";
    }

    public void ApplyDateFilter()
    {
        if (!DateTime.TryParse(payrollStartInput.text, out DateTime startDate) ||
            !DateTime.TryParse(payrollEndInput.text, out DateTime endDate))
        {
            Debug.LogWarning("⚠️ Invalid date range input");
            return;
        }

        var filtered = cachedPayrollRecords
            .Where(r => r.AttendanceDate.Date >= startDate.Date && r.AttendanceDate.Date <= endDate.Date)
            .OrderBy(r => r.AttendanceDate)
            .ToList();

        Debug.Log($"📅 Filtered {filtered.Count} records between {startDate:yyyy-MM-dd} and {endDate:yyyy-MM-dd}");
        if (filtered.Count == 0) { Debug.Log("⚠️ No records found for this range."); return; }

        // 🧮 Totals
        int totalDays = filtered.Count;
        double totalPayment = filtered.Sum(r => r.DailyPayment);

        // ✅ Get guard info from first record
        var firstRecord = filtered.First();
        string guardId = firstRecord.GuardId;

        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || !task.Result.Exists)
            {
                Debug.LogWarning("⚠️ Guard details not found in database!");
                return;
            }

            DataSnapshot g = task.Result;
            string guardName = g.Child("name").Value?.ToString() ?? "Unknown";
            var pay = g.Child("paymentDetails");
            string bankAccountName = pay.Child("bankAccountName").Value?.ToString() ?? "";
            string bankAccountNumber = pay.Child("bankAccountNumber").Value?.ToString() ?? "";
            string bankSortCode = pay.Child("bankSortCode").Value?.ToString() ?? "";
            string bankName = pay.Child("bankName").Value?.ToString() ?? "";
            string otherInfo = pay.Child("otherInformation").Value?.ToString() ?? "";

            // 🧾 CSV
            StringBuilder csv = new StringBuilder();
            csv.AppendLine("Payroll Report");
            csv.AppendLine($"Generated,{DateTime.Now:f}");
            csv.AppendLine($"Guard Name,{guardName}");
            csv.AppendLine($"Bank Account Name,{bankAccountName}");
            csv.AppendLine($"Bank Account Number,{bankAccountNumber}");
            csv.AppendLine($"Bank Sort Code,{bankSortCode}");
            csv.AppendLine($"Bank Name,{bankName}");
            csv.AppendLine($"Other Information,{otherInfo}");
            csv.AppendLine();

            csv.AppendLine("Assignment,Day,Date,Check-In,Check-Out,Break (hrs),Worked (hrs),Rate (£/hr),Travel (£),Daily Payment (£)");

            foreach (var rec in filtered)
            {
                csv.AppendLine(
                    $"{CsvEscape(rec.AssignmentDetails)}," +
                    $"{rec.AttendanceDate:dddd}," +
                    $"{rec.AttendanceDate:yyyy-MM-dd}," +
                    $"{CsvEscape(rec.CheckIn)}," +
                    $"{CsvEscape(rec.CheckOut)}," +
                    $"{rec.BreakTime:F2}," +
                    $"{rec.WorkedHours:F2}," +
                    $"£{rec.GuardRate:F2}," +
                    $"£{rec.TravelAllowance:F2}," +
                    $"£{rec.DailyPayment:F2}"
                );
            }

            csv.AppendLine();
            csv.AppendLine("SUMMARY");
            csv.AppendLine($"Total Days,{totalDays}");
            csv.AppendLine($"Total Payment,£{totalPayment:F2}");

            string baseName = $"Payroll_{startDate:yyyyMMdd}_{endDate:yyyyMMdd}";
            string path = StandaloneFileBrowser.SaveFilePanel("Save Payroll Report", "", baseName, "csv");
            if (string.IsNullOrEmpty(path)) { Debug.Log("❌ Save canceled."); return; }

            File.WriteAllText(path, csv.ToString(), Encoding.UTF8);
            Debug.Log($"✅ CSV saved at: {path}");

            // Save PDF with guard + bank info
            string pdfPath = Path.ChangeExtension(path, ".pdf");
            SavePayrollPDF(pdfPath, filtered, totalDays, totalPayment,
                guardName, bankAccountName, bankAccountNumber, bankSortCode, bankName, otherInfo);
            Debug.Log($"✅ PDF saved at: {pdfPath}");
        });
    }

    private void SavePayrollPDF(string filePath, List<GuardPayrollRecord> records, int totalDays, double totalPayment,
                                string guardName, string bankAccountName, string bankAccountNumber, string bankSortCode, string bankName, string otherInfo)
    {
        Document doc = new Document(PageSize.A4, 25, 25, 30, 30);
        PdfWriter.GetInstance(doc, new FileStream(filePath, FileMode.Create));
        doc.Open();

        var fontHeader = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 12);
        var fontBody = FontFactory.GetFont(FontFactory.HELVETICA, 9);

        doc.Add(new Paragraph("Payroll Report", fontHeader));
        doc.Add(new Paragraph($"Generated: {DateTime.Now:f}", fontBody));
        doc.Add(new Paragraph($"Guard Name: {guardName}", fontBody));
        doc.Add(new Paragraph($"Bank Account Totle: {bankAccountName}", fontBody));
        doc.Add(new Paragraph($"Bank Account Number: {bankAccountNumber}", fontBody));
        doc.Add(new Paragraph($"Bank Sort Code: {bankSortCode}", fontBody));
        doc.Add(new Paragraph($"Bank Name: {bankName}", fontBody));
        doc.Add(new Paragraph(" "));

        PdfPTable table = new PdfPTable(10);
        table.WidthPercentage = 100;
        table.SetWidths(new float[] { 20f, 10f, 12f, 10f, 10f, 8f, 8f, 8f, 8f, 10f });

        string[] headers = { "Site Name", "Day", "Date", "BookOn", "BookOff", "Break", "Hours", "Pay Rate", "Travel", "Payment" };
        foreach (var h in headers) table.AddCell(new Phrase(h, fontHeader));

        foreach (var rec in records)
        {
            table.AddCell(new Phrase(rec.AssignmentDetails, fontBody));
            table.AddCell(new Phrase(rec.AttendanceDate.ToString("dddd"), fontBody));
            table.AddCell(new Phrase(rec.AttendanceDate.ToString("yyyy-MM-dd"), fontBody));
            table.AddCell(new Phrase(rec.CheckIn, fontBody));
            table.AddCell(new Phrase(rec.CheckOut, fontBody));
            table.AddCell(new Phrase($"{rec.BreakTime:F2}", fontBody));
            table.AddCell(new Phrase($"{rec.WorkedHours:F2}", fontBody));
            table.AddCell(new Phrase($"£{rec.GuardRate:F2}", fontBody));
            table.AddCell(new Phrase($"£{rec.TravelAllowance:F2}", fontBody));
            table.AddCell(new Phrase($"£{rec.DailyPayment:F2}", fontBody));
        }

        doc.Add(table);
        doc.Add(new Paragraph(" "));

        doc.Add(new Paragraph("PAYROLL SUMMARY", fontHeader));
        doc.Add(new Paragraph($"Total Days: {totalDays}", fontBody));
        doc.Add(new Paragraph($"Total Payment: £{totalPayment:F2}", fontBody));

        doc.Close();
    }


    private void SavePayrollPDF(string filePath, List<GuardPayrollRecord> records, int totalDays, double totalPayment)
    {
        Document doc = new Document(PageSize.A4, 25, 25, 30, 30);
        PdfWriter.GetInstance(doc, new FileStream(filePath, FileMode.Create));
        doc.Open();

        var fontHeader = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 12);
        var fontBody = FontFactory.GetFont(FontFactory.HELVETICA, 9);

        doc.Add(new Paragraph("Payroll Report", fontHeader));
        doc.Add(new Paragraph(DateTime.Now.ToString("f"), fontBody));
        doc.Add(new Paragraph(" ")); // spacer

        // Table with the requested columns (now includes Travel column)
        PdfPTable table = new PdfPTable(10);
        table.WidthPercentage = 100;
        table.SetWidths(new float[] { 20f, 10f, 12f, 10f, 10f, 8f, 8f, 8f, 8f, 10f });

        string[] headers = { "Site", "Day", "Date", "BookOn", "BookOff", "Break", "Hours", "Pay Rate", "Travel", "Payment" };
        foreach (var h in headers)
            table.AddCell(new Phrase(h, fontHeader));

        foreach (var rec in records)
        {
            table.AddCell(new Phrase(rec.AssignmentDetails, fontBody));
            table.AddCell(new Phrase(rec.AttendanceDate.ToString("dddd"), fontBody));
            table.AddCell(new Phrase(rec.AttendanceDate.ToString("yyyy-MM-dd"), fontBody));
            table.AddCell(new Phrase(rec.CheckIn, fontBody));
            table.AddCell(new Phrase(rec.CheckOut, fontBody));
            table.AddCell(new Phrase($"{rec.BreakTime:F2}", fontBody));
            table.AddCell(new Phrase($"{rec.WorkedHours:F2}", fontBody));
            table.AddCell(new Phrase($"£{rec.GuardRate:F2}", fontBody));
            table.AddCell(new Phrase($"£{rec.TravelAllowance:F2}", fontBody)); // <-- ADDED travel allowance cell
            table.AddCell(new Phrase($"£{rec.DailyPayment:F2}", fontBody));
        }

        doc.Add(table);
        doc.Add(new Paragraph(" "));

        // Summary (only the two requested lines)
        doc.Add(new Paragraph("PAYROLL SUMMARY", fontHeader));
        doc.Add(new Paragraph($"Total Days: {totalDays}", fontBody));
        doc.Add(new Paragraph($"Total Payment: £{totalPayment:F2}", fontBody));

        doc.Close();
    }


    // 🗂 Mapping: dropdown index -> guardId
    private Dictionary<int, string> dropdownGuardMap = new Dictionary<int, string>();

    // 🗂 Mapping: guardId -> all their completed job IDs + slot names
    private Dictionary<string, List<(string jobId, string slotName)>> guardCompletedJobsMap = new Dictionary<string, List<(string, string)>>();

    public void FetchCompletedGuards()
    {
        // 🧹 Clear old data
        guardCompletedJobsMap.Clear();
        guardNames.Clear();

        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || !task.Result.Exists)
            {
                Debug.LogWarning("⚠️ No activejobs found");
                return;
            }

            DataSnapshot root = task.Result;

            foreach (DataSnapshot guardSnap in root.Children)
            {
                string guardId = guardSnap.Key;

                foreach (DataSnapshot jobSnap in guardSnap.Children)
                {
                    string jobId = jobSnap.Key;
                    string status = jobSnap.Child("status").Value?.ToString() ?? "";
                    string selectedSlot = jobSnap.Child("selectedSlot").Value?.ToString() ?? "";

                    if (status.Equals("completed", StringComparison.OrdinalIgnoreCase))
                    {
                        string slotName = "";
                        if (!string.IsNullOrEmpty(selectedSlot))
                        {
                            int colonIndex = selectedSlot.IndexOf(":");
                            slotName = (colonIndex > 0) ? selectedSlot.Substring(0, colonIndex).Trim() : selectedSlot;
                        }

                        if (!guardCompletedJobsMap.ContainsKey(guardId))
                            guardCompletedJobsMap[guardId] = new List<(string, string)>();

                        guardCompletedJobsMap[guardId].Add((jobId, slotName));
                    }
                }
            }

            // 🧩 Load all guard names
            foreach (var guardId in guardCompletedJobsMap.Keys)
            {
                dbRef.Child("guardusers").Child(guardId).Child("name").GetValueAsync().ContinueWithOnMainThread(nameTask =>
                {
                    string guardName = nameTask.IsCompleted && nameTask.Result.Exists
                        ? nameTask.Result.Value.ToString()
                        : "Unknown Guard";

                    guardNames[guardName] = guardId;
                });
            }

            Debug.Log($"✅ Loaded {guardNames.Count} guards with completed jobs");
        });
    }

    // 🎯 Called when a guard is selected
    private void OnCompletedGuardsDropdownChanged(int index)
    {
        if (index == 0) return;

        if (dropdownGuardMap.TryGetValue(index, out string guardId))
        {
            Debug.Log($"🖱️ Selected Guard ID: {guardId}");

            if (guardCompletedJobsMap.TryGetValue(guardId, out List<(string jobId, string slotName)> jobs))
            {
                // 🧾 Debug: List all jobs for this guard
                Debug.Log($"📋 Found {jobs.Count} completed job(s) for guard {guardId}:");
                foreach (var (jobId, slotName) in jobs)
                {
                    Debug.Log($"   🏷️ Job ID: {jobId} | Slot: {(string.IsNullOrEmpty(slotName) ? "N/A" : slotName)}");
                }

                // 🔥 Load combined payroll
                LoadGuardPayrollForAllJobsInRange(selectedGuardId, selectedGuardJobs, startDate, endDate);
            }
            else
            {
                Debug.LogWarning($"⚠️ No completed jobs found for guard {guardId}");
            }
        }
        else
        {
            Debug.LogWarning($"⚠️ Guard not found for dropdown index {index}");
        }
    }
    private void OnSearchValueChanged(string input)
    {
        // 🧹 Clear old suggestions
        foreach (var s in activeSuggestions) Destroy(s);
        activeSuggestions.Clear();

        if (string.IsNullOrEmpty(input))
            return;

        // 🔍 Filter guard names
        var filtered = guardNames.Keys
            .Where(name => name.ToLower().Contains(input.ToLower()))
            .OrderBy(name => name)
            .Take(10)
            .ToList();

        foreach (var guardName in filtered)
        {
            GameObject suggestion = Instantiate(suggestionPrefab, suggestionListParent);
            suggestion.GetComponentInChildren<TMP_Text>().text = guardName;

            string guardId = guardNames[guardName];
            suggestion.GetComponent<Button>().onClick.AddListener(() =>
            {
                searchInput.text = guardName;
                selectedGuardId = guardId;

                if (guardCompletedJobsMap.TryGetValue(guardId, out var jobs))
                    selectedGuardJobs = jobs;
                else
                    selectedGuardJobs = new List<(string, string)>();

                ClearSuggestions();
            });

            activeSuggestions.Add(suggestion);
        }
    }
    private void OnShowButtonClicked()
    {
        if (string.IsNullOrEmpty(selectedGuardId))
        {
            Debug.LogWarning("⚠️ Please select a guard first.");
            return;
        }

        if (!DateTime.TryParse(startDateInput.text, out startDate) ||
            !DateTime.TryParse(endDateInput.text, out endDate))
        {
            Debug.LogWarning("⚠️ Invalid date range input.");
            return;
        }

        if (selectedGuardJobs == null || selectedGuardJobs.Count == 0)
        {
            Debug.LogWarning("⚠️ No jobs found for selected guard.");
            return;
        }

        // ✅ Call with saved global start/end date
        LoadGuardPayrollForAllJobsInRange(selectedGuardId, selectedGuardJobs, startDate, endDate);
    }


    private void ClearSuggestions()
    {
        foreach (var s in activeSuggestions) Destroy(s);
        activeSuggestions.Clear();
    }

    private void OnGuardSelected(string guardId)
    {
        Debug.Log($"🧍 Selected Guard ID: {guardId}");

        if (guardCompletedJobsMap.TryGetValue(guardId, out List<(string jobId, string slotName)> jobs))
        {
            Debug.Log($"📋 Found {jobs.Count} completed jobs for guard {guardId}");
            LoadGuardPayrollForAllJobsInRange(selectedGuardId, selectedGuardJobs, startDate, endDate);
        }
        else
        {
            Debug.LogWarning($"⚠️ No completed jobs found for guard {guardId}");
        }
    }

    // 🧾 Load all completed jobs of a single guard
    private void LoadGuardPayrollForAllJobsInRange(string guardId, List<(string jobId, string slotName)> jobs, DateTime startDate, DateTime endDate)
    {
        Debug.Log($"🧮 Loading combined payroll for Guard: {guardId}, Jobs Count: {jobs.Count}");

        // 🧹 Clear old table
        foreach (Transform child in guardPayrollContainer)
            Destroy(child.gameObject);

        cachedPayrollRecords.Clear();

        // 🏷️ Add header row once
        GameObject headerRow = Instantiate(guardPayRowPrefab, guardPayrollContainer);
        GuardRowUI headerUI = headerRow.GetComponent<GuardRowUI>();
        if (headerUI != null)
            headerUI.Setup("Assignment", "Day", "Date", "Book on", "Book off", 0, "Hours", 0, 0, false);

        int jobsProcessed = 0;
        foreach (var (jobId, slotName) in jobs)
        {
            Debug.Log($"🔹 Processing Job {jobId} (Slot: {slotName}) for Guard {guardId}");

            dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
            {
                if (jobTask.IsFaulted)
                {
                    Debug.LogError($"❌ Firebase job fetch failed for JobID: {jobId} | {jobTask.Exception}");
                    return;
                }
                if (!jobTask.IsCompleted)
                {
                    Debug.LogWarning($"⚠️ Job fetch incomplete for JobID: {jobId}");
                    return;
                }

                DataSnapshot jobData = jobTask.Result;
                if (!jobData.Exists)
                {
                    Debug.LogWarning($"⚠️ Job {jobId} not found in DB.");
                    return;
                }

                Debug.Log($"✅ Job {jobId} data found. Fetching details...");

                string assignmentDetails = jobData.Child("assignmentDetails").Value?.ToString() ?? "N/A";
                string eventLocation = jobData.Child("eventLocation").Value?.ToString() ?? "N/A";
                string jobDateStr = jobData.Child("date").Value?.ToString() ?? "N/A";
                string jobEndDateStr = jobData.Child("enddate").Value?.ToString() ?? "N/A";

                string guardRateStr = jobData.Child("guardRate").Value?.ToString() ?? "0";
                double guardRate = double.TryParse(guardRateStr, out double gr) ? gr : 0;
                string breakTimeStr = jobData.Child("breakTime").Value?.ToString() ?? "0";
                double breakTime = double.TryParse(breakTimeStr, out double bt) ? bt : 0.0;

                // Travel Allowance
                double travelAllowance = 0.0;
                if (!string.IsNullOrEmpty(slotName))
                {
                    var slotNode = jobData.Child("timeSlots").Child(slotName);
                    if (slotNode.Exists)
                    {
                        Debug.Log($"🚌 Slot found for {slotName} in job {jobId}");
                        if (slotNode.Child("travelAllowance").Exists)
                        {
                            string travelAllowanceStr = slotNode.Child("travelAllowance").Value?.ToString() ?? "0";
                            double.TryParse(travelAllowanceStr, out travelAllowance);
                        }
                    }
                    else Debug.Log($"🚫 Slot {slotName} not found in job {jobId}");
                }

                Debug.Log($"📄 Job {jobId}: rate={guardRate}, break={breakTime}, travel={travelAllowance}");

                // ✅ Fetch attendance
                Debug.Log($"📥 Fetching attendance for Guard {guardId} → Job {jobId}");
                dbRef.Child("attendance").Child(guardId).Child(jobId).GetValueAsync().ContinueWithOnMainThread(attTask =>
                {
                    if (attTask.IsFaulted)
                    {
                        Debug.LogError($"❌ Attendance fetch failed for Job {jobId}: {attTask.Exception}");
                        return;
                    }
                    if (!attTask.IsCompleted)
                    {
                        Debug.LogWarning($"⚠️ Attendance fetch incomplete for Job {jobId}");
                        return;
                    }

                    DataSnapshot attRoot = attTask.Result;
                    if (!attRoot.Exists)
                    {
                        Debug.Log($"⚠️ No attendance found for Job {jobId}");
                        return;
                    }

                    Debug.Log($"📅 Attendance entries found: {attRoot.ChildrenCount} for Job {jobId}");

                    foreach (DataSnapshot dateSnap in attRoot.Children)
                    {
                        string attendanceDateKey = dateSnap.Key;
                        Debug.Log($"➡️ Processing attendance date: {attendanceDateKey}");

                        if (!DateTime.TryParse(attendanceDateKey, out DateTime attendanceDate))
                        {
                            Debug.LogWarning($"❌ Invalid date format: {attendanceDateKey}");
                            continue;
                        }

                        bool withinRange = true;
                        if (startDate != default && endDate != default)
                        {
                            withinRange = attendanceDate.Date >= startDate.Date && attendanceDate.Date <= endDate.Date;
                        }

                        if (!withinRange)
                        {
                            Debug.Log($"⏩ Skipping {attendanceDateKey}, out of selected range");
                            continue;
                        }

                        // --- Extract attendance data ---
                        string checkInStr = dateSnap.Child("checkIn").Value?.ToString();
                        string checkOutStr = dateSnap.Child("checkOut").Value?.ToString();
                        string workedHoursStr = dateSnap.Child("workedHours").Value?.ToString();

                        double workedHours = double.TryParse(workedHoursStr, out double wh) ? wh : 0;
                        string formattedCheckIn = ExtractTimeOnly(checkInStr);
                        string formattedCheckOut = ExtractTimeOnly(checkOutStr);
                        string weekday = attendanceDate.ToString("ddd");

                        // 💰 Payment logic
                        bool isSpecialDate = specialDates.Contains(attendanceDateKey);
                        double workedHoursVal = GuardRowUI.ParseWorkedHours(workedHoursStr);
                        double basePay = guardRate * workedHoursVal;
                        if (isSpecialDate) basePay *= 1.5;
                        double dailyPayment = basePay + travelAllowance - breakTime;
                        if (dailyPayment < 0) dailyPayment = 0;

                        Debug.Log($"💵 Date {attendanceDateKey}: Hours={workedHoursVal}, Pay={dailyPayment}");

                        // Create row
                        GameObject rowObj = Instantiate(guardPayRowPrefab, guardPayrollContainer);
                        GuardRowUI rowUI = rowObj.GetComponent<GuardRowUI>();
                        if (rowUI != null)
                        {
                            rowUI.Setup(
                                assignmentDetails,
                                weekday,
                                attendanceDateKey,
                                formattedCheckIn ?? "N/A",
                                formattedCheckOut ?? "N/A",
                                breakTime,
                                workedHoursStr,
                                guardRate,
                                travelAllowance,
                                isSpecialDate
                            );
                        }

                        // Save record for totals
                        cachedPayrollRecords.Add(new GuardPayrollRecord
                        {
                            GuardId = guardId,
                            JobId = jobId,
                            AssignmentDetails = assignmentDetails,
                            EventLocation = eventLocation,
                            AttendanceDate = attendanceDate,
                            WorkedHours = workedHoursVal,
                            BreakTime = breakTime,
                            GuardRate = guardRate,
                            TravelAllowance = travelAllowance,
                            IsSpecialDate = isSpecialDate,
                            DailyPayment = dailyPayment,
                            // ✅ Add these two lines 👇
                            CheckIn = formattedCheckIn ?? "N/A",
                            CheckOut = formattedCheckOut ?? "N/A"
                        });
                    }

                    jobsProcessed++;
                    Debug.Log($"✅ Finished Job {jobId}. Total processed so far: {jobsProcessed}/{jobs.Count}");

                    if (jobsProcessed == jobs.Count)
                    {
                        Debug.Log($"🏁 All jobs processed. Showing totals...");
                        ShowCombinedTotals();
                        GuardsTable.SetActive(true);
                    }
                });
            });
        }
    }
    // ✅ Call this after payroll has been loaded
    public void ExportGuardPayrollReport()
    {
        if (cachedPayrollRecords == null || cachedPayrollRecords.Count == 0)
        {
            Debug.LogWarning("⚠️ No payroll records to export!");
            return;
        }

        // Ask user where to save
        string defaultName = $"GuardPayroll_{DateTime.Now:yyyyMMdd_HHmm}";
        string path = StandaloneFileBrowser.SaveFilePanel("Save Guard Payroll Report", "", defaultName, "csv");

        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("❌ Save cancelled by user.");
            return;
        }

        string csvPath = path.EndsWith(".csv") ? path : path + ".csv";
        string pdfPath = Path.ChangeExtension(csvPath, ".pdf");

        Debug.Log("💾 Starting export...");
        SaveGuardPayrollToCSV(csvPath);
        SaveGuardPayrollToPDF(pdfPath);

        Debug.Log($"✅ Export complete!\nCSV: {csvPath}\nPDF: {pdfPath}");
    }

    // 🟢 CSV EXPORT
    private void SaveGuardPayrollToCSV(string filePath)
    {
        StringBuilder csv = new StringBuilder();
        csv.AppendLine("Site Name,Date,Day,Book On,Book Off,Worked Hours,Break,Rate,Allowance,Pay");

        double totalWorked = 0;
        double totalPay = 0;

        foreach (var record in cachedPayrollRecords)
        {
            string line = $"{record.AssignmentDetails}," +
                          $"{record.AttendanceDate:yyyy-MM-dd}," +
                          $"{record.AttendanceDate:ddd}," +
                          $"{record.CheckIn}," +
                          $"{record.CheckOut}," +
                          $"{record.WorkedHours:F2}," +
                          $"{record.BreakTime:F2}," +
                          $"{record.GuardRate:F2}," +
                          $"{record.TravelAllowance:F2}," +
                          $"{record.DailyPayment:F2}";
            csv.AppendLine(line);

            totalWorked += record.WorkedHours;
            totalPay += record.DailyPayment;
        }

        // 🧮 Add summary at the end
        double vat = totalPay * 0.2;
        double grossTotal = totalPay + vat;
        csv.AppendLine();
        csv.AppendLine("----- SUMMARY -----");
        csv.AppendLine($"Total Shifts Found: {cachedPayrollRecords.Count}");
        csv.AppendLine($"Total Hours: {totalWorked:F2}");
        csv.AppendLine($"Total Amount: £{totalPay:F2}");
        csv.AppendLine($"V.A.T (20%): £{vat:F2}");
        csv.AppendLine($"Gross Total: £{grossTotal:F2}");

        File.WriteAllText(filePath, csv.ToString(), Encoding.UTF8);
        Debug.Log($"📄 CSV saved → {filePath}");
    }

    // 🔵 PDF EXPORT
    private void SaveGuardPayrollToPDF(string filePath)
    {
        Document doc = new Document(PageSize.A4, 25, 25, 30, 30);
        PdfWriter.GetInstance(doc, new FileStream(filePath, FileMode.Create));
        doc.Open();

        var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 14);
        var headerFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 10);
        var normalFont = FontFactory.GetFont(FontFactory.HELVETICA, 10);

        Paragraph title = new Paragraph("Guard Payroll Report", titleFont);
        title.Alignment = Element.ALIGN_CENTER;
        doc.Add(title);
        doc.Add(new Paragraph("\n"));

        // Table headers
        PdfPTable table = new PdfPTable(10);
        table.WidthPercentage = 100;
        string[] headers = { "Site Name", "Date", "Day", "BookOn", "BookOff", "Worked", "Break", "Rate", "Allowance", "Pay" };
        foreach (string h in headers)
        {
            PdfPCell cell = new PdfPCell(new Phrase(h, headerFont));
            cell.BackgroundColor = BaseColor.LIGHT_GRAY;
            table.AddCell(cell);
        }

        double totalWorked = 0;
        double totalPay = 0;

        foreach (var record in cachedPayrollRecords)
        {
            table.AddCell(new Phrase(record.AssignmentDetails, normalFont));
            table.AddCell(new Phrase(record.AttendanceDate.ToString("yyyy-MM-dd"), normalFont));
            table.AddCell(new Phrase(record.AttendanceDate.ToString("ddd"), normalFont));
            table.AddCell(new Phrase(record.CheckIn ?? "N/A", normalFont));
            table.AddCell(new Phrase(record.CheckOut ?? "N/A", normalFont));
            table.AddCell(new Phrase($"{record.WorkedHours:F2}", normalFont));
            table.AddCell(new Phrase($"{record.BreakTime:F2}", normalFont));
            table.AddCell(new Phrase($"£{record.GuardRate:F2}", normalFont));
            table.AddCell(new Phrase($"£{record.TravelAllowance:F2}", normalFont));
            table.AddCell(new Phrase($"£{record.DailyPayment:F2}", normalFont));

            totalWorked += record.WorkedHours;
            totalPay += record.DailyPayment;
        }

        doc.Add(table);
        doc.Add(new Paragraph("\n"));

        // 🧮 Summary
        double vat = totalPay * 0.2;
        double grossTotal = totalPay + vat;

        Paragraph summary = new Paragraph("SUMMARY", titleFont);
        summary.SpacingBefore = 10;
        doc.Add(summary);

        doc.Add(new Paragraph($"Total Shifts Found: {cachedPayrollRecords.Count}", normalFont));
        doc.Add(new Paragraph($"Total Hours: {totalWorked:F2}", normalFont));
        doc.Add(new Paragraph($"Total Amount: £{totalPay:F2}", normalFont));
        doc.Add(new Paragraph($"V.A.T (20%): £{vat:F2}", normalFont));
        doc.Add(new Paragraph($"Gross Total: £{grossTotal:F2}", normalFont));

        doc.Close();
        Debug.Log($"📘 PDF saved → {filePath}");
    }

    private string ExtractTimeOnly(string dateTimeStr)
    {
        if (string.IsNullOrEmpty(dateTimeStr))
            return "N/A";

        // Try parse full datetime
        if (DateTime.TryParse(dateTimeStr, out DateTime dt))
        {
            return dt.ToString("h:mm tt"); // e.g. "9:05 AM"
        }

        // Fallback if string format is weird
        string[] parts = dateTimeStr.Split(' ');
        if (parts.Length >= 2)
            return parts[^2] + " " + parts[^1]; // last two segments, e.g. "9:05 AM"

        return dateTimeStr; // fallback raw string
    }

    private void ShowCombinedTotals()
    {
        int totalDays = cachedPayrollRecords.Count;
        double totalWorkedHours = cachedPayrollRecords.Sum(r => r.WorkedHours);
        double totalBreak = cachedPayrollRecords.Sum(r => r.BreakTime);
        double totalPay = cachedPayrollRecords.Sum(r => r.DailyPayment);

        GameObject totalsObj = Instantiate(guardTotalsPrefab, guardPayrollContainer);
        GuardTotalsUI totalsUI = totalsObj.GetComponent<GuardTotalsUI>();
        if (totalsUI != null)
        {
            totalsUI.Setup(
                totalDays,
                totalWorkedHours,
                totalWorkedHours - totalBreak,
                0, 0,                    // skip raw/final distinction if not needed
                totalBreak,               // 🧩 this was missing (6th argument)
                totalPay                  // 🧩 7th argument
            );
        }


        Debug.Log($"✅ Combined Total Payment: {totalPay:F2} across {totalDays} days");
    }



    private DateTime GetLastSunday(int year, int month)
    {
        // Start at the last day of the month
        DateTime dt = new DateTime(year, month, DateTime.DaysInMonth(year, month));

        // Go backwards until Sunday
        while (dt.DayOfWeek != DayOfWeek.Sunday)
            dt = dt.AddDays(-1);

        return dt;
    }




    private double ParseGuardRate(string rateStr)
    {
        if (string.IsNullOrEmpty(rateStr))
            return 0;

        rateStr = rateStr.Trim().ToLower();

        if (rateStr.Contains("hr"))
        {
            // e.g. "1hr"
            string numStr = rateStr.Replace("hr", "").Trim();
            if (double.TryParse(numStr, out double hours))
                return hours; // treat as full £ per hour
        }
        else if (rateStr.Contains("min"))
        {
            // e.g. "15min" → 0.25 hr, "30min" → 0.5 hr
            string numStr = rateStr.Replace("min", "").Trim();
            if (double.TryParse(numStr, out double minutes))
                return minutes / 60.0; // convert to hourly fraction
        }
        else if (double.TryParse(rateStr, out double numeric))
        {
            // Pure number → treat as £ per hour
            return numeric;
        }

        return 0;
    }


    private bool TryBuildSlotForDate(string attendanceDateKey, string timeStartStr, string timeEndStr, out DateTime startDt, out DateTime endDt)
    {
        startDt = DateTime.MinValue;
        endDt = DateTime.MinValue;

        // 1) parse attendanceDateKey first (expected yyyy-MM-dd)
        if (!DateTime.TryParse(attendanceDateKey, out DateTime attendanceDate))
        {
            // try strict format fallback
            if (!DateTime.TryParseExact(attendanceDateKey, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                       System.Globalization.DateTimeStyles.None, out attendanceDate))
                return false;
        }

        // 2) try parsing "yyyy-MM-dd {time}" so we get the right date for slot times
        if (!DateTime.TryParse($"{attendanceDate:yyyy-MM-dd} {timeStartStr}", out startDt))
        {
            // fallback: parse time-only then attach date
            if (DateTime.TryParse(timeStartStr, out DateTime tmpStart))
                startDt = attendanceDate.Date + tmpStart.TimeOfDay;
            else
                return false;
        }

        if (!DateTime.TryParse($"{attendanceDate:yyyy-MM-dd} {timeEndStr}", out endDt))
        {
            if (DateTime.TryParse(timeEndStr, out DateTime tmpEnd))
                endDt = attendanceDate.Date + tmpEnd.TimeOfDay;
            else
                return false;
        }

        // If slot end is same-or-before start, treat as overnight (end next day)
        if (endDt <= startDt)
            endDt = endDt.AddDays(1);

        return true;
    }

    private double ConvertBreakTimeToHours(string breakTimeStr, bool interpretAsMinutes)
    {
        if (string.IsNullOrWhiteSpace(breakTimeStr)) return 0;
        string s = breakTimeStr.Trim().ToLower();

        // handle "53m", "30min", "1:30", "1h", "2.5", etc.
        try
        {
            if (s.EndsWith("min") || s.EndsWith("m"))
            {
                string num = s.TrimEnd('m', 'i', 'n');
                if (double.TryParse(num, out double mins)) return mins / 60.0;
            }

            if (s.EndsWith("h") || s.EndsWith("hr") || s.EndsWith("hrs"))
            {
                string num = s.Replace("hrs", "").Replace("hr", "").Replace("h", "");
                if (double.TryParse(num, out double hrs)) return hrs;
            }

            if (s.Contains(":"))
            {
                var parts = s.Split(':');
                if (parts.Length >= 2 && double.TryParse(parts[0], out double h) && double.TryParse(parts[1], out double m))
                    return h + (m / 60.0);
            }

            // numeric-only fallback:
            if (double.TryParse(s, out double val))
            {
                return interpretAsMinutes ? (val / 60.0) : val; // default: treat numeric as minutes -> convert to hours
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"⚠️ convert breakTime failed for '{breakTimeStr}': {ex}");
        }

        return 0;
    }


    private void OnFilterButtonClicked()
    {
        string startStr = startDateInput.text.Trim();
        string endStr = endDateInput.text.Trim();

        if (!DateTime.TryParse(startStr, out DateTime startDate) ||
            !DateTime.TryParse(endStr, out DateTime endDate))
        {
            Debug.LogWarning("⚠️ Invalid date range input. Please use format YYYY-MM-DD.");
            return;
        }

        filterStartDate = startDate;
        filterEndDate = endDate;

        Debug.Log($"📅 Filtering data between {startDate:yyyy-MM-dd} and {endDate:yyyy-MM-dd}");

        // If you want to refetch attendance globally:
        FetchFilteredAttendanceData(startDate, endDate);
    }

    private void FetchFilteredAttendanceData(DateTime startDate, DateTime endDate)
    {
        dbRef.Child("attendance").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || !task.Result.Exists)
            {
                Debug.Log("⚠️ No attendance data found.");
                return;
            }

            DataSnapshot attendanceRoot = task.Result;
            foreach (DataSnapshot guardSnap in attendanceRoot.Children)
            {
                string guardId = guardSnap.Key;

                foreach (DataSnapshot jobNode in guardSnap.Children)
                {
                    foreach (DataSnapshot dateNode in jobNode.Children)
                    {
                        string dateKey = dateNode.Key;

                        if (DateTime.TryParse(dateKey, out DateTime parsedDate))
                        {
                            if (parsedDate >= startDate && parsedDate <= endDate)
                            {
                                string checkIn = dateNode.Child("checkIn").Value?.ToString() ?? "N/A";
                                string checkOut = dateNode.Child("checkOut").Value?.ToString() ?? "N/A";
                                string workedHours = dateNode.Child("workedHours").Value?.ToString() ?? "N/A";

                                Debug.Log($"✅ {guardId} | {jobNode.Key} | {dateKey} | In: {checkIn} | Out: {checkOut} | Hours: {workedHours}");
                            }
                        }
                    }
                }
            }
        });
    }

    public void FetchClients()
    {
        Debug.Log("📦 Loading clients for autocomplete...");
        dbRef.Child("clients").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || !task.IsCompleted)
            {
                Debug.LogError("❌ Error fetching clients.");
                return;
            }

            DataSnapshot snapshot = task.Result;
            if (!snapshot.Exists)
            {
                Debug.Log("⚠️ No clients found.");
                return;
            }

            clientMap.Clear();
            foreach (DataSnapshot clientSnap in snapshot.Children)
            {
                string clientId = clientSnap.Key;
                string companyName = clientSnap.Child("companyName").Value?.ToString() ?? clientId;
                clientMap[companyName] = clientId;
            }

            Debug.Log($"✅ Loaded {clientMap.Count} clients.");

            clientSearchInput.onValueChanged.RemoveAllListeners();
            clientSearchInput.onValueChanged.AddListener(OnSearchClientValueChanged);
        });
    }

    private void OnClientShowButtonClicked()
    {
        // parse start
        if (DateTime.TryParse(clientStartDateInput.text, out DateTime s))
            clientFilterStartDate = s.Date;
        else
            clientFilterStartDate = null;

        // parse end
        if (DateTime.TryParse(clientEndDateInput.text, out DateTime e))
            clientFilterEndDate = e.Date;
        else
            clientFilterEndDate = null;

        Debug.Log($"📅 Client Date Range Selected: {clientFilterStartDate?.ToString("yyyy-MM-dd") ?? "NONE"} → {clientFilterEndDate?.ToString("yyyy-MM-dd") ?? "NONE"}");

        if (string.IsNullOrEmpty(selectedClientId))
        {
            Debug.LogWarning("⚠️ Please select a client first before showing data.");
            return;
        }

        // refresh the jobs for the currently selected client using the date filters
        FetchJobsForClient(selectedClientId);
    }


    private void OnSearchClientValueChanged(string input)
    {
        // Clear old suggestions
        foreach (Transform child in suggestionclientListParent)
            Destroy(child.gameObject);

        if (string.IsNullOrWhiteSpace(input))
            return;

        string lowerInput = input.ToLower();
        int count = 0;

        foreach (var kvp in clientMap)
        {
            if (kvp.Key.ToLower().Contains(lowerInput))
            {
                string companyName = kvp.Key;
                string companyId = kvp.Value;

                GameObject suggestion = Instantiate(suggestionclientPrefab, suggestionclientListParent);
                suggestion.GetComponentInChildren<TextMeshProUGUI>().text = companyName;

                // ✅ Assign click behavior — DO NOT auto-fetch jobs; wait for Show button
                suggestion.GetComponent<Button>().onClick.AddListener(() =>
                {
                    clientSearchInput.text = companyName;
                    selectedClientId = companyId;
                    ClearClientSuggestions();
                    Debug.Log($"🔎 Client selected (autocomplete): {companyName} (ID: {companyId}) — press Show to load data");
                });

                count++;
                if (count >= 10) break; // limit max suggestions
            }
        }
    }


    private void OnClientSelected(string clientId)
    {
        selectedClientId = clientId;
        Debug.Log($"✅ Selected clientId: {clientId} (via OnClientSelected)");
        FetchJobsForClient(clientId);
    }
    private void ClearClientSuggestions()
    {
        foreach (Transform child in suggestionclientListParent)
            Destroy(child.gameObject);
    }

    private void FetchJobsForClient(string clientId)
    {
        Debug.Log($"📌 Fetching all jobs directly for client: {clientId}");

        jobPanel.SetActive(true);
        InvoicePanel.SetActive(false);

        // 🧹 Clear old job/row UI
        foreach (Transform child in jobRowListParent)
            Destroy(child.gameObject);

        foreach (Transform child in jobListParent)
            Destroy(child.gameObject);

        // ✅ Parse date range from input fields
        if (!DateTime.TryParse(clientStartDateInput.text, out DateTime startDate) ||
            !DateTime.TryParse(clientEndDateInput.text, out DateTime endDate))
        {
            Debug.LogWarning("⚠️ Invalid date range. Please enter valid start and end dates.");
            return;
        }

        clientFilterStartDate = startDate;
        clientFilterEndDate = endDate;

        dbRef.Child("jobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || !task.IsCompleted)
            {
                Debug.LogError("❌ Error fetching jobs.");
                return;
            }

            DataSnapshot jobSnapshot = task.Result;
            if (!jobSnapshot.Exists)
            {
                Debug.Log("⚠️ No jobs found in database.");
                return;
            }

            // Accumulators
            double totalWorkedHours = 0;
            double totalDailyPayment = 0;
            double totalTravelAllowance = 0;
            int totalDaysCounted = 0;

            // counters to know when all nested async work is finished
            int expectedRows = 0;
            int completedRows = 0;

            // For each job that belongs to this client
            foreach (DataSnapshot jobSnap in jobSnapshot.Children)
            {
                string jobId = jobSnap.Key;
                string jobClientId = jobSnap.Child("clientId").Value?.ToString() ?? "";

                if (jobClientId != clientId) continue; // only jobs belonging to this client

                string assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "N/A";
                string clientRateStr = jobSnap.Child("clientRate").Value?.ToString() ?? "0";
                double clientRate = double.TryParse(clientRateStr, out double parsedRate) ? parsedRate : 0;

                Debug.Log($"📋 Processing Job {jobId} ({assignmentDetails}) for client {clientId}");

                // fetch the attendance root once per job (we read full attendance and filter)
                dbRef.Child("attendance").GetValueAsync().ContinueWithOnMainThread(attTask =>
                {
                    if (!attTask.IsCompleted || !attTask.Result.Exists) return;

                    DataSnapshot attendanceRoot = attTask.Result;

                    foreach (DataSnapshot guardSnap in attendanceRoot.Children)
                    {
                        string guardId = guardSnap.Key;

                        foreach (DataSnapshot jobNode in guardSnap.Children)
                        {
                            if (jobNode.Key != jobId) continue;

                            foreach (DataSnapshot dateNode in jobNode.Children)
                            {
                                string dateKey = dateNode.Key;

                                if (!DateTime.TryParse(dateKey, out DateTime parsedDate))
                                    continue;

                                // ✅ Date range filter
                                if (parsedDate < startDate || parsedDate > endDate)
                                {
                                    Debug.Log($"⏭️ Skipped {dateKey} (outside range)");
                                    continue;
                                }

                                // this attendance row will be processed → count it
                                expectedRows++;

                                string checkInRaw = dateNode.Child("checkIn").Value?.ToString() ?? "N/A";
                                string checkOutRaw = dateNode.Child("checkOut").Value?.ToString() ?? "N/A";
                                string workedHours = dateNode.Child("workedHours").Value?.ToString() ?? "0";
                                string checkInTime = ExtractTime(checkInRaw);
                                string checkOutTime = ExtractTime(checkOutRaw);

                                // get guard name
                                dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(guardTask =>
                                {
                                    string guardName = "Unknown Guard";
                                    if (guardTask.IsCompleted && guardTask.Result.Exists)
                                        guardName = guardTask.Result.Child("name").Value?.ToString() ?? "Unknown Guard";

                                    // get activejobs/selectedSlot for guard->job
                                    dbRef.Child("activejobs").Child(guardId).Child(jobId).GetValueAsync().ContinueWithOnMainThread(activeTask =>
                                    {
                                        if (!activeTask.IsCompleted || !activeTask.Result.Exists)
                                        {
                                            // Even if active job/slot is missing, we must still consider this attendance row "completed"
                                            // so increment completedRows and maybe show summary.
                                            completedRows++;
                                            if (completedRows == expectedRows)
                                            {
                                                // show summary below (we'll compute from the accumulators)
                                                double vat = totalDailyPayment * 0.2;
                                                double grossTotal = totalDailyPayment + vat;
                                                GameObject summaryObj = Instantiate(summaryRowPrefab, jobRowListParent);
                                                TextMeshProUGUI summaryText = summaryObj.GetComponentInChildren<TextMeshProUGUI>();
                                                if (summaryText != null)
                                                {
                                                    summaryText.text =
                                                        $"Total Shifts Found: {totalDaysCounted}\n" +
                                                        $"Total Hours: {totalWorkedHours:F2}\n" +
                                                        $"Total Amount: £{totalDailyPayment:F2}\n" +
                                                        $"V.A.T (20%): £{vat:F2}\n" +
                                                        $"Gross Amount: £{grossTotal:F2}";
                                                }
                                                Debug.Log($"✅ Completed: {totalDaysCounted} days, £{totalDailyPayment:F2} total, £{grossTotal:F2} gross.");
                                                InvoicePanel.SetActive(true);
                                            }
                                            return;
                                        }

                                        string selectedSlot = activeTask.Result.Child("selectedSlot").Value?.ToString() ?? "";
                                        string slotKey = selectedSlot.Split(':')[0].Trim();

                                        // fetch slot travelAllowance
                                        dbRef.Child("jobs").Child(jobId).Child("timeSlots").Child(slotKey)
                                            .GetValueAsync().ContinueWithOnMainThread(slotTask =>
                                            {
                                                double travelAllowance = 0;
                                                if (slotTask.IsCompleted && slotTask.Result.Exists)
                                                    double.TryParse(slotTask.Result.Child("travelAllowance").Value?.ToString(), out travelAllowance);

                                                double workedHoursValue = JobRowUI.ParseWorkedHours(workedHours);

                                                // ✅ DST Adjustments
                                                if (IsLastSundayOfMonth(parsedDate, 3))
                                                    workedHoursValue = Math.Max(0, workedHoursValue - 1);
                                                if (IsLastSundayOfMonth(parsedDate, 10))
                                                    workedHoursValue += 1;

                                                double dailyPayment = (workedHoursValue * clientRate) + travelAllowance;

                                                // ✅ Check for special date multiplier
                                                dbRef.Child("specialdates").Child(dateKey).GetValueAsync().ContinueWithOnMainThread(specialTask =>
                                                {
                                                    if (specialTask.IsCompleted && specialTask.Result.Exists &&
                                                        specialTask.Result.Value?.ToString().ToLower() == "true")
                                                    {
                                                        dailyPayment = (workedHoursValue * clientRate * 2) + travelAllowance;
                                                    }

                                                    // ✅ Add totals
                                                    totalWorkedHours += workedHoursValue;
                                                    totalDailyPayment += dailyPayment;
                                                    totalTravelAllowance += travelAllowance;
                                                    totalDaysCounted++;

                                                    // ✅ Instantiate UI row
                                                    GameObject rowObj = Instantiate(jobRowPrefab, jobRowListParent);
                                                    JobRowUI row = rowObj.GetComponent<JobRowUI>();
                                                    if (row != null)
                                                    {
                                                        string dayStr = parsedDate.ToString("ddd");
                                                        row.Setup(
                                                            assignmentDetails,
                                                            guardName,
                                                            dayStr,
                                                            dateKey,
                                                            checkInTime,
                                                            checkOutTime,
                                                            workedHours,
                                                            clientRate,
                                                            travelAllowance,
                                                            dailyPayment
                                                        );
                                                    }

                                                    // mark this attendance row as completed
                                                    completedRows++;

                                                    // If all expected rows completed → show summary
                                                    if (completedRows == expectedRows)
                                                    {
                                                        double vat = totalDailyPayment * 0.2;
                                                        double grossTotal = totalDailyPayment + vat;

                                                        GameObject summaryObj = Instantiate(summaryRowPrefab, jobRowListParent);
                                                        TextMeshProUGUI summaryText = summaryObj.GetComponentInChildren<TextMeshProUGUI>();
                                                        if (summaryText != null)
                                                        {
                                                            summaryText.text =
                                                                $"Total Shifts Found: {totalDaysCounted}\n" +
                                                                $"Total Hours: {totalWorkedHours:F2}\n" +
                                                                $"Total Amount: £{totalDailyPayment:F2}\n" +
                                                                $"V.A.T (20%): £{vat:F2}\n" +
                                                                $"Gross Amount: £{grossTotal:F2}";
                                                        }

                                                        Debug.Log($"✅ Completed: {totalDaysCounted} days, £{totalDailyPayment:F2} total, £{grossTotal:F2} gross.");
                                                        InvoicePanel.SetActive(true);
                                                    }
                                                });
                                            });
                                    });
                                });
                            }
                        }
                    }
                });
            }

            // If we found zero expected rows, still show the InvoicePanel with a message
            // (do this at the end of job processing; runs on main thread because ContinueWithOnMainThread earlier)
            StartCoroutine(CheckIfNoResultsAfterDelay());
        });
    }

    private IEnumerator CheckIfNoResultsAfterDelay()
    {
        // Wait a bit to allow async Firebase queries to complete
        yield return new WaitForSeconds(2f);

        // If no rows were ever created, show message
        if (jobRowListParent.childCount == 0)
        {
            Debug.Log("ℹ️ No attendance rows matched the selected date range.");
            GameObject summaryObj = Instantiate(summaryRowPrefab, jobRowListParent);
            TextMeshProUGUI summaryText = summaryObj.GetComponentInChildren<TextMeshProUGUI>();
            if (summaryText != null)
                summaryText.text = "No shifts found for the selected date range.";
            InvoicePanel.SetActive(true);
        }
    }

    private bool IsLastSundayOfMonth(DateTime date, int month)
    {
        if (date.Month != month)
            return false;

        // find last day of the month
        DateTime lastDay = new DateTime(date.Year, month, DateTime.DaysInMonth(date.Year, month));

        // step back until Sunday
        while (lastDay.DayOfWeek != DayOfWeek.Sunday)
            lastDay = lastDay.AddDays(-1);

        return date.Date == lastDay.Date;
    }


    private string ExtractTime(string dateTimeStr)
    {
        if (string.IsNullOrEmpty(dateTimeStr) || dateTimeStr == "N/A")
            return "N/A";

        // Try parsing
        if (DateTime.TryParse(dateTimeStr, out DateTime dt))
            return dt.ToString("hh:mm tt"); // 12-hour format with AM/PM

        // Fallback: try splitting (if stored as "YYYY-MM-DD hh:mm AM/PM")
        string[] parts = dateTimeStr.Split(' ');
        if (parts.Length >= 3)
            return parts[1] + " " + parts[2]; // hh:mm + AM/PM

        return dateTimeStr; // fallback return
    }

    private double CalculateDuration(string start, string end)
    {
        try
        {
            DateTime startTime = DateTime.Parse(start);
            DateTime endTime = DateTime.Parse(end);

            // Handle overnight shifts (e.g. 9 PM → 6 AM next day)
            if (endTime <= startTime)
                endTime = endTime.AddDays(1);

            TimeSpan diff = endTime - startTime;
            return Math.Round(diff.TotalHours, 2); // duration in hours
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"⚠️ Failed to calculate duration for Start: {start}, End: {end}. Error: {ex.Message}");
            return 0;
        }
    }
    public void ExportClientReport()
    {
        // 🧾 Gather all job rows
        List<JobRowUI> jobRows = new List<JobRowUI>(jobRowListParent.GetComponentsInChildren<JobRowUI>());

        // 🔍 Find the summary prefab (the last instantiated one)
        TextMeshProUGUI summaryText = null;
        foreach (Transform child in jobRowListParent)
        {
            if (child.name.Contains("Summary") || child.GetComponentInChildren<TextMeshProUGUI>() != null)
            {
                // If it’s the last TMP under jobRowListParent (bottom row)
                summaryText = child.GetComponentInChildren<TextMeshProUGUI>();
            }
        }

        if (jobRows.Count == 0 && summaryText == null)
        {
            Debug.LogWarning("⚠️ Nothing to export — no job rows or summary found!");
            return;
        }

        string summaryData = summaryText != null ? summaryText.text : "No summary data.";

        // 💾 Ask user for file name and path
        string defaultName = $"ClientReport_{DateTime.Now:yyyyMMdd_HHmm}";
        string path = StandaloneFileBrowser.SaveFilePanel("Save Report", "", defaultName, "csv");

        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("❌ Save cancelled.");
            return;
        }

        string csvPath = path.EndsWith(".csv") ? path : path + ".csv";
        string pdfPath = Path.ChangeExtension(csvPath, ".pdf");

        // ✅ Save both
        SaveToCSV(jobRows, summaryData, csvPath);
        SaveToPDF(jobRows, summaryData, pdfPath);

        Debug.Log($"✅ Export completed: \nCSV: {csvPath}\nPDF: {pdfPath}");
    }

    private void SaveToCSV(List<JobRowUI> jobRows, string summaryData, string filePath)
    {
        StringBuilder csv = new StringBuilder();
        csv.AppendLine("Assignment,Guard,Day,Date,Check-In,Check-Out,Worked Hours,Rate,Travel Allowance,Daily Payment");

        foreach (var row in jobRows)
        {
            string line = $"{row.assignmentText.text}," +
                          $"{row.guardNameText.text}," +
                          $"{row.dayText.text}," +
                          $"{row.attendanceDateText.text}," +
                          $"{row.checkInText.text}," +
                          $"{row.checkOutText.text}," +
                          $"{row.workedHoursText.text}," +
                          $"{row.rateText.text}," +
                          $"{row.travelAllowanceText.text}," +
                          $"{row.dailyPaymentText.text}";
            csv.AppendLine(line);
        }

        csv.AppendLine();
        csv.AppendLine("----- SUMMARY -----");
        csv.AppendLine(summaryData.Replace("<b>", "").Replace("</b>", ""));

        File.WriteAllText(filePath, csv.ToString(), Encoding.UTF8);
        Debug.Log($"💾 CSV saved → {filePath}");
    }

    private void SaveToPDF(List<JobRowUI> jobRows, string summaryData, string filePath)
    {
        Document doc = new Document(PageSize.A4, 30, 30, 30, 30);
        PdfWriter.GetInstance(doc, new FileStream(filePath, FileMode.Create));
        doc.Open();

        var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 14);
        var headerFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 10);
        var normalFont = FontFactory.GetFont(FontFactory.HELVETICA, 10);

        // 🧾 Title
        Paragraph title = new Paragraph("Client Job Report", titleFont);
        title.Alignment = Element.ALIGN_CENTER;
        doc.Add(title);
        doc.Add(new Paragraph("\n"));

        // 📊 Table
        PdfPTable table = new PdfPTable(10);
        table.WidthPercentage = 100;
        string[] headers = { "Assignment", "Guard", "Day", "Date", "Check-In", "Check-Out", "Worked", "Rate", "Travel", "Payment" };

        foreach (string header in headers)
        {
            PdfPCell cell = new PdfPCell(new Phrase(header, headerFont));
            cell.BackgroundColor = BaseColor.LIGHT_GRAY;
            table.AddCell(cell);
        }

        foreach (var row in jobRows)
        {
            table.AddCell(new Phrase(row.assignmentText.text, normalFont));
            table.AddCell(new Phrase(row.guardNameText.text, normalFont));
            table.AddCell(new Phrase(row.dayText.text, normalFont));
            table.AddCell(new Phrase(row.attendanceDateText.text, normalFont));
            table.AddCell(new Phrase(row.checkInText.text, normalFont));
            table.AddCell(new Phrase(row.checkOutText.text, normalFont));
            table.AddCell(new Phrase(row.workedHoursText.text, normalFont));
            table.AddCell(new Phrase(row.rateText.text, normalFont));
            table.AddCell(new Phrase(row.travelAllowanceText.text, normalFont));
            table.AddCell(new Phrase(row.dailyPaymentText.text, normalFont));
        }

        doc.Add(table);
        doc.Add(new Paragraph("\n"));

        // 📈 Add Summary Block
        doc.Add(new Paragraph("Summary:", titleFont));
        doc.Add(new Paragraph(summaryData.Replace("<b>", "").Replace("</b>", ""), normalFont));

        doc.Close();
        Debug.Log($"📘 PDF saved → {filePath}");
    }



}
[System.Serializable]
public class AttendanceRecord
{
    public string assignmentDetails;
    public string guardName;
    public string dayStr;
    public string dateKey;
    public string checkInTime;
    public string checkOutTime;
    public string workedHours;
    public double clientRate;
    public double travelAllowance;
    public double dailyPayment;
}
public class GuardPayrollRecord
{
    public string GuardId;
    public string GuardName;
    public string JobId;
    public string AssignmentDetails;
    public string EventLocation;
    public DateTime AttendanceDate;
    public string CheckIn;
    public string CheckOut;
    public double WorkedHours;
    public double BreakTime;
    public double GuardRate;
    public double TravelAllowance;
    public bool IsSpecialDate;
    public double DailyPayment;
}


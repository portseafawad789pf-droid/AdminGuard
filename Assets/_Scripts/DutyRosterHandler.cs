using UnityEngine;
using UnityEngine.UI;
using UI.Dates;
using System;
using Firebase.Database;
using Firebase.Extensions;
using System.Runtime.Remoting;
using SFB; 
using iTextSharp.text;
using iTextSharp.text.pdf;
using System.IO;
using TMPro;
using System.Collections.Generic;

public class DutyRosterHandler : MonoBehaviour
{
    [Header("UI References")]
    public DatePicker_DateRange dateRangePicker;  // assign in Inspector
    public Button saveButton;                     // assign in Inspector

    private DateTime? lastFromDate = null;
    private DateTime? lastToDate = null;
    private DatabaseReference db;
    [Header("UI Output")]
    public Transform resultsContainer;   // assign panel with HorizontalLayoutGroup
    public GameObject infoTextPrefab;    // assign prefab with TMP_Text
    public Button exportButton;

    void Start()
    {
        db = FirebaseDatabase.DefaultInstance.RootReference;

        if (saveButton != null)
        {
            saveButton.onClick.AddListener(OnSaveClicked);
        }
        if (exportButton != null)
            exportButton.onClick.AddListener(ExportAllResults);
    }

    private void OnSaveClicked()
    {
        if (dateRangePicker == null) return;

        DateTime? fromDate = dateRangePicker.Ref_DatePicker_From.SelectedDate;
        DateTime? toDate = dateRangePicker.Ref_DatePicker_To.SelectedDate;

        lastFromDate = fromDate;
        lastToDate = toDate;

        db.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                foreach (var guardNode in task.Result.Children) // loop guardIds
                {
                    string guardId = guardNode.Key;

                    foreach (var job in guardNode.Children) // loop jobIds
                    {
                        string jobId = job.Key;
                        string rawDateStr = job.Child("date").Value?.ToString();
                        string status = job.Child("status").Value?.ToString();
                        string slot = job.Child("selectedSlot").Value?.ToString();

                        string dateStr = CleanDate(rawDateStr);
                        if (string.IsNullOrEmpty(dateStr)) continue;

                        DateTime jobDate;
                        bool parsed = DateTime.TryParse(dateStr, out jobDate);

                        if (!parsed)
                        {
                            parsed = DateTime.TryParseExact(
                                dateStr,
                                "yyyy-MM-dd",
                                System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.None,
                                out jobDate
                            );
                        }

                        if (parsed)
                        {
                            bool inRange = (!fromDate.HasValue || jobDate >= fromDate.Value) &&
                                           (!toDate.HasValue || jobDate <= toDate.Value);

                            if (inRange && status != null && status.ToLower() == "awarded")
                            {
                                string cleanedSlot = slot;

                                // ✅ Remove "SlotX: " prefix
                                int colonIndex = cleanedSlot.IndexOf(':');
                                if (colonIndex >= 0 && colonIndex + 1 < cleanedSlot.Length)
                                {
                                    cleanedSlot = cleanedSlot.Substring(colonIndex + 1).Trim();
                                }

                                // ✅ Remove "(Persons...)" part if exists
                                int personsIndex = cleanedSlot.IndexOf("(Persons");
                                if (personsIndex > 0)
                                {
                                    cleanedSlot = cleanedSlot.Substring(0, personsIndex).Trim();
                                }

                                // Now cleanedSlot contains only "1 AM - 1 AM"
                                Debug.Log($"🏆 MATCH → Guard: {guardId} | Job: {jobId} → Date: {jobDate:yyyy-MM-dd} | Status: {status} | Slot: {cleanedSlot}");
                                // Create local variables to hold data
                                string slotInfo =
                                        $"Date: {jobDate:yyyy-MM-dd}\n" +
                                        $"Slot: {cleanedSlot}";
                                string jobInfo = "";
                                string guardInfo = "";
                                string clientInfo = "";

                                // Fetch Job Data
                                db.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
                                {
                                    if (jobTask.IsCompleted && jobTask.Result.Exists)
                                    {
                                        var jobSnap = jobTask.Result;
                                        string jobTitle = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "N/A";
                                        string jobLocation = jobSnap.Child("eventLocation").Value?.ToString() ?? "N/A";
                                        string jobPostcode = jobSnap.Child("postcode").Value?.ToString() ?? "N/A";

                                        string clientId = jobSnap.Child("clientId").Value?.ToString() ?? "";
                                        Debug.Log($"🟦 ClientId from jobSnap: {clientId}");
                                        jobInfo =
                                            $"Job Title: {jobTitle}\n" +
                                            $"Job PostCode: {jobPostcode}\n" +
                                            $"Job Location: {jobLocation}\n";

                                        // 🔹 If clientId exists, fetch client info
                                        if (!string.IsNullOrEmpty(clientId))
                                        {
                                            db.Child("clients").Child(clientId).GetValueAsync().ContinueWithOnMainThread(clientTask =>
                                            {
                                                if (clientTask.IsCompleted && clientTask.Result.Exists)
                                                {
                                                    string companyName = clientTask.Result.Child("companyName").Value?.ToString() ?? "N/A";
                                                    Debug.Log($"🏢 Client Company: {companyName}");
                                                   //clientInfo =
                                                   //               $"Company Name: {companyName}";
                                                }
                                                else
                                                {
                                                    Debug.LogWarning($"⚠️ Client data not found for ClientId: {clientId}");
                                                }
                                            });
                                        }
                                        else
                                        {
                                            Debug.LogWarning("⚠️ No clientId found in job data.");
                                        }
                                    }

                                    // 🔹 Fetch Guard Data
                                    db.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(guardTask =>
                                    {
                                        if (guardTask.IsCompleted && guardTask.Result.Exists)
                                        {
                                            var guardSnap = guardTask.Result;
                                            string guardName = guardSnap.Child("name").Value?.ToString() ?? "N/A";
                                            string guardPhone = guardSnap.Child("contactNumber").Value?.ToString() ?? "N/A";
                                            string guardEmail = guardSnap.Child("email").Value?.ToString() ?? "N/A";

                                            guardInfo =
                                                $"Guard: {guardName}\n" +
                                                $"Phone: {guardPhone}";
                                                //$"Email: {guardEmail}\n";

                                            // ✅ Now add everything in one prefab
                                            AddResultItem(guardInfo, jobInfo, slotInfo, clientInfo);
                                        }
                                    });
                                });
                            }

                        }
                    }
                }
            }
        });
    }

    /// <summary>
    /// Cleans up hidden unicode characters that break DateTime parsing.
    /// </summary>
    private string CleanDate(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        return raw.Trim()
                  .Replace("\u200B", "") // zero-width space
                  .Replace("\u200C", "") // zero-width non-joiner
                  .Replace("\u200D", "") // zero-width joiner
                  .Replace("\uFEFF", ""); // byte order mark
    }
    private void AddResultItem(string guardText, string jobText, string slotText, string clientInfo)
    {
        if (infoTextPrefab == null || resultsContainer == null) return;

        GameObject newItem = Instantiate(infoTextPrefab, resultsContainer);

        // Find children by name
        TMPro.TextMeshProUGUI[] texts = newItem.GetComponentsInChildren<TMPro.TextMeshProUGUI>();

        foreach (var t in texts)
        {
            if (t.name == "GuardText") t.text = guardText;
            else if (t.name == "JobText") t.text = jobText;
            else if (t.name == "SlotText") t.text = slotText;
            else if (t.name == "clienttext") t.text = clientInfo;
        }
    }
    // 📌 Export ALL prefabs data to CSV + PDF
    public void ExportAllResults()
    {
        if (resultsContainer == null || resultsContainer.childCount == 0)
        {
            Debug.LogWarning("⚠️ No results to export!");
            return;
        }

        // ✅ Ask user where to save
        string defaultName = "DutyRosterReport";
        string path = StandaloneFileBrowser.SaveFilePanel("Save Report", "", defaultName, "csv");

        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("❌ Save cancelled");
            return;
        }

        // Ensure base name (without extension)
        string basePath = Path.ChangeExtension(path, null);
        string csvPath = basePath + ".csv";
        string pdfPath = basePath + ".pdf";

        Debug.Log($"💾 Saving CSV to: {csvPath}");
        Debug.Log($"💾 Saving PDF to: {pdfPath}");

        // ---------------- Collect & Sort ----------------
        var allRows = new List<(DateTime? date, string client, string job, string guard, string slot)>();

        foreach (Transform child in resultsContainer)
        {
            string client = GetTextByName(child, "clienttext");
            string job = GetTextByName(child, "JobText");
            string guard = GetTextByName(child, "GuardText");
            string slot = GetTextByName(child, "SlotText");

            // extract date from SlotText
            DateTime? parsedDate = null;
            string dateStr = "";

            if (!string.IsNullOrEmpty(slot))
            {
                // expect format: "Date: yyyy-MM-dd\nSlot: ..."
                var lines = slot.Split('\n');
                foreach (var line in lines)
                {
                    if (line.StartsWith("Date:"))
                    {
                        dateStr = line.Replace("Date:", "").Trim();
                        if (DateTime.TryParse(dateStr, out DateTime dt))
                            parsedDate = dt;
                    }
                }
            }

            allRows.Add((parsedDate, client, job, guard, slot));
        }

        // ✅ Sort ascending by date
        allRows.Sort((a, b) =>
        {
            if (a.date.HasValue && b.date.HasValue)
                return a.date.Value.CompareTo(b.date.Value);
            else if (a.date.HasValue) return -1;
            else if (b.date.HasValue) return 1;
            return 0;
        });

        // ---------------- CSV ----------------
        using (StreamWriter writer = new StreamWriter(csvPath, false))
        {
            writer.WriteLine("Date,Client,Job,Guard,Slot");

            foreach (var row in allRows)
            {
                string dateStr = row.date.HasValue ? row.date.Value.ToString("yyyy-MM-dd") : "";
                writer.WriteLine($"\"{dateStr}\",\"{row.client}\",\"{row.job}\",\"{row.guard}\",\"{row.slot}\"");
            }
        }
        Debug.Log("✅ CSV Export Completed!");

        // ---------------- PDF ----------------
        Document doc = new Document(PageSize.A4, 20f, 20f, 20f, 20f); // ✅ Portrait with margins
        PdfWriter.GetInstance(doc, new FileStream(pdfPath, FileMode.Create));
        doc.Open();

        doc.Add(new Paragraph("📊 Duty Roster Report", FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 16)));
        doc.Add(new Paragraph($"Date Exported: {DateTime.Now:yyyy-MM-dd HH:mm}\n\n"));

        PdfPTable table = new PdfPTable(5);
        table.WidthPercentage = 100;
        // Adjust widths for portrait (narrower page than landscape)
        table.SetWidths(new float[] { 15f, 20f, 25f, 20f, 20f });

        string[] headers = { "Date", "Client", "Job", "Guard", "Slot" };
        foreach (string header in headers)
        {
            PdfPCell cell = new PdfPCell(new Phrase(header, FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 11)));
            cell.BackgroundColor = BaseColor.LIGHT_GRAY;
            cell.HorizontalAlignment = Element.ALIGN_CENTER;
            table.AddCell(cell);
        }

        foreach (var row in allRows)
        {
            string dateStr = row.date.HasValue ? row.date.Value.ToString("yyyy-MM-dd") : "";

            // ✅ Clean slot text properly
            string cleanedSlot = row.slot;
            if (!string.IsNullOrEmpty(cleanedSlot))
            {
                // Split into lines and remove any that start with "Date:"
                string[] lines = cleanedSlot.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                List<string> keepLines = new List<string>();

                foreach (var line in lines)
                {
                    if (!line.TrimStart().StartsWith("Date:")) // ❌ skip date line
                        keepLines.Add(line.Trim());
                }

                cleanedSlot = string.Join("\n", keepLines);
            }

            table.AddCell(dateStr);
            table.AddCell(row.client);
            table.AddCell(row.job);
            table.AddCell(row.guard);
            table.AddCell(cleanedSlot); // ✅ now shows "Slot: 1 AM - 1 AM"
        }



        doc.Add(table);
        doc.Close();

        Debug.Log("✅ PDF Export Completed!");

    }


    // 🔎 Helper: get TMP text by child object name
    private string GetTextByName(Transform parent, string childName)
    {
        foreach (var tmp in parent.GetComponentsInChildren<TextMeshProUGUI>())
        {
            if (tmp.name == childName)
                return tmp.text;
        }
        return "";
    }

}

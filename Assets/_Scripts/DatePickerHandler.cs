using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.IO;
using UI.Dates;
using iTextSharp.text;
using iTextSharp.text.pdf;

public class LegacyDatePickerHandler : MonoBehaviour
{
    public DatePicker_DateRange dateRangePicker;   // assign in Inspector
    public GameObject attendanceContainer;         // container holding prefabs
    public Button saveButton;                      // assign in Inspector
    public Button showButton;                      // ✅ new show button

    private DateTime? lastFromDate = null;
    private DateTime? lastToDate = null;

    void Start()
    {
        if (saveButton != null)
        {
            saveButton.onClick.AddListener(SaveFilteredData);
            Debug.Log("✅ Save Button listener added.");
        }
        if (showButton != null)
        {
            showButton.onClick.AddListener(OnShowClicked);
            Debug.Log("✅ Show Button listener added.");
        }
        else
        {
            Debug.LogWarning("⚠️ Save Button is not assigned!");
        }
    }
    void OnShowClicked()
    {
        Debug.Log("🔄 Show button clicked → refreshing prefabs...");
        FilterPrefabsByDateRange(lastFromDate, lastToDate);
    }

    
    void Update()
    {
        try
        {
            if (dateRangePicker == null) return;

            DateTime? fromDate = dateRangePicker.Ref_DatePicker_From.SelectedDate;
            DateTime? toDate = dateRangePicker.Ref_DatePicker_To.SelectedDate;

            if (fromDate != lastFromDate || toDate != lastToDate)
            {
                lastFromDate = fromDate;
                lastToDate = toDate;

                string fromStr = fromDate.HasValue ? fromDate.Value.ToString("dd MMMM yyyy") : "❌ Not Selected";
                string toStr = toDate.HasValue ? toDate.Value.ToString("dd MMMM yyyy") : "❌ Not Selected";

                Debug.Log($"📅 Date Range Selected → From: {fromStr} | To: {toStr}");

                FilterPrefabsByDateRange(fromDate, toDate);
            }
        }
        catch (FormatException)
        {
            // Ignore invalid format errors at startup
        }
    }

    void FilterPrefabsByDateRange(DateTime? fromDate, DateTime? toDate)
    {
        if (attendanceContainer == null) return;

        foreach (Transform prefab in attendanceContainer.transform)
        {
            Transform text4 = prefab.Find("Text4");
            if (text4 != null)
            {
                TextMeshProUGUI tmpDate = text4.GetComponent<TextMeshProUGUI>();
                if (tmpDate != null)
                {
                    DateTime prefabDate;
                    if (DateTime.TryParse(tmpDate.text, out prefabDate))
                    {
                        bool inRange = (!fromDate.HasValue || prefabDate >= fromDate.Value) &&
                                       (!toDate.HasValue || prefabDate <= toDate.Value);

                        if (inRange)
                        {
                            Debug.Log($"✅ Prefab [{prefab.name}] Date {prefabDate:yyyy-MM-dd} is in range.");

                            // Debug first 5 TMP texts inside prefab
                            int count = 0;
                            foreach (TextMeshProUGUI tmp in prefab.GetComponentsInChildren<TextMeshProUGUI>())
                            {
                                Debug.Log($"📝 {prefab.name} → {tmp.name}: {tmp.text}");
                                count++;
                                if (count >= 5) break;
                            }
                        }
                        else
                        {
                            Debug.Log($"❌ Prefab [{prefab.name}] Date {prefabDate:yyyy-MM-dd} is OUT of range.");
                        }
                    }
                }
            }
        }
    }

    void SaveFilteredData()
    {
        if (attendanceContainer == null)
        {
            Debug.LogWarning("⚠️ Attendance container is not assigned!");
            return;
        }

        DateTime? fromDate = lastFromDate;
        DateTime? toDate = lastToDate;

        // ✅ Ask user where to save (without extension yet)
        string defaultName = "FilteredAttendance";
        string path = SFB.StandaloneFileBrowser.SaveFilePanel("Save Report", "", defaultName, "csv");

        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("❌ Save cancelled");
            return;
        }

        // Ensure base name (without extension)
        string basePath = Path.ChangeExtension(path, null);

        string csvPath = basePath + ".csv";
        string pdfPath = basePath + ".pdf";

        Debug.Log($"💾 Saving CSV data to: {csvPath}");
        Debug.Log($"💾 Saving PDF data to: {pdfPath}");

        // ---------------- CSV SAVE ----------------
        using (StreamWriter writer = new StreamWriter(csvPath, false))
        {
            writer.WriteLine("S.No,Date,Checkin Time,Checkout Time,Status,Rating");

            int serialNo = 1;

            foreach (Transform prefab in attendanceContainer.transform)
            {
                Transform text4 = prefab.Find("Text4");
                if (text4 != null)
                {
                    TextMeshProUGUI tmpDate = text4.GetComponent<TextMeshProUGUI>();
                    if (tmpDate != null)
                    {
                        DateTime prefabDate;
                        if (DateTime.TryParse(tmpDate.text, out prefabDate))
                        {
                            bool inRange = (!fromDate.HasValue || prefabDate >= fromDate.Value) &&
                                           (!toDate.HasValue || prefabDate <= toDate.Value);

                            if (inRange)
                            {
                                string[] texts = new string[5];
                                int count = 0;
                                foreach (TextMeshProUGUI tmp in prefab.GetComponentsInChildren<TextMeshProUGUI>())
                                {
                                    texts[count] = tmp.text.Replace(",", " "); // avoid CSV issues
                                    count++;
                                    if (count >= 5) break;
                                }

                                // Reordered: Text2, Text1, Text3, Text4, Text5
                                // Parse times safely
                                string checkIn = ExtractTime(texts[0]);
                                string checkOut = ExtractTime(texts[2]);

                                // Map status
                                string status = texts[3]?.Trim().ToLower() == "true" ? "Late In" : "On Time";

                                writer.WriteLine($"{serialNo},{texts[1]},{checkIn},{checkOut},{status},{texts[4]}");

                                serialNo++;
                            }
                        }
                    }
                }
            }
        }
        Debug.Log("✅ CSV Save Completed!");

        // ---------------- PDF SAVE ----------------
        Document doc = new Document(PageSize.A4);
        PdfWriter.GetInstance(doc, new FileStream(pdfPath, FileMode.Create));
        doc.Open();

        doc.Add(new Paragraph("📊 Filtered Attendance Report"));
        doc.Add(new Paragraph($"Date Exported: {DateTime.Now:yyyy-MM-dd HH:mm}\n\n"));

        PdfPTable table = new PdfPTable(6);
        table.WidthPercentage = 100;

        string[] headers = { "S.No", "Date", "Checkin Time", "Checkout Time", "Status", "Rating" };
        foreach (string header in headers)
        {
            PdfPCell cell = new PdfPCell(new Phrase(header));
            cell.BackgroundColor = BaseColor.LIGHT_GRAY;
            table.AddCell(cell);
        }

        int pdfSerialNo = 1;

        foreach (Transform prefab in attendanceContainer.transform)
        {
            Transform text4 = prefab.Find("Text4");
            if (text4 != null)
            {
                TextMeshProUGUI tmpDate = text4.GetComponent<TextMeshProUGUI>();
                if (tmpDate != null)
                {
                    DateTime prefabDate;
                    if (DateTime.TryParse(tmpDate.text, out prefabDate))
                    {
                        bool inRange = (!fromDate.HasValue || prefabDate >= fromDate.Value) &&
                                       (!toDate.HasValue || prefabDate <= toDate.Value);

                        if (inRange)
                        {
                            string[] texts = new string[5];
                            int count = 0;
                            foreach (TextMeshProUGUI tmp in prefab.GetComponentsInChildren<TextMeshProUGUI>())
                            {
                                texts[count] = tmp.text;
                                count++;
                                if (count >= 5) break;
                            }

                            table.AddCell(pdfSerialNo.ToString());   // S.No
                            string checkIn = ExtractTime(texts[0]);
                            string checkOut = ExtractTime(texts[2]);
                            string status = texts[3]?.Trim().ToLower() == "true" ? "Late In" : "On Time";

                            table.AddCell(texts[1] ?? "");   // Date
                            table.AddCell(checkIn);          // Checkin Time (only time)
                            table.AddCell(checkOut);         // Checkout Time (only time)
                            table.AddCell(status);           // Status mapped
                            table.AddCell(texts[4] ?? "");   // Rating
                            pdfSerialNo++;
                        }
                    }
                }
            }
        }
        doc.Add(table);
        doc.Close();
        Debug.Log("✅ PDF Save Completed!");
    }
    private string ExtractTime(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";

        // Try to parse as DateTime
        DateTime dt;
        if (DateTime.TryParse(input, out dt))
            return dt.ToString("hh:mm tt"); // e.g. 02:56 PM

        // If parsing fails, fallback → just return original
        return input;
    }

}

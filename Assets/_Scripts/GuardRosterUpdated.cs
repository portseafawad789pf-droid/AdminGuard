using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using iTextSharp.text;
using iTextSharp.text.pdf;
using SFB;

public class GuardRosterUpdated : MonoBehaviour
{
    [Header("UI")]
    public Transform weeklyRosterContainer;
    public GameObject rowPrefab;
    public GameObject dutyPrefab;
    public GameObject togglePanel;
    public Button confirmButton;
    public Button exportButton;

    [Header("Week Navigation Buttons")]
    public Button prevWeekBtn;
    public Button nextWeekBtn;
    public Button currentWeekBtn;

    // Toggles
    public Toggle guardNameToggle;
    public Toggle siteToggle;
    public Toggle postCodeToggle;
    public Toggle assignmentToggle;
    public Toggle startDateToggle;
    public Toggle endDateToggle;
    public Toggle contactToggle;
    public Toggle siaNumberToggle;
    public Toggle dayToggle;
    public Toggle slotToggle;

    private List<GuardDutyRow> flatDuties = new List<GuardDutyRow>();
    private List<string> selectedColumns = new List<string>();

    private DatabaseReference dbRef;
    private DateTime currentWeekStart;
    [Header("Date Range Export")]
    public TMP_InputField startDateInput;
    public TMP_InputField endDateInput;
    [Header("🧍 Guard Info Panel")]
    public GameObject guardInfoPanel;

    [Header("🧾 Text References")]
    public TMP_Text forenameText;
    public TMP_Text middleNameText;
    public TMP_Text surnameText;
    public TMP_Text contactNumberText;
    public TMP_Text emailText;
    public TMP_Text genderText;
    public TMP_Text nextOfKinText;
    public TMP_Text nextOfKinContactText;
    public TMP_Text relationshipText;

    [Header("🪪 SIA License Info")]
    public TMP_Text siaNumberText;
    public TMP_Text siaTypeText;
    public TMP_Text siaExpiryText;

    [Header("❌ Close Button")]
    public Button closeButton;


    private void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        // set current week first so listeners use the correct base
        currentWeekStart = GetMondayOfWeek(DateTime.Now);
        Debug.Log($"[Start] currentWeekStart initialized to {currentWeekStart:yyyy-MM-dd}");

        if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirmToggles);

        // Week navigation — null-safe wiring and with logging.
        if (prevWeekBtn != null)
        {
            prevWeekBtn.onClick.AddListener(() =>
            {
                DateTime newStart = currentWeekStart.AddDays(-7);
                Debug.Log($"[PrevBtn] Clicked. currentWeekStart={currentWeekStart:yyyy-MM-dd} -> newStart={newStart:yyyy-MM-dd}");
                LoadRoster(newStart);
            });
        }
        else Debug.LogWarning("[Start] prevWeekBtn is NULL in inspector.");

        if (nextWeekBtn != null)
        {
            nextWeekBtn.onClick.AddListener(() =>
            {
                DateTime newStart = currentWeekStart.AddDays(7);
                Debug.Log($"[NextBtn] Clicked. currentWeekStart={currentWeekStart:yyyy-MM-dd} -> newStart={newStart:yyyy-MM-dd}");
                LoadRoster(newStart);
            });
        }
        else Debug.LogWarning("[Start] nextWeekBtn is NULL in inspector.");

        if (currentWeekBtn != null)
        {
            currentWeekBtn.onClick.AddListener(() =>
            {
                DateTime newStart = GetMondayOfWeek(DateTime.Now);
                Debug.Log($"[CurrentBtn] Clicked. resetting to {newStart:yyyy-MM-dd}");
                LoadRoster(newStart);
            });
        }
        else Debug.LogWarning("[Start] currentWeekBtn is NULL in inspector.");
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseGuardPanel);
    }
    private DateTime? ParseDateInput(TMP_InputField input)
    {
        if (input == null || string.IsNullOrWhiteSpace(input.text)) return null;

        if (DateTime.TryParse(input.text, out DateTime parsed))
            return parsed.Date;

        Debug.LogWarning($"[ParseDateInput] Could not parse date from input: {input.text}");
        return null;
    }

    public void StartGuardRoaster()
    {
            DateTime newStart = GetMondayOfWeek(DateTime.Now);
            Debug.Log($"[CurrentBtn] Clicked. resetting to {newStart:yyyy-MM-dd}");
            LoadRoster(newStart);
    }

    private DateTime GetMondayOfWeek(DateTime date)
    {
        int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
        return date.AddDays(-1 * diff).Date;
    }

    private void LoadRoster(DateTime weekStart)
    {
        currentWeekStart = weekStart;

        // ----- CLEAR OLD UI -----
        for (int i = weeklyRosterContainer.childCount - 1; i >= 0; i--)
            Destroy(weeklyRosterContainer.GetChild(i).gameObject);
        flatDuties.Clear();

        // ----- CREATE HEADER ROW -----
        GameObject headerGO = Instantiate(rowPrefab, weeklyRosterContainer);
        headerGO.name = "HeaderRow";

        var guardHeader = headerGO.transform.Find("GuardText")?.GetComponent<TMP_Text>();
        var siteHeader = headerGO.transform.Find("SiteText")?.GetComponent<TMP_Text>();
        if (guardHeader != null) guardHeader.text = "GUARD";
        if (siteHeader != null) siteHeader.text = "SITE / ASSIGNMENT";

        for (int dayIdx = 0; dayIdx < 7; dayIdx++)
        {
            DateTime day = weekStart.AddDays(dayIdx);
            Transform dayTransform = headerGO.transform.Find($"Day{dayIdx}");
            if (dayTransform != null)
            {
                TMP_Text dayTmp = dayTransform.GetComponent<TMP_Text>() ?? dayTransform.GetComponentInChildren<TMP_Text>();
                if (dayTmp != null)
                    dayTmp.text = day.ToString("ddd, dd MMM");
            }
        }

        // ----- FETCH ACTIVE JOBS -----
        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.Result == null || !task.Result.Exists) return;

            foreach (DataSnapshot guardNode in task.Result.Children) // guardId
            {
                string guardId = guardNode.Key;

                foreach (DataSnapshot jobNode in guardNode.Children) // jobId
                {
                    string jobId = jobNode.Key;
                    string status = jobNode.Child("status")?.Value?.ToString() ?? "N/A";

                    if (status != "awarded" && status != "completed") continue;

                    string selectedSlot = jobNode.Child("selectedSlot")?.Value?.ToString() ?? "N/A";

                    string cleanSlot = selectedSlot;

                    // Remove the "SlotX:" prefix if it exists
                    int colonIndex = cleanSlot.IndexOf(':');
                    if (colonIndex >= 0)
                        cleanSlot = cleanSlot.Substring(colonIndex + 1).Trim();

                    // Remove "(Persons...)" if present
                    int personsIndex = cleanSlot.IndexOf("(Persons");
                    if (personsIndex >= 0)
                        cleanSlot = cleanSlot.Substring(0, personsIndex).Trim();


                    // Fetch job details
                    dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jTask =>
                    {
                        if (!jTask.IsCompleted || jTask.Result == null || !jTask.Result.Exists) return;

                        DataSnapshot jobSnap = jTask.Result;
                        string assignment = jobSnap.Child("assignmentDetails")?.Value?.ToString() ?? "N/A";
                        string siteName = jobSnap.Child("eventLocation")?.Value?.ToString() ?? "N/A";
                        string postCode = jobSnap.Child("postcode")?.Value?.ToString() ?? "N/A";

                        string startStr = jobSnap.Child("date")?.Value?.ToString();
                        string endStr = jobSnap.Child("enddate")?.Value?.ToString();
                        DateTime startDate = DateTime.TryParse(startStr, out var sDate) ? sDate : DateTime.Today;
                        DateTime endDate = DateTime.TryParse(endStr, out var eDate) ? eDate : DateTime.Today;

                        // Fetch guard info
                        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(gTask =>
                        {
                            if (!gTask.IsCompleted || gTask.Result == null || !gTask.Result.Exists) return;

                            DataSnapshot guardSnap = gTask.Result;
                            string guardName = guardSnap.Child("name")?.Value?.ToString();
                            string contactNumber = guardSnap.Child("contactNumber")?.Value?.ToString() ?? "N/A";

                            List<SIALicense> licenses = new List<SIALicense>();
                            if (guardSnap.Child("siaLicenses").Exists)
                            {
                                foreach (DataSnapshot licSnap in guardSnap.Child("siaLicenses").Children)
                                {
                                    licenses.Add(new SIALicense
                                    {
                                        number = licSnap.Child("number")?.Value?.ToString() ?? "N/A",
                                        type = licSnap.Child("type")?.Value?.ToString() ?? "N/A",
                                        expiry = licSnap.Child("expiry")?.Value?.ToString() ?? "N/A",
                                        liclink = licSnap.Child("liclink")?.Value?.ToString() ?? ""
                                    });
                                }
                            }

                            // 🔹 Group row by guard only
                            string rowKey = guardName;
                            Transform row = weeklyRosterContainer.Find(rowKey);

                            // Create row only once
                            if (row == null)
                            {
                                GameObject rowGO = Instantiate(rowPrefab, weeklyRosterContainer);
                                rowGO.name = rowKey;
                                row = rowGO.transform;

                                // 🧍 GUARD BUTTON
                                var guardBtn = row.Find("GuardText")?.GetComponent<Button>();
                                var guardText = row.Find("GuardText")?.GetComponent<TMP_Text>();

                                if (guardText != null)
                                    guardText.text = guardName;

                                if (guardBtn != null)
                                {
                                    guardBtn.onClick.RemoveAllListeners();
                                    guardBtn.onClick.AddListener(() =>
                                    {
                                        ShowGuardInfo(guardName, guardId);
                                    });
                                }
                                else
                                {
                                    Debug.LogWarning("⚠️ Guard button not found in row prefab!");
                                }


                                // No need to repeat site/assignment at row level
                                var siteText = row.Find("SiteText")?.GetComponent<TMP_Text>();
                                if (siteText != null) siteText.text = "";
                            }

                            // Now loop through week days and place duty prefabs in Day cells
                            for (int d = 0; d < 7; d++)
                            {
                                DateTime day = weekStart.AddDays(d);
                                if (day.Date < startDate.Date || day.Date > endDate.Date) continue;

                                // Add to flat duties
                                flatDuties.Add(new GuardDutyRow
                                {
                                    guardName = guardName,
                                    siteName = siteName,
                                    postCode = postCode,
                                    assignment = assignment,
                                    startDate = startDate,
                                    endDate = endDate,
                                    jobNode = jobId,
                                    contactNumber = contactNumber,
                                    licenses = licenses,
                                    slot = cleanSlot,
                                    day = day
                                });

                                // 🆕 Instantiate dutyPrefab inside the correct day cell
                                Transform dayCell = row.Find($"Day{d}");
                                if (dayCell == null) continue;

                                GameObject dutyGO = Instantiate(dutyPrefab, dayCell);
                                dutyGO.name = $"Duty_{guardName}_{day:yyyyMMdd}";

                                // 🔹 Slot text → only the slot (e.g. 9AM - 6PM)
                                var slotText = dutyGO.transform.Find("SlotText")?.GetComponent<TMP_Text>();
                                if (slotText != null)
                                    slotText.text = cleanSlot;

                                // 🔹 Site name text → just the site
                                var siteNameText = dutyGO.transform.Find("SiteNameText")?.GetComponent<TMP_Text>();
                                if (siteNameText != null)
                                    siteNameText.text = siteName;

                            }
                        });
                    });
                }
            }
        });
    }
    public void ShowGuardInfo(string guardName, string guardId)
    {
        Debug.Log($"🧍 GuardText clicked for Guard: {guardName} | GuardID: {guardId}");

        FirebaseDatabase.DefaultInstance
            .GetReference("guardusers")
            .Child(guardId)
            .GetValueAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)
                {
                    Debug.LogError($"❌ Failed to fetch guard data: {task.Exception}");
                    return;
                }

                if (!task.Result.Exists)
                {
                    Debug.LogWarning($"⚠️ No guard data found for ID: {guardId}");
                    return;
                }

                DataSnapshot snap = task.Result;

                // 🧾 Basic Info
                string forename = snap.Child("forename").Value?.ToString() ?? "N/A";
                string middleName = snap.Child("middleName").Value?.ToString() ?? "N/A";
                string surname = snap.Child("surname").Value?.ToString() ?? "N/A";
                string contactNumber = snap.Child("contactNumber").Value?.ToString() ?? "N/A";
                string email = snap.Child("email").Value?.ToString() ?? "N/A";
                string gender = snap.Child("gender").Value?.ToString() ?? "N/A";
                string nextOfKin = snap.Child("nextOfKin").Value?.ToString() ?? "N/A";
                string nextOfKinContact = snap.Child("nextOfKinContact").Value?.ToString() ?? "N/A";
                string relationship = snap.Child("relationship").Value?.ToString() ?? "N/A";

                // 🪪 SIA License (index 0)
                DataSnapshot siaSnap = snap.Child("siaLicenses").Child("0");
                string siaNumber = siaSnap.Child("number").Value?.ToString() ?? "N/A";
                string siaType = siaSnap.Child("type").Value?.ToString() ?? "N/A";
                string siaExpiry = siaSnap.Child("expiry").Value?.ToString() ?? "N/A";
                string siaLink = siaSnap.Child("liclink").Value?.ToString() ?? "N/A";

                // 🧠 Log for debug
                Debug.Log($"👮 GUARD INFO:\n" +
                          $"• Forename: {forename}\n" +
                          $"• Middle Name: {middleName}\n" +
                          $"• Surname: {surname}\n" +
                          $"• Contact: {contactNumber}\n" +
                          $"• Email: {email}\n" +
                          $"• Gender: {gender}\n" +
                          $"• Next of Kin: {nextOfKin}\n" +
                          $"• Next of Kin Contact: {nextOfKinContact}\n" +
                          $"• Relationship: {relationship}\n\n" +
                          $"🪪 SIA LICENSE INFO:\n" +
                          $"• Number: {siaNumber}\n" +
                          $"• Type: {siaType}\n" +
                          $"• Expiry: {siaExpiry}\n" +
                          $"• Link: {siaLink}");

                // 🖥️ Show Panel and Fill Texts
                if (guardInfoPanel != null) guardInfoPanel.SetActive(true);

                if (forenameText != null) forenameText.text = $"Forename: {forename}";
                if (middleNameText != null) middleNameText.text = $"Middle Name: {middleName}";
                if (surnameText != null) surnameText.text = $"Surname: {surname}";
                if (contactNumberText != null) contactNumberText.text = $"Contact: {contactNumber}";
                if (emailText != null) emailText.text = $"Email: {email}";
                if (genderText != null) genderText.text = $"Gender: {gender}";
                if (nextOfKinText != null) nextOfKinText.text = $"Next of Kin: {nextOfKin}";
                if (nextOfKinContactText != null) nextOfKinContactText.text = $"Next of Kin Contact: {nextOfKinContact}";
                if (relationshipText != null) relationshipText.text = $"Relationship: {relationship}";

                if (siaNumberText != null) siaNumberText.text = $"SIA Number: {siaNumber}";
                if (siaTypeText != null) siaTypeText.text = $"SIA Type: {siaType}";
                if (siaExpiryText != null) siaExpiryText.text = $"Expiry: {siaExpiry}";
            });
    }

    public void CloseGuardPanel()
    {
        if (guardInfoPanel != null)
            guardInfoPanel.SetActive(false);

        // 🧹 Reset texts
        if (forenameText != null) forenameText.text = "";
        if (middleNameText != null) middleNameText.text = "";
        if (surnameText != null) surnameText.text = "";
        if (contactNumberText != null) contactNumberText.text = "";
        if (emailText != null) emailText.text = "";
        if (genderText != null) genderText.text = "";
        if (nextOfKinText != null) nextOfKinText.text = "";
        if (nextOfKinContactText != null) nextOfKinContactText.text = "";
        if (relationshipText != null) relationshipText.text = "";
        if (siaNumberText != null) siaNumberText.text = "";
        if (siaTypeText != null) siaTypeText.text = "";
        if (siaExpiryText != null) siaExpiryText.text = "";

        Debug.Log("🧹 Guard info panel closed and reset.");
    }



    private void OnConfirmToggles()
    {
        selectedColumns.Clear();

        if (guardNameToggle != null && guardNameToggle.isOn) selectedColumns.Add("GUARD_NAME");
        if (siteToggle != null && siteToggle.isOn) selectedColumns.Add("SITE");
        if (postCodeToggle != null && postCodeToggle.isOn) selectedColumns.Add("POSTCODE");
        if (assignmentToggle != null && assignmentToggle.isOn) selectedColumns.Add("ASSIGNMENT");
        if (startDateToggle != null && startDateToggle.isOn) selectedColumns.Add("START_DATE");
        if (endDateToggle != null && endDateToggle.isOn) selectedColumns.Add("END_DATE");
        if (contactToggle != null && contactToggle.isOn) selectedColumns.Add("CONTACT");
        if (siaNumberToggle != null && siaNumberToggle.isOn) selectedColumns.Add("SIA_NUMBER");
        if (dayToggle != null && dayToggle.isOn) selectedColumns.Add("DAY");
        if (slotToggle != null && slotToggle.isOn) selectedColumns.Add("SLOT");


        Debug.Log($"[OnConfirmToggles] Selected columns: {string.Join(", ", selectedColumns)}");

        if (togglePanel != null) togglePanel.SetActive(false);
        // auto export
        OnExportClicked();
    }

    private void OnExportClicked()
    {
        DateTime? startDate = ParseDateInput(startDateInput);
        DateTime? endDate = ParseDateInput(endDateInput);

        if (!startDate.HasValue || !endDate.HasValue)
        {
            Debug.LogWarning("[OnExportClicked] Please enter a valid start and end date.");
            return;
        }

        if (endDate.Value < startDate.Value)
        {
            Debug.LogWarning("[OnExportClicked] End date cannot be before start date.");
            return;
        }

        Debug.Log($"[OnExportClicked] Exporting duties from {startDate:dd MMM yyyy} to {endDate:dd MMM yyyy}");

        LoadDutiesInRange(startDate.Value, endDate.Value, (filteredDuties) =>
        {
            if (filteredDuties.Count == 0)
            {
                Debug.LogWarning("[OnExportClicked] No duties found in the selected range.");
                return;
            }

            string rangeLabel = $"{startDate:ddMMMyyyy}_to_{endDate:ddMMMyyyy}";

            // 🔹 Ask user once for base filename (default .csv, but we’ll use it for both)
            string chosenPath = StandaloneFileBrowser.SaveFilePanel(
                "Save Guard Roster Export",
                "",
                $"GuardRoster_{rangeLabel}",
                "csv"
            );

            if (string.IsNullOrEmpty(chosenPath))
            {
                Debug.Log("❌ Export cancelled by user");
                return;
            }

            // 🔹 Build both file paths
            string basePath = Path.ChangeExtension(chosenPath, null);
            string csvPath = basePath + ".csv";
            string pdfPath = basePath + ".pdf";

            // 🔹 Save both
            SaveRosterToCSV(csvPath, filteredDuties);
            Debug.Log($"[OnExportClicked] Saved CSV → {csvPath}");

            SaveRosterToPDF(pdfPath, filteredDuties);
            Debug.Log($"[OnExportClicked] Saved PDF → {pdfPath}");

            Debug.Log("✅ Export Completed!");
        });
    }



    private void SaveRosterToCSV(string filePath, List<GuardDutyRow> duties)
    {
        using (var sw = new StreamWriter(filePath))
        {
            sw.WriteLine(string.Join(",", selectedColumns));

            foreach (var duty in duties)
            {
                var row = new List<string>();
                foreach (var col in selectedColumns)
                {
                    string val = col switch
                    {
                        "GUARD_NAME" => duty.guardName ?? "",
                        "SITE" => duty.siteName ?? "",
                        "POSTCODE" => duty.postCode ?? "",
                        "ASSIGNMENT" => duty.assignment ?? "",
                        "START_DATE" => duty.startDate.ToString("dd MMM yyyy"),
                        "END_DATE" => duty.endDate.ToString("dd MMM yyyy"),
                        "CONTACT" => duty.contactNumber ?? "",
                        "SIA_NUMBER" => duty.licenses != null && duty.licenses.Count > 0 ? duty.licenses[0].number : "N/A",
                        "DAY" => duty.day.ToString("ddd dd MMM"),
                        "SLOT" => duty.slot ?? "",
                        _ => ""
                    };
                    if (val.Contains(",") || val.Contains("\"") || val.Contains("\n"))
                        val = $"\"{val.Replace("\"", "\"\"")}\"";
                    row.Add(val);
                }
                sw.WriteLine(string.Join(",", row));
            }
        }
        Debug.Log($"[SaveRosterToCSV] Wrote CSV to {filePath}");
    }


    private void SaveRosterToPDF(string filePath, List<GuardDutyRow> duties)
    {
        using (FileStream fs = new FileStream(filePath, FileMode.Create))
        using (Document doc = new Document(PageSize.A4.Rotate(), 10, 10, 10, 10))
        {
            PdfWriter writer = PdfWriter.GetInstance(doc, fs);
            doc.Open();

            iTextSharp.text.Font headerFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8);
            iTextSharp.text.Font cellFont = FontFactory.GetFont(FontFactory.HELVETICA, 7);

            PdfPTable table = new PdfPTable(selectedColumns.Count);
            table.WidthPercentage = 100;

            foreach (string h in selectedColumns)
            {
                var cell = new PdfPCell(new Phrase(h, headerFont));
                cell.BackgroundColor = new BaseColor(230, 230, 230);
                table.AddCell(cell);
            }

            foreach (var duty in duties)
            {
                foreach (var col in selectedColumns)
                {
                    string val = col switch
                    {
                        "GUARD_NAME" => duty.guardName ?? "",
                        "SITE" => duty.siteName ?? "",
                        "POSTCODE" => duty.postCode ?? "",
                        "ASSIGNMENT" => duty.assignment ?? "",
                        "START_DATE" => duty.startDate.ToString("dd MMM yyyy"),
                        "END_DATE" => duty.endDate.ToString("dd MMM yyyy"),
                        "CONTACT" => duty.contactNumber ?? "",
                        "SIA_NUMBER" => duty.licenses != null && duty.licenses.Count > 0 ? duty.licenses[0].number : "N/A",
                        "DAY" => duty.day.ToString("ddd dd MMM"),
                        "SLOT" => duty.slot ?? "",
                        _ => ""
                    };
                    table.AddCell(new Phrase(val, cellFont));
                }
            }

            doc.Add(table);
            doc.Close();
        }
        Debug.Log($"[SaveRosterToPDF] Wrote PDF to {filePath}");
    }
    private void LoadDutiesInRange(DateTime startDate, DateTime endDate, Action<List<GuardDutyRow>> onComplete)
    {
        List<GuardDutyRow> dutiesInRange = new List<GuardDutyRow>();

        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.Result == null || !task.Result.Exists)
            {
                Debug.LogWarning("[LoadDutiesInRange] No active jobs found.");
                onComplete?.Invoke(dutiesInRange);
                return;
            }

            int pending = 0;
            foreach (DataSnapshot guardNode in task.Result.Children)
            {
                string guardId = guardNode.Key;

                foreach (DataSnapshot jobNode in guardNode.Children)
                {
                    string jobId = jobNode.Key;
                    string status = jobNode.Child("status")?.Value?.ToString() ?? "N/A";

                    if (status != "awarded" && status != "completed") continue;

                    string selectedSlot = jobNode.Child("selectedSlot")?.Value?.ToString() ?? "N/A";
                    string cleanSlot = selectedSlot;

                    int colonIndex = cleanSlot.IndexOf(':');
                    if (colonIndex >= 0) cleanSlot = cleanSlot.Substring(colonIndex + 1).Trim();
                    int personsIndex = cleanSlot.IndexOf("(Persons");
                    if (personsIndex >= 0) cleanSlot = cleanSlot.Substring(0, personsIndex).Trim();

                    pending++;
                    dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jTask =>
                    {
                        if (!jTask.IsCompleted || jTask.Result == null || !jTask.Result.Exists)
                        {
                            if (--pending == 0) onComplete?.Invoke(dutiesInRange);
                            return;
                        }

                        DataSnapshot jobSnap = jTask.Result;
                        string assignment = jobSnap.Child("assignmentDetails")?.Value?.ToString() ?? "N/A";
                        string siteName = jobSnap.Child("eventLocation")?.Value?.ToString() ?? "N/A";
                        string postCode = jobSnap.Child("postcode")?.Value?.ToString() ?? "N/A";

                        string startStr = jobSnap.Child("date")?.Value?.ToString();
                        string endStr = jobSnap.Child("enddate")?.Value?.ToString();
                        DateTime jobStart = DateTime.TryParse(startStr, out var sDate) ? sDate : DateTime.Today;
                        DateTime jobEnd = DateTime.TryParse(endStr, out var eDate) ? eDate : DateTime.Today;

                        // ✅ Only include if overlaps with selected range
                        if (jobEnd.Date < startDate.Date || jobStart.Date > endDate.Date)
                        {
                            if (--pending == 0) onComplete?.Invoke(dutiesInRange);
                            return;
                        }

                        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(gTask =>
                        {
                            if (!gTask.IsCompleted || gTask.Result == null || !gTask.Result.Exists)
                            {
                                if (--pending == 0) onComplete?.Invoke(dutiesInRange);
                                return;
                            }

                            DataSnapshot guardSnap = gTask.Result;
                            string guardName = guardSnap.Child("name")?.Value?.ToString();
                            string contactNumber = guardSnap.Child("contactNumber")?.Value?.ToString() ?? "N/A";

                            List<SIALicense> licenses = new List<SIALicense>();
                            if (guardSnap.Child("siaLicenses").Exists)
                            {
                                foreach (DataSnapshot licSnap in guardSnap.Child("siaLicenses").Children)
                                {
                                    licenses.Add(new SIALicense
                                    {
                                        number = licSnap.Child("number")?.Value?.ToString() ?? "N/A",
                                        type = licSnap.Child("type")?.Value?.ToString() ?? "N/A",
                                        expiry = licSnap.Child("expiry")?.Value?.ToString() ?? "N/A",
                                        liclink = licSnap.Child("liclink")?.Value?.ToString() ?? ""
                                    });
                                }
                            }

                            // Loop through days within job duration
                            for (DateTime d = jobStart.Date; d <= jobEnd.Date; d = d.AddDays(1))
                            {
                                if (d.Date < startDate.Date || d.Date > endDate.Date) continue;

                                dutiesInRange.Add(new GuardDutyRow
                                {
                                    guardName = guardName,
                                    siteName = siteName,
                                    postCode = postCode,
                                    assignment = assignment,
                                    startDate = jobStart,
                                    endDate = jobEnd,
                                    jobNode = jobId,
                                    contactNumber = contactNumber,
                                    licenses = licenses,
                                    slot = cleanSlot,
                                    day = d
                                });
                            }

                            if (--pending == 0) onComplete?.Invoke(dutiesInRange);
                        });
                    });
                }
            }

            if (pending == 0) onComplete?.Invoke(dutiesInRange);
        });
    }

}

[Serializable]
public class GuardDutyRow
{
    public string guardName;
    public string siteName;
    public string postCode;
    public string assignment;
    public DateTime startDate;
    public DateTime endDate;
    public string jobNode;
    public string contactNumber;
    public List<SIALicense> licenses = new List<SIALicense>();
    public string slot;
    public DateTime day;
}

[Serializable]
public class SIALicense
{
    public string number;
    public string type;
    public string expiry;
    public string liclink;
}

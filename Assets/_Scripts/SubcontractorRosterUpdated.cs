using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System;
using System.Collections.Generic;

public class SubcontractorRosterUpdated : MonoBehaviour
{
    [Header("UI")]
    public Transform weeklyRosterContainer;
    public GameObject rowPrefab;
    public GameObject dutyPrefab;

    [Header("Week Navigation Buttons")]
    public Button prevWeekBtn;
    public Button nextWeekBtn;
    public Button currentWeekBtn;

    [Header("Custom Date Range Filter")]
    public TMP_InputField startDateInput; // yyyy-MM-dd
    public TMP_InputField endDateInput;   // yyyy-MM-dd
    public Button fetchByDateBtn;

    private DatabaseReference dbRef;
    private DateTime currentWeekStart;
    [Header("🪪 Subcontractor Info Panel")]
    public GameObject subcontractorInfoPanel;
    public TMP_Text nameText;
    public TMP_Text contactText;
    public TMP_Text vatText;
    public TMP_Text payableRateText;
    public Button closeBtn;

    private void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        currentWeekStart = GetMondayOfWeek(DateTime.Now);

        if (prevWeekBtn != null) prevWeekBtn.onClick.AddListener(() => LoadRoster(currentWeekStart.AddDays(-7), currentWeekStart.AddDays(-1)));
        if (nextWeekBtn != null) nextWeekBtn.onClick.AddListener(() => LoadRoster(currentWeekStart.AddDays(7), currentWeekStart.AddDays(13)));
        if (currentWeekBtn != null) currentWeekBtn.onClick.AddListener(() =>
        {
            DateTime monday = GetMondayOfWeek(DateTime.Now);
            LoadRoster(monday, monday.AddDays(6));
        });

        if (fetchByDateBtn != null) fetchByDateBtn.onClick.AddListener(OnFetchByDateRange);
    }

    public void StartRoaster()
    {
        DateTime monday = GetMondayOfWeek(DateTime.Now);
        LoadRoster(monday, monday.AddDays(6));
    }

    private DateTime GetMondayOfWeek(DateTime date)
    {
        int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
        return date.AddDays(-1 * diff).Date;
    }

    private void OnFetchByDateRange()
    {
        if (!DateTime.TryParse(startDateInput.text.Trim(), out DateTime startDate))
        {
            Debug.LogError("❌ Invalid start date format! Use yyyy-MM-dd");
            return;
        }
        if (!DateTime.TryParse(endDateInput.text.Trim(), out DateTime endDate))
        {
            Debug.LogError("❌ Invalid end date format! Use yyyy-MM-dd");
            return;
        }
        if (endDate < startDate)
        {
            Debug.LogError("⚠️ End date cannot be before start date.");
            return;
        }

        Debug.Log($"📅 Fetching subcontractor roster from {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}");

        dbRef.Child("subcontractors").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.Result == null || !task.Result.Exists)
            {
                Debug.LogWarning("⚠️ No subcontractors found.");
                return;
            }

            foreach (DataSnapshot subNode in task.Result.Children)
            {
                string subcontractorId = subNode.Key;
                string subcontractorName = subNode.Child("subcontractorId")?.Value?.ToString() ?? "N/A";

                if (!subNode.Child("guards").Exists) continue;

                foreach (DataSnapshot guardEntry in subNode.Child("guards").Children)
                {
                    string guardId = guardEntry.Value?.ToString();
                    if (string.IsNullOrEmpty(guardId)) continue;

                    // Get this guard’s active jobs
                    dbRef.Child("activejobs").Child(guardId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
                    {
                        if (!jobTask.IsCompleted || jobTask.Result == null || !jobTask.Result.Exists) return;

                        foreach (DataSnapshot jobNode in jobTask.Result.Children)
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

                            // Get job details
                            dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jTask =>
                            {
                                if (!jTask.IsCompleted || jTask.Result == null || !jTask.Result.Exists) return;

                                DataSnapshot jobSnap = jTask.Result;
                                string assignment = jobSnap.Child("assignmentDetails")?.Value?.ToString() ?? "N/A";
                                string siteName = jobSnap.Child("eventLocation")?.Value?.ToString() ?? "N/A";

                                string startStr = jobSnap.Child("date")?.Value?.ToString();
                                string endStr = jobSnap.Child("enddate")?.Value?.ToString();
                                DateTime jobStart = DateTime.TryParse(startStr, out var sDate) ? sDate : DateTime.Today;
                                DateTime jobEnd = DateTime.TryParse(endStr, out var eDate) ? eDate : DateTime.Today;

                                // Check if job is inside filter range
                                if (jobEnd < startDate || jobStart > endDate) return;

                                // Get guard info
                                dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(gTask =>
                                {
                                    if (!gTask.IsCompleted || gTask.Result == null || !gTask.Result.Exists) return;

                                    string guardName = gTask.Result.Child("name")?.Value?.ToString() ?? "N/A";

                                    // ✅ Just Debug (no UI spawn)
                                    Debug.Log($"👷 Sub: {subcontractorName} | Guard: {guardName} | Site: {siteName} | " +
                                              $"{assignment} | Slot: {cleanSlot} | " +
                                              $"📅 {jobStart:yyyy-MM-dd} → {jobEnd:yyyy-MM-dd}");
                                });
                            });
                        }
                    });
                }
            }
        });
    }



    /// <summary>
    /// Main loader – now works for ANY date interval (week or custom)
    /// </summary>
    private void LoadRoster(DateTime startDate, DateTime endDate)
    {
        // Save current "weekStart" for week navigation consistency
        currentWeekStart = startDate;

        // Clear old UI
        for (int i = weeklyRosterContainer.childCount - 1; i >= 0; i--)
            Destroy(weeklyRosterContainer.GetChild(i).gameObject);

        // Header row
        GameObject headerGO = Instantiate(rowPrefab, weeklyRosterContainer);
        headerGO.name = "HeaderRow";
        var guardHeader = headerGO.transform.Find("GuardText")?.GetComponent<TMP_Text>();
        var siteHeader = headerGO.transform.Find("SiteText")?.GetComponent<TMP_Text>();
        if (guardHeader != null) guardHeader.text = "SUBCONTRACTOR";
        if (siteHeader != null) siteHeader.text = "SITE";

        // Dynamically set column headers based on interval length
        TimeSpan span = endDate - startDate;
        int totalDays = span.Days + 1;
        for (int d = 0; d < totalDays; d++)
        {
            DateTime day = startDate.AddDays(d);
            Transform dayTransform = headerGO.transform.Find($"Day{d}");
            if (dayTransform == null) continue;

            TMP_Text dayTmp = dayTransform.GetComponent<TMP_Text>() ?? dayTransform.GetComponentInChildren<TMP_Text>();
            if (dayTmp != null) dayTmp.text = day.ToString("ddd, dd MMM");
        }

        // Fetch subcontractors
        dbRef.Child("subcontractors").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.Result == null || !task.Result.Exists) return;

            foreach (DataSnapshot subNode in task.Result.Children)
            {
                string subcontractorId = subNode.Key;
                string subcontractorName = subNode.Child("subcontractorId")?.Value?.ToString() ?? "N/A";

                if (!subNode.Child("guards").Exists) continue;

                foreach (DataSnapshot guardEntry in subNode.Child("guards").Children)
                {
                    string guardId = guardEntry.Value?.ToString();
                    if (string.IsNullOrEmpty(guardId)) continue;

                    // Fetch active jobs for this guard
                    dbRef.Child("activejobs").Child(guardId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
                    {
                        if (!jobTask.IsCompleted || jobTask.Result == null || !jobTask.Result.Exists) return;

                        foreach (DataSnapshot jobNode in jobTask.Result.Children)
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

                            // Fetch job details
                            dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jTask =>
                            {
                                if (!jTask.IsCompleted || jTask.Result == null || !jTask.Result.Exists) return;

                                DataSnapshot jobSnap = jTask.Result;
                                string assignment = jobSnap.Child("assignmentDetails")?.Value?.ToString() ?? "N/A";
                                string siteName = jobSnap.Child("eventLocation")?.Value?.ToString() ?? "N/A";

                                string startStr = jobSnap.Child("date")?.Value?.ToString();
                                string endStr = jobSnap.Child("enddate")?.Value?.ToString();
                                DateTime jobStart = DateTime.TryParse(startStr, out var sDate) ? sDate : DateTime.Today;
                                DateTime jobEnd = DateTime.TryParse(endStr, out var eDate) ? eDate : DateTime.Today;

                                // Only include if job overlaps with filter range
                                if (jobEnd < startDate || jobStart > endDate) return;

                                // Fetch guard info
                                dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(gTask =>
                                {
                                    if (!gTask.IsCompleted || gTask.Result == null || !gTask.Result.Exists) return;

                                    DataSnapshot guardSnap = gTask.Result;
                                    string guardName = guardSnap.Child("name")?.Value?.ToString();

                                    // 🔹 Group row by subcontractor only
                                    string rowKey = subcontractorId;
                                    Transform row = weeklyRosterContainer.Find(rowKey);

                                    if (row == null)
                                    {
                                        GameObject rowGO = Instantiate(rowPrefab, weeklyRosterContainer);
                                        rowGO.name = rowKey;
                                        row = rowGO.transform;

                                        var guardText = row.Find("GuardText")?.GetComponent<TMP_Text>();
                                        if (guardText != null) guardText.text = subcontractorName;

                                        var siteText = row.Find("SiteText")?.GetComponent<TMP_Text>();
                                        if (siteText != null) siteText.text = siteName;

                                        // 🧩 Try to find Button components
                                        var guardBtn = row.Find("GuardText")?.GetComponent<Button>();
                                        var siteBtn = row.Find("SiteText")?.GetComponent<Button>();

                                        // 🎯 GuardText Click → Debug subcontractorId
                                        if (guardBtn != null)
                                        {
                                            guardBtn.onClick.RemoveAllListeners();
                                            guardBtn.onClick.AddListener(() =>
                                            {
                                                Debug.Log($"🧍 Subcontractor clicked → ID: {subcontractorId}");
                                            });
                                        }

                                        // 🎯 SiteText Click → Debug jobId
                                        if (siteBtn != null)
                                        {
                                            siteBtn.onClick.RemoveAllListeners();
                                            siteBtn.onClick.AddListener(() =>
                                            {
                                                Debug.Log($"📍 Site clicked → JobID: {jobId}");
                                            });
                                        }
                                    }

                                    int totalDays = (endDate - startDate).Days + 1;
                                    for (int d = 0; d < totalDays; d++)
                                    {
                                        DateTime day = startDate.AddDays(d);
                                        if (day < jobStart || day > jobEnd) continue;

                                        Transform dayCell = row.Find($"Day{d}");
                                        if (dayCell == null) continue;

                                        GameObject dutyGO = Instantiate(dutyPrefab, dayCell);
                                        dutyGO.name = $"Duty_{guardName}_{day:yyyyMMdd}";

                                        var slotText = dutyGO.transform.Find("SlotText")?.GetComponent<TMP_Text>();
                                        if (slotText != null) slotText.text = cleanSlot;

                                        var guardNameText = dutyGO.transform.Find("GuardNameText")?.GetComponent<TMP_Text>();
                                        if (guardNameText != null) guardNameText.text = guardName;
                                    }
                                });
                            });
                        }
                    });
                }
            }
        });
    }
}

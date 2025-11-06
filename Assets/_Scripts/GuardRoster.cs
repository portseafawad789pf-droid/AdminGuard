using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections.Generic;

public class GuardRoster : MonoBehaviour
{
    private DatabaseReference dbRef;

    [Header("UI References")]
    public TextMeshProUGUI outputText;
    public Transform guardListContainer;
    public GameObject guardButtonPrefab;

    [Header("Filter Panel")]
    public GameObject filterPanel;
    public Toggle assignmentToggle;
    public Toggle dateToggle;
    public Toggle locationToggle;
    public Toggle postcodeToggle;
    public Toggle slotToggle;
    public Button confirmButton;

    private string selectedGuardId;
    private string selectedJobId;
    private float totalHours = 0f;
    private int totalShifts = 0;


    private Dictionary<string, string> guardJobMap = new Dictionary<string, string>();

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        if (confirmButton != null)
            confirmButton.onClick.AddListener(OnConfirmFilters);
    }

    public void LoadGuardRoster()
    {
        foreach (Transform child in guardListContainer)
            Destroy(child.gameObject);

        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                DataSnapshot activeJobsSnap = task.Result;
                List<string> processedGuards = new List<string>();

                foreach (DataSnapshot guardNode in activeJobsSnap.Children) // guardId
                {
                    string guardId = guardNode.Key;

                    foreach (DataSnapshot jobNode in guardNode.Children) // jobId
                    {
                        string status = jobNode.Child("status").Value?.ToString() ?? "N/A";

                        if (status == "completed" || status == "awarded")
                        {
                            string jobId = jobNode.Key;

                            if (!processedGuards.Contains(guardId))
                            {
                                processedGuards.Add(guardId);
                                CreateGuardButton(guardId, jobId);
                            }
                        }
                    }
                }
            }
            else
            {
                LogToUI("❌ No active jobs found.");
            }
        });
    }

    private void CreateGuardButton(string guardId, string jobId)
    {
        GameObject btnObj = Instantiate(guardButtonPrefab, guardListContainer);
        TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();
        btnText.text = $"👤 Loading...";

        dbRef.Child("guardusers").Child(guardId).Child("name").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                string guardName = task.Result.Value?.ToString() ?? "Unnamed";
                btnText.text = $"👤 {guardName}";
            }
            else
            {
                btnText.text = $"👤 {guardId}";
            }
        });

        Button btn = btnObj.GetComponent<Button>();
        btn.onClick.AddListener(() =>
        {
            selectedGuardId = guardId;
            selectedJobId = jobId;
            filterPanel.SetActive(true); // open filter toggle panel
        });

        guardJobMap[guardId] = jobId;
    }

    private void OnConfirmFilters()
    {
        filterPanel.SetActive(false);

        if (string.IsNullOrEmpty(selectedGuardId) || string.IsNullOrEmpty(selectedJobId))
            return;

        outputText.text = "";
        totalHours = 0f;
        totalShifts = 0;

        LogDivider();
        LoadGuardDetails_Filtered(selectedGuardId);
        LoadJobDetails_Filtered(selectedGuardId, selectedJobId);

        // 👉 After job/slot loads, we’ll log totals
        Invoke(nameof(ShowTotals), 1.0f); // small delay to let async fetch finish
    }


    private void LoadGuardDetails_Filtered(string guardId)
    {
        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(guardTask =>
        {
            if (guardTask.IsCompleted && guardTask.Result.Exists)
            {
                DataSnapshot guardSnap = guardTask.Result;

                string name = guardSnap.Child("name").Value?.ToString() ?? "N/A";
                string contact = guardSnap.Child("contactNumber").Value?.ToString() ?? "N/A";

                LogToUI($"📛 Name: {name}");
                LogToUI($"📞 Contact: {contact}");

                if (guardSnap.Child("siaLicenses").Exists)
                {
                    foreach (DataSnapshot siaNode in guardSnap.Child("siaLicenses").Children)
                    {
                        string number = siaNode.Child("number").Value?.ToString() ?? "N/A";
                        string type = siaNode.Child("type").Value?.ToString() ?? "N/A";
                        string expiry = siaNode.Child("expiry").Value?.ToString() ?? "N/A";

                        LogToUI($"🔑 SIA Number: {number}"); // Always show

                        //if (siaTypeToggle.isOn) LogToUI($"🏷️ SIA Type: {type}");
                        //if (siaExpiryToggle.isOn) LogToUI($"📅 SIA Expiry: {expiry}");
                        break;
                    }
                }
            }
            else
            {
                LogToUI($"❌ Guard profile not found for {guardId}");
            }
        });
    }
    private void ShowTotals()
    {
        LogDivider();
        LogToUI($"📊 Total Shifts: {totalShifts}");
        LogToUI($"⏱️ Total Hours: {totalHours:F1}");
        LogDivider();
    }

    private void LoadJobDetails_Filtered(string guardId, string jobId)
    {
        // Declare variables so both async calls can use them
        string startDate = "N/A";
        string endDate = "N/A";

        // Job details from jobs table (fetch first to get dates)
        dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
        {
            if (jobTask.IsCompleted && jobTask.Result.Exists)
            {
                DataSnapshot jobSnap = jobTask.Result;

                string assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "N/A";
                startDate = jobSnap.Child("date").Value?.ToString() ?? "N/A";
                endDate = jobSnap.Child("enddate").Value?.ToString() ?? "N/A";
                string eventLocation = jobSnap.Child("eventLocation").Value?.ToString() ?? "N/A";
                string postcode = jobSnap.Child("postcode").Value?.ToString() ?? "N/A";
                string clientId = jobSnap.Child("clientId").Value?.ToString() ?? "N/A";

                LogToUI("📋 Job Details:");

                if (assignmentToggle.isOn) LogToUI($"   • Assignment: {assignmentDetails}");
                if (dateToggle.isOn)
                {
                    LogToUI("   • Dates:");
                    foreach (string d in ExpandDateRange(startDate, endDate))
                    {
                        LogToUI($"      {d}");
                    }
                }

                if (locationToggle.isOn) LogToUI($"   • Location: {eventLocation}");
                if (postcodeToggle.isOn) LogToUI($"   • Postcode: {postcode}");
            }
            else
            {
                LogToUI($"❌ No job details found for JobID: {jobId}");
            }
        });

        // Slot from activejobs (needs dates, so we wait until job data exists)
        dbRef.Child("activejobs").Child(guardId).Child(jobId).Child("selectedSlot")
            .GetValueAsync().ContinueWithOnMainThread(slotTask =>
            {
                if (slotTask.IsCompleted && slotTask.Result.Exists)
                {
                    string slotRaw = slotTask.Result.Value.ToString();
                    string timeRange = ExtractTimeRange(slotRaw);

                    if (slotToggle.isOn)
                    {
                        LogToUI($"🕒 Slot: {timeRange}");

                        double dailyHours = double.Parse(CalculateHoursFromSlot(timeRange));
                        int totalDays = CountDays(startDate, endDate);
                        double jobTotalHours = dailyHours * totalDays;

                        // Update running totals
                        totalHours += (float)jobTotalHours;
                        totalShifts += totalDays;

                        LogToUI($"⏳ Daily Hours: {dailyHours:F1}");
                        LogToUI($"📆 Total Days: {totalDays}");
                        LogToUI($"🕓 Total Hours: {jobTotalHours:F1}");
                    }
                }
            });
    }

    private int CountDays(string startDate, string endDate)
    {
        if (System.DateTime.TryParse(startDate, out System.DateTime start) &&
            System.DateTime.TryParse(endDate, out System.DateTime end))
        {
            if (end < start)
                (start, end) = (end, start);

            return (end - start).Days + 1; // inclusive range
        }
        return 1;
    }

    private List<string> ExpandDateRange(string startDate, string endDate)
    {
        List<string> dates = new List<string>();

        if (System.DateTime.TryParse(startDate, out System.DateTime start) &&
            System.DateTime.TryParse(endDate, out System.DateTime end))
        {
            // Ensure correct order
            if (end < start)
                (start, end) = (end, start);

            for (var dt = start; dt <= end; dt = dt.AddDays(1))
            {
                dates.Add($"{dt:yyyy-MM-dd} ({dt:ddd})");
            }
        }
        else
        {
            dates.Add("N/A");
        }

        return dates;
    }

    private string GetDayName(string dateStr)
    {
        if (System.DateTime.TryParse(dateStr, out System.DateTime dt))
        {
            return dt.ToString("ddd"); // e.g. Mon, Tue, Wed
        }
        return "N/A";
    }

    private string ExtractTimeRange(string slot)
    {
        if (string.IsNullOrEmpty(slot)) return "N/A";

        int colonIndex = slot.IndexOf(':');
        int bracketIndex = slot.IndexOf('(');

        if (colonIndex >= 0 && bracketIndex > colonIndex)
        {
            string timePart = slot.Substring(colonIndex + 1, bracketIndex - colonIndex - 1).Trim();
            return timePart; // e.g. "9 AM - 6 PM"
        }

        return slot;
    }

    private string CalculateHoursFromSlot(string slot)
    {
        if (string.IsNullOrEmpty(slot) || !slot.Contains("-"))
            return "0";

        string[] parts = slot.Split('-');
        if (parts.Length != 2)
            return "0";

        string startStr = parts[0].Trim();
        string endStr = parts[1].Trim();

        if (System.DateTime.TryParse(startStr, out System.DateTime startTime) &&
            System.DateTime.TryParse(endStr, out System.DateTime endTime))
        {
            if (endTime < startTime)
                endTime = endTime.AddDays(1);

            System.TimeSpan diff = endTime - startTime;
            return diff.TotalHours.ToString("F1");
        }

        return "0";
    }

    private void LogToUI(string message)
    {
        Debug.Log(message);

        if (outputText != null)
        {
            outputText.gameObject.SetActive(true);
            outputText.text += message + "\n";
        }
    }

    private void LogDivider()
    {
        LogToUI("━━━━━━━━━━━━━━━━━━━━━━");
    }
}

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections.Generic;

public class SubcontractRoster : MonoBehaviour
{
    [Header("UI References")]
    public Transform subcontractorListContainer;   // VerticalLayoutGroup parent
    public GameObject subcontractorButtonPrefab;   // Prefab with Button + TMP child
    public GameObject subcontractorButtonPanel;

    private DatabaseReference dbRef;

    [Header("UI Output")]
    public TextMeshProUGUI outputText;   // 👈 Assign in Inspector

    #region Unity Methods
    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        if (outputText != null)
            outputText.gameObject.SetActive(false); // hidden initially
    }
    #endregion

    #region Logging Utility
    private void ResetOutput()
    {
        if (outputText != null)
        {
            outputText.text = "";
            outputText.gameObject.SetActive(true);
        }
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
    #endregion

    #region Load Subcontractors
    public void LoadSubcontractors()
    {
        ResetOutput();

        dbRef.Child("subcontractors").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                DataSnapshot subcontractorsSnap = task.Result;
                subcontractorButtonPanel.SetActive(true);

                // Clear old UI buttons
                foreach (Transform child in subcontractorListContainer)
                    Destroy(child.gameObject);

                foreach (var subSnap in subcontractorsSnap.Children)
                {
                    string subcontractorId = subSnap.Key;
                    Debug.Log($"📌 Checking subcontractor: {subcontractorId}");

                    // ✅ Only proceed if "guards" exists
                    if (subSnap.HasChild("guards"))
                    {
                        List<string> guardIds = new List<string>();

                        foreach (var guardNode in subSnap.Child("guards").Children)
                        {
                            string guardId = guardNode.Value.ToString();
                            guardIds.Add(guardId);
                        }

                        if (guardIds.Count > 0)
                        {
                            CreateSubcontractorButton(subcontractorId, guardIds);
                        }
                    }
                }
            }
            else
            {
                LogToUI("❌ No subcontractors found.");
            }
        });
    }
    #endregion

    #region Create UI Button
    private void CreateSubcontractorButton(string subcontractorId, List<string> guardIds)
    {
        GameObject newButton = Instantiate(subcontractorButtonPrefab, subcontractorListContainer);

        // Set button text
        TextMeshProUGUI buttonText = newButton.GetComponentInChildren<TextMeshProUGUI>();
        buttonText.text = subcontractorId;

        // Add listener
        Button btn = newButton.GetComponent<Button>();
        btn.onClick.AddListener(() =>
        {
            ResetOutput();
            LogSubcontractorHeader(subcontractorId);

            foreach (string guardId in guardIds)
            {
                CheckActiveJobs(subcontractorId, guardId);
            }
        });

    }
    #endregion

    #region Check Active Jobs
    private void CheckActiveJobs(string subcontractorId, string guardId)
    {
        dbRef.Child("activejobs").Child(guardId).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                DataSnapshot jobsSnap = task.Result;

                foreach (var jobNode in jobsSnap.Children)
                {
                    string jobId = jobNode.Key;
                    string status = jobNode.Child("status").Value?.ToString() ?? "N/A";

                    if (status == "completed" || status == "awarded")
                    {
                        string selectedSlotRaw = jobNode.Child("selectedSlot").Value?.ToString() ?? "N/A";
                        string timeRange = ExtractTimeRange(selectedSlotRaw);

                        //LogToUI($"✅ Subcontractor {subcontractorId} | Guard {guardId} | Job {jobId} | Status = {status} | Time = {timeRange}");

                        LoadGuardDetails(guardId);
                        LoadJobDetails(jobId, timeRange);
                    }
                }
            }
            else
            {
                LogToUI($"⚠️ No active jobs found for guard {guardId}");
            }
        });
    }
    #endregion

    #region Load Guard Details
    private void LoadGuardDetails(string guardId)
    {
        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(guardTask =>
        {
            if (guardTask.IsCompleted && guardTask.Result.Exists)
            {
                DataSnapshot guardSnap = guardTask.Result;

                string guardName = guardSnap.Child("name").Value?.ToString() ?? "N/A";
                string contactNumber = guardSnap.Child("contactNumber").Value?.ToString() ?? "N/A";

                LogGuardHeader(guardName, contactNumber);

                if (guardSnap.Child("siaLicenses").Exists)
                {
                    LogToUI("🪪 SIA Licenses:");
                    foreach (DataSnapshot siaNode in guardSnap.Child("siaLicenses").Children)
                    {
                        string expiry = siaNode.Child("expiry").Value?.ToString() ?? "N/A";
                        string number = siaNode.Child("number").Value?.ToString() ?? "N/A";
                        string type = siaNode.Child("type").Value?.ToString() ?? "N/A";

                        LogSIALicense(number, type, expiry);
                    }
                }

            }
            else
            {
                LogToUI($"❌ No guard profile found for GuardID: {guardId}");
            }
        });
    }
    #endregion

    #region Load Job Details
    private void LoadJobDetails(string jobId, string timeRange)
    {
        dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
        {
            if (jobTask.IsCompleted && jobTask.Result.Exists)
            {
                DataSnapshot jobDetailSnap = jobTask.Result;

                string assignmentDetails = jobDetailSnap.Child("assignmentDetails").Value?.ToString() ?? "N/A";
                string date = jobDetailSnap.Child("date").Value?.ToString() ?? "N/A";
                string enddate = jobDetailSnap.Child("enddate").Value?.ToString() ?? "N/A";
                string eventLocation = jobDetailSnap.Child("eventLocation").Value?.ToString() ?? "N/A";
                string postcode = jobDetailSnap.Child("postcode").Value?.ToString() ?? "N/A"; // ✅ new

                // Pass postcode along
                LogJobDetails(jobId, assignmentDetails, date, enddate, eventLocation, timeRange, postcode);
            }
            else
            {
                LogToUI($"❌ No job details found in jobs table for JobID: {jobId}");
            }
        });
    }


    #endregion

    #region Utility
    /// <summary>
    /// Extracts time range (e.g. "9 AM - 6 PM") from selectedSlot string.
    /// </summary>
    private string ExtractTimeRange(string selectedSlot)
    {
        if (string.IsNullOrEmpty(selectedSlot) || selectedSlot == "N/A")
            return "N/A";

        // Example: "Slot1: 9 AM - 6 PM (Persons: 0/1)"
        int colonIndex = selectedSlot.IndexOf(":");
        int personsIndex = selectedSlot.IndexOf("(Persons");

        if (colonIndex >= 0 && personsIndex > colonIndex)
        {
            string extracted = selectedSlot.Substring(colonIndex + 1, personsIndex - (colonIndex + 1)).Trim();
            return extracted; // "9 AM - 6 PM"
        }

        return selectedSlot; // fallback
    }
    #endregion
    private void LogDivider()
    {
        LogToUI("━━━━━━━━━━━━━━━━━━━━━━");
    }

    private void LogSubcontractorHeader(string subcontractorId)
    {
        LogDivider();
        //LogToUI($"📌 Subcontractor: {subcontractorId}");
    }

    private void LogGuardHeader(string name, string contact)
    {
        LogToUI($"\n👤 Guard: {name}");
        LogToUI($"📞 Contact: {contact}");
    }

    private void LogSIALicense(string number, string type, string expiry)
    {
        LogToUI($"   • Number: {number} | Type: {type} | Expiry: {expiry}");
    }

    private void LogJobDetails(string jobId, string assignment, string date, string enddate, string location, string slot, string postcode)
    {
        LogToUI($"\n📋 Job Details:");
        //LogToUI($"   • JobID: {jobId}");
        LogToUI($"   • Assignment: {assignment}");
        LogToUI($"   • Date: {date} → {enddate}");
        LogToUI($"   • Location: {location}");
        LogToUI($"   • Postcode: {postcode}"); // ✅ new line
        LogToUI($"   • Slot: {slot}");
        LogDivider();
    }


}

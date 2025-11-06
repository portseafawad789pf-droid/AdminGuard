using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using UI.Dates;
using System;

public class SubcontractorLoader : MonoBehaviour
{
    [Header("UI References")]
    public GameObject subcontractorPanel;
    public Button closeButton;
    public Transform subcontractorListContainer;
    public GameObject subcontractorItemPrefab;

    public Transform subcontractorContainer;
    public GameObject subcontractorPrefab;
    public GameObject subcontractorsubPanel;
    public Button closecontractorButton;
    public Button saveButton;
    public DatePicker_DateRange dateRangePicker;

    private DatabaseReference dbRef;

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        if (closeButton != null)
            closeButton.onClick.AddListener(ClosePanel);

        if (closecontractorButton != null)
            closecontractorButton.onClick.AddListener(CloseContractorPanel);

        if (saveButton != null)
            saveButton.onClick.AddListener(OnSaveButtonClicked);
    }

    // ✅ Open subcontractor list
    public void LoadSubcontractors()
    {
        if (subcontractorPanel != null) subcontractorPanel.SetActive(true);

        foreach (Transform child in subcontractorListContainer)
            Destroy(child.gameObject);

        dbRef.Child("subcontractors").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError("❌ Failed to load subcontractors: " + task.Exception);
                return;
            }

            if (!task.IsCompleted || !task.Result.Exists)
            {
                Debug.LogWarning("⚠️ No subcontractors found!");
                return;
            }

            foreach (DataSnapshot subcontractor in task.Result.Children)
            {
                string subcontractorId = subcontractor.Key;

                GameObject item = Instantiate(subcontractorItemPrefab, subcontractorListContainer);

                TextMeshProUGUI textComp = item.GetComponentInChildren<TextMeshProUGUI>();
                if (textComp != null) textComp.text = subcontractorId;

                Button btn = item.GetComponent<Button>();
                if (btn != null)
                {
                    string capturedId = subcontractorId;
                    btn.onClick.AddListener(() =>
                    {
                        Debug.Log("🟢 Subcontractor clicked: " + capturedId);
                        subcontractorListContainer.gameObject.SetActive(false);
                        LoadGuardsForSubcontractor(capturedId, null, null);
                    });
                }
            }
        });
    }

    // ✅ Called on SaveButton click
    private void OnSaveButtonClicked()
    {
        DateTime? fromDate = dateRangePicker?.Ref_DatePicker_From.SelectedDate;
        DateTime? toDate = dateRangePicker?.Ref_DatePicker_To.SelectedDate;

        string fromStr = fromDate.HasValue ? fromDate.Value.ToString("dd MMM yyyy") : "❌ Not Selected";
        string toStr = toDate.HasValue ? toDate.Value.ToString("dd MMM yyyy") : "❌ Not Selected";

        Debug.Log($"📅 Filtering jobs → From: {fromStr} | To: {toStr}");

        foreach (Transform child in subcontractorContainer)
            Destroy(child.gameObject);

        // Example: load for "port" subcontractor → you can expand this later
        LoadGuardsForSubcontractor("port", fromDate, toDate);
    }

    // ✅ Load guards + jobs
    private void LoadGuardsForSubcontractor(string subcontractorId, DateTime? fromDate, DateTime? toDate)
    {
        subcontractorsubPanel.SetActive(true);
        closecontractorButton.gameObject.SetActive(true);

        // 🔄 Clear old prefabs before adding new ones
        foreach (Transform child in subcontractorContainer)
        {
            Destroy(child.gameObject);
        }

        dbRef.Child("subcontractors").Child(subcontractorId).Child("guards").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.Result == null || !task.Result.HasChildren)
            {
                Debug.LogWarning($"⚠ No guards found for subcontractor {subcontractorId}");
                return;
            }

            foreach (var guardSnap in task.Result.Children)
            {
                string guardId = guardSnap.Value.ToString();

                dbRef.Child("guardusers").Child(guardId).Child("name").GetValueAsync().ContinueWithOnMainThread(nameTask =>
                {
                    string guardName = nameTask.IsCompleted && nameTask.Result.Exists
                        ? nameTask.Result.Value.ToString()
                        : "Unknown Guard";

                    dbRef.Child("activejobs").Child(guardId).GetValueAsync().ContinueWithOnMainThread(jobsTask =>
                    {
                        if (!jobsTask.IsCompleted || jobsTask.Result == null) return;

                        foreach (var jobSnap in jobsTask.Result.Children)
                        {
                            string jobId = jobSnap.Key;
                            string status = jobSnap.Child("status").Value?.ToString() ?? "";
                            string dateStr = jobSnap.Child("date").Value?.ToString() ?? "";
                            string selectedSlotRaw = jobSnap.Child("selectedSlot").Value?.ToString() ?? "";
                            long assignedAtUnix = 0;
                            DateTime jobDate = DateTime.MinValue;
                            bool validDate = false;

                            // ✅ Prefer "date" node
                            if (!string.IsNullOrEmpty(dateStr))
                            {
                                // 🔄 Clean hidden Unicode (like zero-width spaces)
                                dateStr = dateStr.Trim()
                                    .Replace("\u200B", "")   // zero-width space
                                    .Replace("\u200C", "")   // zero-width non-joiner
                                    .Replace("\u200D", "")   // zero-width joiner
                                    .Replace("\uFEFF", "");  // BOM

                                validDate = DateTime.TryParse(dateStr, out jobDate);
                            }
                            else if (long.TryParse(jobSnap.Child("assignedAt").Value?.ToString(), out assignedAtUnix))
                            {
                                // ✅ Use Unix timestamp fallback
                                jobDate = DateTimeOffset.FromUnixTimeMilliseconds(assignedAtUnix).DateTime;
                                validDate = true;
                                dateStr = jobDate.ToString("yyyy-MM-dd");
                            }


                            // 🕑 Extract slot (remove Persons info)
                            string selectedSlot = "N/A";
                            if (!string.IsNullOrEmpty(selectedSlotRaw))
                            {
                                int colonIndex = selectedSlotRaw.IndexOf(":");
                                int parenIndex = selectedSlotRaw.IndexOf("(");

                                if (colonIndex >= 0 && parenIndex > colonIndex)
                                    selectedSlot = selectedSlotRaw.Substring(colonIndex + 1, parenIndex - colonIndex - 1).Trim();
                                else
                                    selectedSlot = selectedSlotRaw;
                            }

                            // ✅ Normalize status
                            status = status.Trim().ToLower();

                            // ✅ Date range filter
                            bool inRange = false;
                            if (validDate)
                            {
                                inRange = true;
                                if (fromDate.HasValue && jobDate.Date < fromDate.Value.Date) inRange = false;
                                if (toDate.HasValue && jobDate.Date > toDate.Value.Date) inRange = false;
                            }


                            if (inRange && (status == "completed" || status.Contains("completed") || status == "awarded"))
                            {
                                GameObject item = Instantiate(subcontractorPrefab, subcontractorContainer);
                                TextMeshProUGUI[] texts = item.GetComponentsInChildren<TextMeshProUGUI>();

                                if (texts.Length >= 4)
                                {
                                    texts[0].text = $"{dateStr}";
                                    texts[1].text = $"{guardName}";
                                    texts[2].text = $"{selectedSlot}";
                                    texts[3].text = $"{status}";
                                }

                                Debug.Log($"📌 JobID: {jobId} | Guard: {guardName} | Date: {dateStr} | Slot: {selectedSlot} | Status: {status}");
                            }
                        }
                    });
                });
            }
        });
    }


    private void ClosePanel()
    {
        if (subcontractorPanel != null) subcontractorPanel.SetActive(false);
    }

    public void CloseContractorPanel()
    {
        subcontractorsubPanel.SetActive(false);
        closecontractorButton.gameObject.SetActive(false);
        subcontractorListContainer.gameObject.SetActive(true);
    }
}

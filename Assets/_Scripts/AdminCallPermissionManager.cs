using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections.Generic;
using System.Linq;
using System.Collections;

public class AdminCallPermissionManager : MonoBehaviour
{
    [Header("UI References")]
    public TMP_Text titleText;
    public Transform guardListParent;
    public GameObject guardItemPrefab;
    public Button refreshButton;
    public Button closeButton;
    public TMP_Text debugText;

    [Header("UI References")]
    public TMP_InputField searchInput;
    public Transform suggestionsParent;
    public GameObject suggestionPrefab;
    public Button confirmButton;
    private Dictionary<string, (string jobId, string slotName)> allAwardedJobs = new(); 
    private string selectedLabel = "";

    private DatabaseReference dbRef;
    private string currentJobId = "";
    private string currentSlotName = "";
    public Transform awardedJobsParent; // Vertical Layout Group parent
    public GameObject awardedJobButtonPrefab; // Button prefab
    public GameObject noJobsText; // Optional: a text to show "No awarded jobs"
    public GameObject JobsPanel,CheckCallingPanel;

    public void FetchAwardedJobs()
    {
        CheckCallingPanel.SetActive(true);
        allAwardedJobs.Clear();
        foreach (Transform child in suggestionsParent)
            Destroy(child.gameObject);

        var dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || !task.Result.Exists)
            {
                Debug.Log("⚠️ No active jobs found.");
                if (noJobsText) noJobsText.SetActive(true);
                return;
            }

            bool anyAwarded = false;
            HashSet<string> createdKeys = new();

            foreach (var guardSnap in task.Result.Children)
            {
                foreach (var jobSnap in guardSnap.Children)
                {
                    string status = jobSnap.Child("status").Value?.ToString() ?? "";
                    if (status != "awarded") continue;

                    string selectedSlot = jobSnap.Child("selectedSlot").Value?.ToString() ?? "";
                    string jobId = jobSnap.Key;

                    string slotName = "";
                    int colonIndex = selectedSlot.IndexOf(':');
                    if (colonIndex > 0)
                        slotName = selectedSlot.Substring(0, colonIndex).Trim();

                    string uniqueKey = $"{jobId}_{slotName}";
                    if (createdKeys.Contains(uniqueKey)) continue;
                    createdKeys.Add(uniqueKey);

                    FirebaseDatabase.DefaultInstance
                        .GetReference("jobs")
                        .Child(jobId)
                        .GetValueAsync()
                        .ContinueWithOnMainThread(jobTask =>
                        {
                            if (!jobTask.IsCompleted || !jobTask.Result.Exists) return;

                            DataSnapshot jobDetails = jobTask.Result;
                            string siteName = jobDetails.Child("siteName").Value?.ToString() ?? "Unnamed Site";
                            string startTime = jobDetails.Child("timeSlots").Child(slotName).Child("start").Value?.ToString() ?? "N/A";
                            string endTime = jobDetails.Child("timeSlots").Child(slotName).Child("end").Value?.ToString() ?? "N/A";

                            string displayLabel = $"{siteName} | {slotName} ({startTime} - {endTime})";

                            if (!allAwardedJobs.ContainsKey(displayLabel))
                                allAwardedJobs.Add(displayLabel, (jobId, slotName));

                            anyAwarded = true;

                            // 🆕 After each job added, refresh suggestions if input is empty
                            if (string.IsNullOrEmpty(searchInput.text))
                                OnSearchValueChanged(""); // show all
                        });
                }
            }

            if (!anyAwarded && noJobsText)
                noJobsText.SetActive(true);
            else
                noJobsText.SetActive(false);

            StartCoroutine(ShowAllJobsAfterDelay());
        });

        // 🧠 Hook search events
        searchInput.onValueChanged.RemoveAllListeners();
        searchInput.onValueChanged.AddListener(OnSearchValueChanged);

        confirmButton.onClick.RemoveAllListeners();
        confirmButton.onClick.AddListener(OnConfirmSelection);
    }
    private IEnumerator ShowAllJobsAfterDelay()
    {
        yield return new WaitForSeconds(1f); // small delay to allow async tasks to finish
        OnSearchValueChanged(""); // show all jobs
    }

    private void OnSearchValueChanged(string input)
    {
        // 🧹 Clear previous suggestions
        foreach (Transform child in suggestionsParent)
            Destroy(child.gameObject);

        // 🧠 If input is empty → show all jobs
        IEnumerable<KeyValuePair<string, (string jobId, string slotName)>> filteredJobs;

        if (string.IsNullOrEmpty(input))
        {
            filteredJobs = allAwardedJobs; // show all
        }
        else
        {
            // ✂️ Filter jobs by search text
            filteredJobs = allAwardedJobs
                .Where(kvp => kvp.Key.ToLower().Contains(input.ToLower()));
        }

        // 🏗️ Create suggestion buttons
        foreach (var kvp in filteredJobs)
        {
            GameObject suggestion = Instantiate(suggestionPrefab, suggestionsParent);
            suggestion.GetComponentInChildren<TMP_Text>().text = kvp.Key;

            suggestion.GetComponent<Button>().onClick.RemoveAllListeners();
            suggestion.GetComponent<Button>().onClick.AddListener(() =>
            {
                searchInput.text = kvp.Key;
                selectedLabel = kvp.Key;

                foreach (Transform child in suggestionsParent)
                    Destroy(child.gameObject);
            });
        }

        // 🪶 Optionally show "No results found"
        if (!filteredJobs.Any())
        {
            GameObject suggestion = Instantiate(suggestionPrefab, suggestionsParent);
            suggestion.GetComponentInChildren<TMP_Text>().text = "No matching jobs found";
            suggestion.GetComponent<Button>().interactable = false;
        }
    }


    private void OnConfirmSelection()
    {
        if (string.IsNullOrEmpty(selectedLabel))
        {
            Debug.LogWarning("⚠️ Please select a job from suggestions first.");
            return;
        }

        var (jobId, slotName) = allAwardedJobs[selectedLabel];
        Debug.Log($"✅ Confirmed Job: {jobId}, Slot: {slotName}");
        OpenPanel(jobId, slotName);
    }

    // 👇 make sure this function exists elsewhere in your class or script

    private Dictionary<string, Toggle> guardToggles = new();

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        if (refreshButton != null)
            refreshButton.onClick.AddListener(() => LoadGuardsForJob(currentJobId, currentSlotName));
    }

    public void OpenPanel(string jobId, string slotName)
    {
        gameObject.SetActive(true);
        currentJobId = jobId;
        currentSlotName = slotName;

        titleText.text = $"Call Permissions";
        LoadGuardsForJob(jobId, slotName);
    }

    private void Log(string msg)
    {
        //Debug.Log(msg);
        //if (debugText) debugText.text += msg + "\n";
    }

    private void ClearList()
    {
        foreach (Transform child in guardListParent)
            Destroy(child.gameObject);
        guardToggles.Clear();
    }

    private void LoadGuardsForJob(string jobId, string slotName)
    {
        ClearList();
        CheckCallingPanel.SetActive(true);
        Log($"📡 Loading guards for Job {jobId}, Slot {slotName}...");

        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || !task.Result.Exists)
            {
                Log("⚠️ No active jobs found.");
                return;
            }

            List<string> matchingGuards = new();

            foreach (var guardSnap in task.Result.Children)
            {
                string gid = guardSnap.Key;

                foreach (var jobSnap in guardSnap.Children)
                {
                    string jKey = jobSnap.Key;
                    string status = jobSnap.Child("status").Value?.ToString() ?? "";
                    string slotFull = jobSnap.Child("selectedSlot").Value?.ToString() ?? "";

                    string slotShort = "";
                    int colonIndex = slotFull.IndexOf(':');
                    if (colonIndex > 0)
                        slotShort = slotFull.Substring(0, colonIndex).Trim();

                    if (jKey == jobId && status == "awarded" && slotShort == slotName)
                    {
                        matchingGuards.Add(gid);
                    }
                }
            }

            Log($"✅ Found {matchingGuards.Count} guards for this slot.");
            foreach (var gid in matchingGuards)
            {
                CreateGuardPermissionItem(gid);
            }
        });
    }

    private void CreateGuardPermissionItem(string gid)
    {
        GameObject item = Instantiate(guardItemPrefab, guardListParent);
        TMP_Text nameText = item.GetComponentInChildren<TMP_Text>();
        Toggle toggle = item.GetComponentInChildren<Toggle>();

        guardToggles[gid] = toggle;

        // Load existing permission from Firebase
        string roomKey = $"{currentJobId}_{currentSlotName}";
        dbRef.Child("callPermissions").Child(roomKey).Child(gid).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            bool hasPermission = false;

            if (task.IsCompleted && task.Result.Exists)
                bool.TryParse(task.Result.Value?.ToString(), out hasPermission);

            toggle.isOn = hasPermission;
            Log($"🧍 Guard {gid} current permission: {hasPermission}");
        });

        // Load guard name for UI
        dbRef.Child("guardusers").Child(gid).Child("name").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            string gname = task.IsCompleted && task.Result.Exists ? task.Result.Value.ToString() : gid;
            nameText.text = gname;
        });

        // Save permission when toggled
        toggle.onValueChanged.AddListener((val) =>
        {
            SavePermission(gid, val);
        });
    }

    private void SavePermission(string gid, bool allowed)
    {
        string roomKey = $"{currentJobId}_{currentSlotName}";

        dbRef.Child("callPermissions").Child(roomKey).Child(gid).SetValueAsync(allowed).ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted)
                Log($"💾 Permission for {gid} set to {allowed}");
            else
                Log($"❌ Failed to save permission for {gid}");
        });
    }

    public void CloseBtn()
    {
        searchInput.text = "";
        CheckCallingPanel.SetActive(false);
    }
}

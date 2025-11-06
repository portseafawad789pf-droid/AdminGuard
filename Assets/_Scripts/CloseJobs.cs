using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;

public class CloseJobs : MonoBehaviour
{
    [Header("UI References")]
    public Transform jobListContainer;
    public GameObject jobTextPrefab;
    public TextMeshProUGUI jobDetailsText;
    public Button closeButton;

    [Header("Search")]
    public TMP_InputField searchInputField;
    public Button searchButton;

    [Header("No Results")]
    [Tooltip("Prefab should be a single GameObject (Text / Panel) to show 'No results found'")]
    public GameObject noResultsPrefab;

    private DatabaseReference dbRef;
    private string selectedJobId;
    private string selectedGuardId;
    private string currentSearchQuery = "";

    // runtime helpers
    private GameObject currentNoResultsObject;
    private int matchCount = 0;

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        if (closeButton != null)
        {
            closeButton.gameObject.SetActive(false);
            closeButton.onClick.AddListener(OnCloseJobClicked);
        }

        if (searchButton != null)
        {
            searchButton.onClick.AddListener(OnSearchClicked);
        }
    }

    private void OnSearchClicked()
    {
        currentSearchQuery = (searchInputField != null) ? searchInputField.text.Trim().ToLower() : "";
        Debug.Log($"🔎 Search requested for: '{currentSearchQuery}'");
        LoadAwardedJobs();
    }

    public void LoadAwardedJobs()
    {
        foreach (Transform child in jobListContainer)
        {
            Destroy(child.gameObject);
        }

        if (currentNoResultsObject != null)
        {
            Destroy(currentNoResultsObject);
            currentNoResultsObject = null;
        }

        matchCount = 0;

        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || !task.Result.Exists)
            {
                ShowNoResultsIfNone();
                return;
            }

            List<(string guardId, string jobId, DataSnapshot activeJobNode)> awardedEntries = new List<(string, string, DataSnapshot)>();

            foreach (var guardNode in task.Result.Children)
            {
                string guardId = guardNode.Key;
                foreach (var jobNode in guardNode.Children)
                {
                    string jobId = jobNode.Key;
                    string status = jobNode.Child("status").Value?.ToString() ?? "";
                    if (status == "awarded")
                    {
                        awardedEntries.Add((guardId, jobId, jobNode));
                    }
                }
            }

            if (awardedEntries.Count == 0)
            {
                ShowNoResults();
                return;
            }

            int expectedCount = awardedEntries.Count;
            int processedCount = 0;

            foreach (var entry in awardedEntries)
            {
                string localGuardId = entry.guardId;
                string localJobId = entry.jobId;
                DataSnapshot localActiveJobNode = entry.activeJobNode;

                dbRef.Child("jobs").Child(localJobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
                {
                    if (jobTask.IsFaulted || !jobTask.Result.Exists)
                    {
                        processedCount++;
                        if (processedCount == expectedCount) ShowNoResultsIfNone();
                        return;
                    }

                    DataSnapshot jobSnap = jobTask.Result;
                    string clientId = jobSnap.Child("clientId").Value?.ToString() ?? "";
                    string assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "";

                    dbRef.Child("clients").Child(clientId).Child("companyName").GetValueAsync().ContinueWithOnMainThread(clientTask =>
                    {
                        string companyName = "Unknown Company";
                        if (clientTask.IsCompleted && clientTask.Result.Exists)
                        {
                            companyName = clientTask.Result.Value.ToString();
                        }

                        // 🔹 Now also get guardName AND check SIA licenses before applying the search filter
                        dbRef.Child("guardusers").Child(localGuardId).GetValueAsync().ContinueWithOnMainThread(guardTask =>
                        {
                            string guardName = "Unknown Guard";
                            bool siaMatch = false;

                            if (guardTask.IsCompleted && guardTask.Result.Exists)
                            {
                                guardName = guardTask.Result.Child("name").Value?.ToString() ?? "Unknown Guard";

                                // 🔍 Check siaLicenses dictionary
                                DataSnapshot siaLicensesSnap = guardTask.Result.Child("siaLicenses");
                                if (siaLicensesSnap.Exists)
                                {
                                    foreach (var siaNode in siaLicensesSnap.Children)
                                    {
                                        string type = siaNode.Child("type").Value?.ToString() ?? "";
                                        string expiry = siaNode.Child("expiry").Value?.ToString() ?? "";
                                        string number = siaNode.Child("number").Value?.ToString() ?? "";

                                        Debug.Log($"🔑 Checking SIA License: Type='{type}', Expiry='{expiry}', Number='{number}' against search '{currentSearchQuery}'");

                                        if ((!string.IsNullOrEmpty(type) && type.ToLower().Contains(currentSearchQuery)) ||
                                            (!string.IsNullOrEmpty(expiry) && expiry.ToLower().Contains(currentSearchQuery)) ||
                                            (!string.IsNullOrEmpty(number) && number.ToLower().Contains(currentSearchQuery)))
                                        {
                                            siaMatch = true;
                                            Debug.Log("✅ SIA license matched search!");
                                            break;
                                        }
                                    }
                                }
                            }

                            bool matchesSearch = string.IsNullOrEmpty(currentSearchQuery) ||
                                                 (!string.IsNullOrEmpty(companyName) && companyName.ToLower().Contains(currentSearchQuery)) ||
                                                 (!string.IsNullOrEmpty(assignmentDetails) && assignmentDetails.ToLower().Contains(currentSearchQuery)) ||
                                                 (!string.IsNullOrEmpty(guardName) && guardName.ToLower().Contains(currentSearchQuery)) ||
                                                 siaMatch; // ✅ NEW: match by license type or expiry

                            if (!matchesSearch)
                            {
                                Debug.Log($"❌ Skipped jobId={localJobId} (no match for '{currentSearchQuery}')");
                                processedCount++;
                                if (processedCount == expectedCount) ShowNoResultsIfNone();
                                return;
                            }

                            Debug.Log($"✅ Matched jobId={localJobId}: Guard='{guardName}', Company='{companyName}', Assignment='{assignmentDetails}', SIA Match={siaMatch}");

                            GameObject jobBtnObj = Instantiate(jobTextPrefab, jobListContainer);
                            Button btn = jobBtnObj.GetComponent<Button>();
                            TextMeshProUGUI btnText = jobBtnObj.GetComponentInChildren<TextMeshProUGUI>();
                            if (btnText != null)
                                btnText.text = $"{guardName} - {companyName}";

                            string jcJobId = localJobId;
                            string jcGuardId = localGuardId;
                            DataSnapshot jcActiveJobNode = localActiveJobNode;

                            btn.onClick.AddListener(() =>
                            {
                                selectedJobId = jcJobId;
                                selectedGuardId = jcGuardId;
                                LoadJobAndGuardDetails(jcActiveJobNode, jcGuardId);
                            });

                            matchCount++;
                            processedCount++;
                            if (processedCount == expectedCount) ShowNoResultsIfNone();
                        });

                    });
                });

            }
        });
    }

    private void ShowNoResultsIfNone()
    {
        if (matchCount == 0)
        {
            ShowNoResults();
        }
    }

    private void ShowNoResults()
    {
        if (noResultsPrefab != null)
        {
            if (currentNoResultsObject != null)
            {
                Destroy(currentNoResultsObject);
            }
            currentNoResultsObject = Instantiate(noResultsPrefab, jobListContainer);
        }
    }

    private void LoadJobAndGuardDetails(DataSnapshot jobNode, string guardId)
    {
        string selectedSlot = jobNode.Child("selectedSlot").Value?.ToString() ?? "N/A";
        string date = jobNode.Child("date").Value?.ToString() ?? "N/A";

        string cleanSlot = "N/A";
        if (!string.IsNullOrEmpty(selectedSlot))
        {
            int colonIndex = selectedSlot.IndexOf(':');
            if (colonIndex >= 0 && colonIndex + 1 < selectedSlot.Length)
            {
                cleanSlot = selectedSlot.Substring(colonIndex + 1).Trim();
                int personsIndex = cleanSlot.IndexOf("(Persons");
                if (personsIndex > 0)
                {
                    cleanSlot = cleanSlot.Substring(0, personsIndex).Trim();
                }
            }
        }
        string jobId = jobNode.Key;

        dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
        {
            string assignmentDetails = "";
            string eventLocation = "";
            string postcode = "";
            string clientId = "";

            if (jobTask.IsCompleted && jobTask.Result.Exists)
            {
                assignmentDetails = jobTask.Result.Child("assignmentDetails").Value?.ToString() ?? "";
                eventLocation = jobTask.Result.Child("eventLocation").Value?.ToString() ?? "";
                postcode = jobTask.Result.Child("postcode").Value?.ToString() ?? "";
                clientId = jobTask.Result.Child("clientId").Value?.ToString() ?? "";
            }

            dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(guardTask =>
            {
                string guardName = "";
                string contactNumber = "";
                string email = "";

                if (guardTask.IsCompleted && guardTask.Result.Exists)
                {
                    guardName = guardTask.Result.Child("name").Value?.ToString() ?? "";
                    contactNumber = guardTask.Result.Child("contactNumber").Value?.ToString() ?? "";
                    email = guardTask.Result.Child("email").Value?.ToString() ?? "";
                }

                dbRef.Child("clients").Child(clientId).GetValueAsync().ContinueWithOnMainThread(clientTask =>
                {
                    string companyName = "";
                    if (clientTask.IsCompleted && clientTask.Result.Exists)
                    {
                        companyName = clientTask.Result.Child("companyName").Value?.ToString() ?? "";
                    }

                    jobDetailsText.text = "";
                    jobDetailsText.gameObject.SetActive(true);
                    jobDetailsText.text =
                        $"Date: {date}" +
                        $"  Slot: {cleanSlot}\n" +
                        $"Assignment: {assignmentDetails}" +
                        $"  Location: {eventLocation}\n" +
                        $"Postcode: {postcode}" +
                        $"  Guard: {guardName}\n" +
                        $"Contact: {contactNumber}" +
                        $"  Email: {email}\n" +
                        $"Client: {companyName}";

                    string status = jobNode.Child("status").Value?.ToString();
                    closeButton.gameObject.SetActive(status == "awarded");
                });
            });
        });
    }

    private void OnCloseJobClicked()
    {
        if (string.IsNullOrEmpty(selectedJobId) || string.IsNullOrEmpty(selectedGuardId))
        {
            return;
        }

        dbRef.Child("activejobs").Child(selectedGuardId).Child(selectedJobId).Child("status").SetValueAsync("completed")
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted) return;

                LoadAwardedJobs();

                jobDetailsText.text = "";
                closeButton.gameObject.SetActive(false);
            });
    }
}

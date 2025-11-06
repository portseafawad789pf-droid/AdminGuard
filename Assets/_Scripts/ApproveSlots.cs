using UnityEngine;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;

public class ApproveSlotsManager : MonoBehaviour
{
    public GameObject slotButtonPrefab;
    public Transform slotContainer;
    public GameObject slotPanel;
    public Button closeButton;

    [Header("Guard List UI")]
    public GameObject guardListPanel;
    public Transform guardListContainer;
    public GameObject guardIdPrefab;
    public Button closeJobButton;

    [Header("Slot Details UI")]
    public GameObject slotDetailsPanel;
    public TMP_Text slotText;
    public Button acceptButton;
    public Button declineButton;
    public Button closesSlotsButton;
    public TextMeshProUGUI JobStatusText;


    private DatabaseReference dbRef;

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        closeButton.onClick.AddListener(() =>
        {
            slotPanel.SetActive(false);
        });
    }

    public void FetchAndDisplaySelectedSlots()
    {
        FirebaseDatabase.DefaultInstance.GetReference("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                slotPanel.SetActive(true);
                ClearContainer();

                Dictionary<string, HashSet<string>> jobToGuards = new Dictionary<string, HashSet<string>>();

                foreach (var guardNode in task.Result.Children)
                {
                    string guardId = guardNode.Key;

                    foreach (var jobNode in guardNode.Children)
                    {
                        string jobId = jobNode.Key;

                        if (jobNode.HasChild("selectedSlot"))
                        {
                            if (!jobToGuards.ContainsKey(jobId))
                            {
                                jobToGuards[jobId] = new HashSet<string>();
                            }
                            jobToGuards[jobId].Add(guardId);
                        }
                    }
                }

                // For each jobId, fetch assignmentDetails from jobs table
                foreach (var kvp in jobToGuards)
                {
                    string jobId = kvp.Key;
                    HashSet<string> guardList = kvp.Value;

                    FirebaseDatabase.DefaultInstance.GetReference("jobs").Child(jobId).Child("assignmentDetails").GetValueAsync().ContinueWithOnMainThread(jobTask =>
                    {
                        string assignmentDetails = jobTask.IsCompleted && jobTask.Result.Exists
                            ? jobTask.Result.Value.ToString()
                            : "No Assignment Details";

                        GameObject newButton = Instantiate(slotButtonPrefab, slotContainer);
                        TMP_Text text = newButton.GetComponentInChildren<TMP_Text>();
                        //text.text = $"JobID: {jobId} has {assignmentDetails} guard(s)";
                        text.text = $"Job: {assignmentDetails} has {guardList.Count} guard(s)";

                        newButton.GetComponent<Button>().onClick.AddListener(() =>
                        {
                            Debug.Log($"Job: {assignmentDetails} has {guardList.Count} guard(s) assigned.");

                            // Show and clear the panel
                            guardListPanel.SetActive(true);
                            ClearGuardList();

                            // Instantiate prefab for each guard ID
                            foreach (var guardId in guardList)
                            {
                                GameObject guardEntry = Instantiate(guardIdPrefab, guardListContainer);
                                TMP_Text text = guardEntry.GetComponentInChildren<TMP_Text>();
                                string capturedGuardId = guardId; // Avoid closure issue

                                // Fetch and display guard name
                                FirebaseDatabase.DefaultInstance
                                    .GetReference("guardusers")
                                    .Child(capturedGuardId)
                                    .GetValueAsync()
                                    .ContinueWithOnMainThread(guardTask =>
                                    {
                                        if (guardTask.IsCompleted && guardTask.Result.Exists)
                                        {
                                            string name = guardTask.Result.Child("name").Value?.ToString() ?? "";
                                            text.text = $"{name}";
                                        }
                                        else
                                        {
                                            text.text = $"→ GuardID: {capturedGuardId}";
                                        }
                                    });

                                // Add click listener to log selectedSlot (only slot time)
                                Button button = guardEntry.GetComponent<Button>();
                                button.onClick.AddListener(() =>
                                {
                                    dbRef.Child("activejobs")
                                        .Child(guardId)
                                        .Child(jobId)
                                        .GetValueAsync() // ✅ Fetch the whole job node (not only selectedSlot)
                                        .ContinueWithOnMainThread(jobTask =>
                                        {
                                            if (jobTask.IsCompleted && jobTask.Result.Exists)
                                            {
                                                DataSnapshot jobSnapshot = jobTask.Result;

                                                // ✅ Read selectedSlot
                                                if (jobSnapshot.HasChild("selectedSlot"))
                                                {
                                                    string fullSlot = jobSnapshot.Child("selectedSlot").Value.ToString();

                                                    // Clean out (Persons: ...) part
                                                    string cleanedSlot = fullSlot;
                                                    int personsIndex = fullSlot.IndexOf("(Persons:");
                                                    if (personsIndex > -1)
                                                    {
                                                        cleanedSlot = fullSlot.Substring(0, personsIndex).Trim();
                                                    }

                                                    // Show panel with cleanedSlot
                                                    slotDetailsPanel.SetActive(true);
                                                    slotText.text = cleanedSlot;

                                                    // ✅ Check job status
                                                    string status = jobSnapshot.HasChild("status")
                                                        ? jobSnapshot.Child("status").Value.ToString().ToLower()
                                                        : "";

                                                    if (status == "awarded")
                                                    {
                                                        acceptButton.interactable = false; // 🔒 Disable
                                                        Debug.Log("🏆 Job already awarded → Accept button disabled");
                                                        JobStatusText.text = ("Job already awarded");
                                                    }
                                                    else
                                                    {
                                                        acceptButton.interactable = true;  // ✅ Enable
                                                        JobStatusText.text = ("Award Job");
                                                    }

                                                    // Optional: Attach Accept/Decline logic
                                                    acceptButton.onClick.RemoveAllListeners();
                                                    declineButton.onClick.RemoveAllListeners();
                                                    closeButton.onClick.RemoveAllListeners();

                                                    acceptButton.onClick.AddListener(() =>
                                                    {
                                                        Debug.Log($"Accepted slot: {cleanedSlot} for GuardID: {guardId}, JobID: {jobId}");
                                                        // Add your accept logic here
                                                        dbRef.Child("activejobs")
                                                            .Child(guardId)
                                                            .Child(jobId)
                                                            .Child("status")
                                                            .SetValueAsync("awarded")
                                                            .ContinueWithOnMainThread(task =>
                                                            {
                                                                if (task.IsCompleted)
                                                                {
                                                                    Debug.Log("Guard accepted the job.");

                                                                    // 🔔 Notify the user or admin
                                                                    SendNotificationToGuard(
                                                                        guardId,
                                                                        "Slot Accepted",
                                                                        "You have accepted the job slot.",
                                                                        jobId
                                                                    );

                                                                    acceptButton.interactable = false; // 🔒 Disable after accepting
                                                                }
                                                            });
                                                    });

                                                    declineButton.onClick.AddListener(() =>
                                                    {
                                                        Debug.Log($"Declined slot: {cleanedSlot} for GuardID: {guardId}, JobID: {jobId}");
                                                        // Add your decline logic here
                                                        dbRef.Child("activejobs")
                                                           .Child(guardId)
                                                           .Child(jobId)
                                                           .Child("status")
                                                           .SetValueAsync("declined")
                                                           .ContinueWithOnMainThread(task =>
                                                           {
                                                               if (task.IsCompleted)
                                                               {
                                                                   Debug.Log("Guard declined the job.");

                                                                   SendNotificationToGuard(
                                                                       guardId,
                                                                       "Slot Declined",
                                                                       "You have declined the job slot.",
                                                                       jobId
                                                                   );

                                                                   slotDetailsPanel.SetActive(false); // Optionally close after decline
                                                               }
                                                           });
                                                    });

                                                    closesSlotsButton.onClick.AddListener(() =>
                                                    {
                                                        slotDetailsPanel.SetActive(false);
                                                    });
                                                }
                                                else
                                                {
                                                    Debug.LogWarning($"No selectedSlot found for GuardID: {guardId} under JobID: {jobId}");
                                                }
                                            }
                                        });
                                });


                            }
                        });
                    });
                }
            }
        });
    }

    public void ClearGuardList()
    {
        foreach (Transform child in guardListContainer)
        {
            Destroy(child.gameObject);
        }
    }

    void ClearContainer()
    {
        foreach (Transform child in slotContainer)
        {
            Destroy(child.gameObject);
        }
    }
    private void SendNotificationToGuard(string guardId, string title, string message, string jobId)
    {
        var notifyRef = FirebaseDatabase.DefaultInstance
            .GetReference("notifications")
            .Push();

        Dictionary<string, object> notification = new Dictionary<string, object>
    {
        { "toGuardId", guardId },
        { "title", title },
        { "message", message },
        { "timestamp", ServerValue.Timestamp },
        { "jobId", jobId }
    };

        notifyRef.SetValueAsync(notification).ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted)
            {
                Debug.Log($"📨 Notification sent: {title}");
            }
            else
            {
                Debug.LogWarning("⚠️ Failed to send notification.");
            }
        });
    }

}

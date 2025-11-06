using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections.Generic;

public class AdminSOSPanel : MonoBehaviour
{
    [Header("UI References")]
    public Transform sosListContainer;   // Vertical Layout Group
    public GameObject sosPrefab;         // Prefab with Button + 2 TextMeshProUGUI children
    public GameObject sosDetailPanel;    // Panel for details

    [Header("Popup References")]
    public GameObject sosPopupPanel;     // The popup panel for new alert
    public TextMeshProUGUI popupGuardName;
    public TextMeshProUGUI popupTimestamp;

    private DatabaseReference dbRef;
    private HashSet<string> knownAlertIds = new HashSet<string>(); // ✅ store already existing alerts


    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        // First load existing alerts so they don't trigger popup
        dbRef.Child("sosAlerts").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                foreach (var alert in task.Result.Children)
                {
                    knownAlertIds.Add(alert.Key); // mark as already known
                }
            }

            // ✅ After initial load, start listening for *new* alerts
            dbRef.Child("sosAlerts").ChildAdded += HandleNewSOSAlert;
        });
    }
    public void showSosPopup()
    {
        dbRef.Child("sosAlerts").ChildAdded += HandleNewSOSAlert;
    }

    private void HandleNewSOSAlert(object sender, ChildChangedEventArgs args)
    {

        if (args.DatabaseError != null)
        {
            Debug.LogError("Firebase Error: " + args.DatabaseError.Message);
            return;
        }

        if (args.Snapshot != null && args.Snapshot.Exists)
        {
            string alertId = args.Snapshot.Key;

            if (!knownAlertIds.Contains(alertId))
            {
                knownAlertIds.Add(alertId);

                string guardName = args.Snapshot.Child("guardName").Value?.ToString() ?? "Unknown";
                string timestamp = args.Snapshot.Child("timestampReadable").Value?.ToString() ?? "N/A";

                // Show popup
                sosPopupPanel.SetActive(true);
                popupGuardName.text = guardName;
                popupTimestamp.text = timestamp;
            }
        }
    }

    // 🔹 Call this when admin logs out
    public void OnLogout()
    {

        // Remove listener
        dbRef.Child("sosAlerts").ChildAdded -= HandleNewSOSAlert;

        // Hide popups and panels
        sosPopupPanel.SetActive(false);
        sosDetailPanel.SetActive(false);

        // Clear list if needed
        foreach (Transform child in sosListContainer)
        {
            Destroy(child.gameObject);
        }

        knownAlertIds.Clear();
    }


    public void LoadSOSAlerts()
    {
        sosDetailPanel.SetActive(true);
        sosPopupPanel.SetActive(false);

        dbRef.Child("sosAlerts").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                foreach (Transform child in sosListContainer)
                {
                    Destroy(child.gameObject); // clear old list
                }

                foreach (var alert in task.Result.Children)
                {
                    string guardName = alert.Child("guardName").Value?.ToString() ?? "Unknown";
                    string timestamp = alert.Child("timestampReadable").Value?.ToString() ?? "N/A";
                    string contactNumber = alert.Child("contactNumber").Value?.ToString() ?? "N/A";

                    // Job details
                    string assignmentDetails = alert.Child("jobDetails").Child("assignmentDetails").Value?.ToString() ?? "N/A";
                    string eventLocation = alert.Child("jobDetails").Child("eventLocation").Value?.ToString() ?? "N/A";
                    string companyName = alert.Child("jobDetails").Child("companyName").Value?.ToString() ?? "N/A";

                    GameObject itemObj = Instantiate(sosPrefab, sosListContainer);

                    // Text[0] = Guard Name, Text[1] = Timestamp
                    // Text[2] = Contact Number, Text[3] = Assignment Details
                    // Text[4] = Event Location, Text[5] = Company Name
                    TextMeshProUGUI[] texts = itemObj.GetComponentsInChildren<TextMeshProUGUI>();
                    if (texts.Length >= 6)
                    {
                        texts[0].text = "Guard Name: " + guardName;
                        texts[1].text = timestamp;
                        texts[2].text = "Contact Number: " + contactNumber;
                        texts[3].text = "Assignment Details: " + assignmentDetails;
                        texts[4].text = "Event Location: " + eventLocation;
                        texts[5].text = "Company Name: " + companyName;
                    }
                }
            }
        });
    }


    public void ClosePopup()
    {
        sosPopupPanel.SetActive(false);
        dbRef.Child("sosAlerts").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                foreach (Transform child in sosListContainer)
                {
                    Destroy(child.gameObject); // clear old list
                }

                foreach (var alert in task.Result.Children)
                {
                    string guardName = alert.Child("guardName").Value?.ToString() ?? "Unknown";
                    string timestamp = alert.Child("timestampReadable").Value?.ToString() ?? "N/A";

                    GameObject itemObj = Instantiate(sosPrefab, sosListContainer);

                    // Text[0] = Guard Name, Text[1] = Timestamp
                    TextMeshProUGUI[] texts = itemObj.GetComponentsInChildren<TextMeshProUGUI>();
                    if (texts.Length >= 2)
                    {
                        texts[0].text = guardName;
                        texts[1].text = timestamp;
                    }
                }
            }
        });
    }


}

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;

public class ListJobApplications : MonoBehaviour
{
    [Header("UI References")]
    public Transform jobListContainer;         // Vertical Layout Group container
    public GameObject jobButtonPrefab;         // Prefab with Button + TMP Text
    public Button fetchButton;                 // Trigger fetching job IDs

    private void Start()
    {
        fetchButton.onClick.AddListener(ShowJobIds);
    }

    private void ShowJobIds()
    {
        // Clear old buttons
        foreach (Transform child in jobListContainer)
        {
            Destroy(child.gameObject);
        }

        FirebaseDatabase.DefaultInstance.GetReference("jobapplications")
            .GetValueAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)
                {
                    Debug.LogError("❌ Failed to load job applications.");
                    return;
                }

                DataSnapshot rootSnapshot = task.Result;

                if (!rootSnapshot.Exists)
                {
                    Debug.Log("⚠️ No job applications found.");
                    return;
                }

                foreach (var jobSnap in rootSnapshot.Children)
                {
                    string jobId = jobSnap.Key;
                    Debug.Log($"📦 Found Job ID: {jobId}");

                    GameObject btnObj = Instantiate(jobButtonPrefab, jobListContainer);
                    btnObj.GetComponentInChildren<TextMeshProUGUI>().text = jobId;

                    btnObj.GetComponent<Button>().onClick.AddListener(() =>
                    {
                        Debug.Log($"🟢 Clicked Job ID: {jobId}");
                        // You can add logic to fetch guards for this jobId
                    });
                }
            });
    }
}

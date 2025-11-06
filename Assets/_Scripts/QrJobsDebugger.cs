using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections.Generic;

public class QrJobsViewer : MonoBehaviour
{
    [Header("Main Panel (Job List)")]
    public GameObject panel;
    public Transform contentParent;
    public GameObject jobKeyPrefab;
    public Button openButton;
    public Button closeButton;

    [Header("User List Panel")]
    public GameObject userPanel;
    public Transform userListParent;
    public GameObject userItemPrefab;
    public Button userCloseButton;

    [Header("User Detail Panel (Dates)")]
    public GameObject userDetailPanel;
    public Transform userDetailParent;
    public GameObject detailButtonPrefab;
    public Button userDetailCloseButton;

    [Header("Time Detail Panel (Times & Locations)")]
    public GameObject timeDetailPanel;      // 🆕 new panel
    public Transform timeDetailParent;      // 🆕 vertical layout parent
    public GameObject timeDetailPrefab;     // 🆕 prefab (2 TMP_Text + 1 Button)
    public Button timeDetailCloseButton;    // 🆕 close button

    private DatabaseReference dbRef;

    private void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        openButton?.onClick.AddListener(OpenPanel);
        closeButton?.onClick.AddListener(ClosePanel);
        userCloseButton?.onClick.AddListener(CloseUserPanel);
        userDetailCloseButton?.onClick.AddListener(CloseUserDetailPanel);
        timeDetailCloseButton?.onClick.AddListener(CloseTimeDetailPanel);

        panel.SetActive(false);
        userPanel.SetActive(false);
        userDetailPanel.SetActive(false);
        timeDetailPanel.SetActive(false);
    }

    // 🟢 Open main jobs panel
    public void OpenPanel()
    {
        panel.SetActive(true);
        FetchJobKeys();
    }

    // 🔴 Close main panel
    public void ClosePanel()
    {
        foreach (Transform child in contentParent)
            Destroy(child.gameObject);
        panel.SetActive(false);
    }

    // 📡 Fetch job keys
    private void FetchJobKeys()
    {
        foreach (Transform child in contentParent)
            Destroy(child.gameObject);

        dbRef.Child("QrJobsData").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError("❌ Firebase fetch failed: " + task.Exception);
                return;
            }

            DataSnapshot snapshot = task.Result;
            if (!snapshot.Exists)
            {
                Debug.Log("⚠️ No QrJobsData found.");
                return;
            }

            foreach (DataSnapshot jobSnapshot in snapshot.Children)
            {
                string jobKey = jobSnapshot.Key;

                GameObject jobItem = Instantiate(jobKeyPrefab, contentParent);
                TMP_Text jobText = jobItem.GetComponentInChildren<TMP_Text>();
                if (jobText != null)
                    jobText.text = jobKey;

                Button btn = jobItem.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => OnJobClicked(jobKey));
                }
            }
        });
    }

    // 🧭 When job key clicked → open users panel
    private void OnJobClicked(string jobKey)
    {
        foreach (Transform child in userListParent)
            Destroy(child.gameObject);

        userPanel.SetActive(true);

        dbRef.Child("QrJobsData").Child(jobKey).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError("❌ Failed to fetch job data: " + task.Exception);
                return;
            }

            DataSnapshot jobSnapshot = task.Result;
            if (!jobSnapshot.Exists) return;

            foreach (DataSnapshot userSnapshot in jobSnapshot.Children)
            {
                string userId = userSnapshot.Key;
                GameObject userItem = Instantiate(userItemPrefab, userListParent);
                TMP_Text userText = userItem.GetComponentInChildren<TMP_Text>();
                if (userText != null)
                    userText.text = $"👤 {userId}";

                Button btn = userItem.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => OnUserClicked(jobKey, userId));
                }
            }
        });
    }

    // 📅 When user clicked → show all date entries
    private void OnUserClicked(string jobKey, string userId)
    {
        foreach (Transform child in userDetailParent)
            Destroy(child.gameObject);

        userDetailPanel.SetActive(true);

        dbRef.Child("QrJobsData").Child(jobKey).Child(userId)
            .GetValueAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)
                {
                    Debug.LogError("❌ Failed to fetch user detail data: " + task.Exception);
                    return;
                }

                DataSnapshot userSnapshot = task.Result;
                if (!userSnapshot.Exists) return;

                foreach (DataSnapshot dateSnapshot in userSnapshot.Children)
                {
                    string dateKey = dateSnapshot.Key;

                    GameObject detailItem = Instantiate(detailButtonPrefab, userDetailParent);
                    TMP_Text text = detailItem.GetComponentInChildren<TMP_Text>();
                    if (text != null)
                        text.text = $"📅 {dateKey}";

                    Button btn = detailItem.GetComponent<Button>();
                    if (btn != null)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.onClick.AddListener(() =>
                        {
                            OnDateClicked(jobKey, userId, dateKey);
                        });
                    }
                }
            });
    }

    // 🕒 When date clicked → show time entries in new panel
    private void OnDateClicked(string jobKey, string userId, string dateKey)
    {
        foreach (Transform child in timeDetailParent)
            Destroy(child.gameObject);

        timeDetailPanel.SetActive(true);

        dbRef.Child("QrJobsData").Child(jobKey).Child(userId).Child(dateKey)
            .GetValueAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)
                {
                    Debug.LogError("❌ Failed to fetch time data: " + task.Exception);
                    return;
                }

                DataSnapshot dateSnapshot = task.Result;
                if (!dateSnapshot.Exists)
                {
                    Debug.Log($"⚠️ No data under {dateKey}");
                    return;
                }

                foreach (DataSnapshot timeSnapshot in dateSnapshot.Children)
                {
                    string timeKey = timeSnapshot.Key;

                    string siteName = timeSnapshot.Child("siteName").Exists ? timeSnapshot.Child("siteName").Value.ToString() : "N/A";
                    string lat = timeSnapshot.Child("latitude").Exists ? timeSnapshot.Child("latitude").Value.ToString() : "";
                    string lng = timeSnapshot.Child("longitude").Exists ? timeSnapshot.Child("longitude").Value.ToString() : "";

                    Debug.Log($"🕒 Time Snapshot Found → Key: {timeKey}, Site: {siteName}, Lat: {lat}, Lng: {lng}");

                    // 🧩 Create prefab item
                    GameObject timeItem = Instantiate(timeDetailPrefab, timeDetailParent);
                    if (timeItem == null)
                    {
                        Debug.LogError("❌ Failed to instantiate timeDetailPrefab!");
                        continue;
                    }

                    TMP_Text[] texts = timeItem.GetComponentsInChildren<TMP_Text>(true);
                    Debug.Log($"📜 Found {texts.Length} TMP_Text components inside prefab.");

                    if (texts.Length >= 2)
                    {
                        texts[0].text = $"{timeKey}";
                        texts[1].text = $"{siteName}";
                        Debug.Log($"✅ Set texts → Time: {texts[0].text}, Site: {texts[1].text}");
                    }
                    else
                    {
                        Debug.LogWarning("⚠️ timeDetailPrefab does not contain two TMP_Text components!");
                    }

                    // 📍 Open location in Google Maps
                    Button openMapBtn = timeItem.GetComponentInChildren<Button>(true);
                    if (openMapBtn != null)
                    {
                        Debug.Log($"🧭 Button found inside prefab for time {timeKey}");

                        openMapBtn.onClick.RemoveAllListeners();
                        openMapBtn.onClick.AddListener(() =>
                        {
                            Debug.Log($"🖱️ Map button clicked for: {timeKey}, Site: {siteName}");
                            Debug.Log($"🌍 lat='{lat}', lng='{lng}'");

                            if (!string.IsNullOrEmpty(lat) && !string.IsNullOrEmpty(lng))
                            {
                                string url = $"https://www.google.com/maps?q={lat},{lng}";
                                Debug.Log($"🌐 Opening URL: {url}");
                                Application.OpenURL(url);
                            }
                            else
                            {
                                Debug.LogWarning($"⚠️ No location data for {timeKey}");
                            }
                        });
                    }
                    else
                    {
                        Debug.LogWarning($"⚠️ No Button component found in prefab for time {timeKey}");
                    }
                }

            });
    }

    // 🔙 Close panels
    private void CloseUserPanel()
    {
        foreach (Transform child in userListParent)
            Destroy(child.gameObject);
        userPanel.SetActive(false);
    }

    private void CloseUserDetailPanel()
    {
        foreach (Transform child in userDetailParent)
            Destroy(child.gameObject);
        userDetailPanel.SetActive(false);
    }

    private void CloseTimeDetailPanel()
    {
        foreach (Transform child in timeDetailParent)
            Destroy(child.gameObject);
        timeDetailPanel.SetActive(false);
    }
}

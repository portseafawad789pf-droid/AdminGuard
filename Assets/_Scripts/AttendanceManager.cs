using UnityEngine;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;
using UnityEngine.UI;
using System.Collections;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System;
using UnityEngine.Networking;

public class AttendanceManager : MonoBehaviour
{
    private DatabaseReference dbRef;

    [Header("UI References")]
    public Transform nameListContainer;
    public GameObject nameTextPrefab;

    [Header("Assignment Elements")]
    public GameObject assignmentButtonPrefab;
    public Transform assignmentContainer;

    [Header("Job Detail UI")]
    public GameObject jobDetailPrefab;         // Prefab with a TMP_Text child
    public Transform jobDetailContainer;       // VerticalLayoutGroup to show job children
    public GameObject publicPanel;             // Panel to show when job is clicked
    private string selectedGuardId; // stores the currently selected guard
    public Button closeRateButton;
    public Button closeChatButton;
    public GameObject rateGuardPanel;
    public GameObject chatPanel;

    [Header("Rating UI")]
    //public Button[] starButtons; // Set in inspector from Star1 to Star5
    public Button submitRatingButton;

    private int selectedRating = 0;
    private string selectedDateForRating = "";
    private string selectedJobIdForRating = "";
    private string selectedGuardIdForRating = "";
    // 🔹 Rating dropdowns
    public TMP_Dropdown vigilanceDropdown;
    public TMP_Dropdown punctualityDropdown;
    public TMP_Dropdown communicationDropdown;
    public TMP_Dropdown appearanceDropdown;

    [Header("Chat UI")]
    public TMP_InputField chatInputField;
    public Button sendChatButton;
    public Transform chatContentContainer; // ScrollView content
    public GameObject chatMessagePrefab; // Simple prefab with a TMP_Text inside
    public RawImage checkInPreviewImage;   // assign in inspector
    public GameObject imagePanel;          // assign in inspector
    public Button closeImageButton;
    public TMP_Text checkInDisplayText; // assign in Inspector


    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        closeRateButton.onClick.AddListener(() => rateGuardPanel.SetActive(false));
        closeChatButton.onClick.AddListener(() => chatPanel.SetActive(false));
        SetupDropdown(vigilanceDropdown);
        SetupDropdown(punctualityDropdown);
        SetupDropdown(communicationDropdown);
        SetupDropdown(appearanceDropdown);

        submitRatingButton.onClick.AddListener(SubmitRatingToFirebase);
        closeChatButton.onClick.AddListener(() =>
        {
            rateGuardPanel.SetActive(false);
            selectedRating = 0;
        });
    }
    private void SetupDropdown(TMP_Dropdown dropdown)
    {
        if (dropdown == null) return;

        dropdown.ClearOptions();
        var options = new System.Collections.Generic.List<string>();

        for (int i = 1; i <= 5; i++)
        {
            options.Add(i.ToString());
        }

        dropdown.AddOptions(options);

        // Default to index 0 → "1"
        dropdown.value = 0;
    }
    public void SetupRateButton(GameObject itemGO, string date, string jobId, string selectedGuardId)
    {
        Button rateButton = itemGO.transform.Find("RateButton")?.GetComponent<Button>();
        if (rateButton != null)
        {
            string capturedDate = date;
            string capturedJobId = jobId;
            string capturedGuardId = selectedGuardId;

            rateButton.onClick.RemoveAllListeners();
            rateButton.onClick.AddListener(() =>
            {
                selectedDateForRating = capturedDate;
                selectedJobIdForRating = capturedJobId;
                selectedGuardIdForRating = capturedGuardId;

                // Reset dropdowns to default (index 0)
                vigilanceDropdown.value = 0;
                punctualityDropdown.value = 0;
                communicationDropdown.value = 0;
                appearanceDropdown.value = 0;

                rateGuardPanel.SetActive(true);
            });
        }
    }

    public void FetchAllGuardIds()
    {
        StartCoroutine(FetchAllGuardIdsAndNames());
    }

    IEnumerator FetchAllGuardIdsAndNames()
    {
        foreach (Transform child in nameListContainer)
            Destroy(child.gameObject);

        var attendanceTask = dbRef.Child("attendance").GetValueAsync();
        yield return new WaitUntil(() => attendanceTask.IsCompleted);

        if (attendanceTask.Exception != null)
        {
            Debug.LogError("❌ Failed to fetch attendance data.");
            yield break;
        }

        DataSnapshot attendanceSnapshot = attendanceTask.Result;

        foreach (DataSnapshot guardSnapshot in attendanceSnapshot.Children)
        {
            string guardId = guardSnapshot.Key;

            var nameTask = dbRef.Child("guardusers").Child(guardId).Child("name").GetValueAsync();
            yield return new WaitUntil(() => nameTask.IsCompleted);

            string guardName = nameTask.Result.Exists ? nameTask.Result.Value.ToString() : "Name not found";

            GameObject nameTextGO = Instantiate(nameTextPrefab, nameListContainer);
            TextMeshProUGUI tmp = nameTextGO.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
                tmp.text = guardName;

            Button btn = nameTextGO.GetComponent<Button>();
            if (btn != null)
            {
                string capturedGuardId = guardId;
                btn.onClick.AddListener(() =>
                {
                    Debug.Log($"🧍 Clicked Guard: {guardName} (ID: {capturedGuardId})");
                    assignmentContainer.gameObject.SetActive(true);
                    publicPanel.SetActive(false);
                    selectedGuardId = capturedGuardId;
                    StartCoroutine(FetchAndDisplayJobIds(capturedGuardId));
                });
            }
        }
    }

    IEnumerator FetchAndDisplayJobIds(string guardId)
    {
        foreach (Transform child in assignmentContainer)
            Destroy(child.gameObject);

        var task = dbRef.Child("attendance").Child(guardId).GetValueAsync();
        yield return new WaitUntil(() => task.IsCompleted);

        if (task.Exception != null)
        {
            Debug.LogError($"❌ Failed to fetch job IDs for guard: {guardId}");
            yield break;
        }

        DataSnapshot attendanceSnapshot = task.Result;

        // ✅ Fetch guard "name"
        string guardName = "Unknown";
        var guardTask = dbRef.Child("guardusers").Child(guardId).Child("name").GetValueAsync();
        yield return new WaitUntil(() => guardTask.IsCompleted);

        if (guardTask.Exception == null && guardTask.Result.Exists)
        {
            guardName = guardTask.Result.Value?.ToString() ?? "Unknown";
        }

        foreach (DataSnapshot jobSnapshot in attendanceSnapshot.Children)
        {
            string jobId = jobSnapshot.Key;

            var assignmentTask = dbRef.Child("jobs").Child(jobId).Child("assignmentDetails").GetValueAsync();
            yield return new WaitUntil(() => assignmentTask.IsCompleted);

            string assignmentDetailsText = "No Details";

            if (assignmentTask.Exception != null)
            {
                Debug.LogWarning($"⚠️ Error fetching assignmentDetails for Job ID {jobId}");
            }
            else if (assignmentTask.Result.Exists)
            {
                if (assignmentTask.Result.HasChildren)
                {
                    assignmentDetailsText = "[Multiple Fields]";
                    foreach (var detail in assignmentTask.Result.Children)
                    {
                        assignmentDetailsText += $"\n{detail.Key}: {detail.Value}";
                    }
                }
                else
                {
                    assignmentDetailsText = assignmentTask.Result.Value?.ToString() ?? "N/A";
                }
            }

            Debug.Log($"📝 Guard: {guardName} | assignmentDetails: {assignmentDetailsText}");

            GameObject btnGO = Instantiate(assignmentButtonPrefab, assignmentContainer);
            TextMeshProUGUI text = btnGO.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
                text.text = $"{guardName}\n{assignmentDetailsText}"; // ✅ Show name instead of JobId

            Button btn = btnGO.GetComponent<Button>();
            if (btn != null)
            {
                string capturedJobId = jobId;
                btn.onClick.AddListener(() =>
                {
                    Debug.Log($"📦 Clicked Job: {capturedJobId}, loading full details...");
                    assignmentContainer.gameObject.SetActive(false);
                    publicPanel.SetActive(true); // Show panel immediately
                    StartCoroutine(FetchFullJobDetails(capturedJobId));
                });
            }
        }
    }


    IEnumerator FetchFullJobDetails(string jobId)
    {
        foreach (Transform child in jobDetailContainer)
            Destroy(child.gameObject);

        string guardId = selectedGuardId;

        var attendanceTask = dbRef.Child("attendance").Child(guardId).Child(jobId).GetValueAsync();
        yield return new WaitUntil(() => attendanceTask.IsCompleted);

        if (attendanceTask.Exception != null || !attendanceTask.Result.Exists)
        {
            Debug.LogError($"❌ Failed to fetch attendance for Job ID: {jobId} and Guard ID: {guardId}");
            yield break;
        }

        // ✅ Step 1: Parse dates and sort descending
        List<DataSnapshot> sortedDates = attendanceTask.Result.Children.ToList();
        sortedDates.Sort((a, b) =>
        {
            if (DateTime.TryParse(b.Key, out DateTime dateB) && DateTime.TryParse(a.Key, out DateTime dateA))
                return dateB.CompareTo(dateA); // descending
            else
                return string.Compare(b.Key, a.Key); // fallback
        });

        // ✅ Step 2: Fetch job details (assignmentDetails + eventLocation)
        string assignmentDetails = "N/A";
        string eventLocation = "N/A";
        string postcode = "N/A";
        string breakTime = "N/A";

        var jobTask = dbRef.Child("jobs").Child(jobId).GetValueAsync();
        yield return new WaitUntil(() => jobTask.IsCompleted);

        if (jobTask.Exception == null && jobTask.Result.Exists)
        {
            DataSnapshot jobSnap = jobTask.Result;

            if (jobSnap.Child("assignmentDetails").Exists)
                assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString();

            if (jobSnap.Child("eventLocation").Exists)
                eventLocation = jobSnap.Child("eventLocation").Value?.ToString();

            if (jobSnap.Child("postcode").Exists)
                postcode = jobSnap.Child("postcode").Value?.ToString();
            
            if (jobSnap.Child("breakTime").Exists)
                breakTime = jobSnap.Child("breakTime").Value?.ToString();
        }

        foreach (DataSnapshot dateSnapshot in sortedDates)
        {
            string date = dateSnapshot.Key;
            string checkIn = "", checkOut = "", lateIn = "", checkInPic = "";
            double lat = 0, lng = 0;

            foreach (var field in dateSnapshot.Children)
            {
                switch (field.Key)
                {
                    case "checkIn": checkIn = field.Value.ToString(); break;
                    case "checkOut": checkOut = field.Value.ToString(); break;
                    case "lateIn": lateIn = field.Value.ToString(); break;
                    case "checkinpic": checkInPic = field.Value.ToString(); break; // 👈 NEW
                    case "location":
                        if (field.Value is Dictionary<string, object> locDict)
                        {
                            if (locDict.ContainsKey("lat")) lat = Convert.ToDouble(locDict["lat"]);
                            if (locDict.ContainsKey("lng")) lng = Convert.ToDouble(locDict["lng"]);
                        }
                        break;
                }
            }

            // Instantiate and insert at top
            GameObject itemGO = Instantiate(jobDetailPrefab);
            itemGO.transform.SetParent(jobDetailContainer, false);
            itemGO.transform.SetSiblingIndex(0); // latest at top

            TMP_Text[] texts = itemGO.GetComponentsInChildren<TMP_Text>(true);
            foreach (var text in texts)
            {
                if (text.name == "Text0") text.text = checkIn;
                else if (text.name == "Text1") text.text = checkOut;
                else if (text.name == "Text3") text.text = lateIn;
                else if (text.name == "Text4") text.text = date;
                else if (text.name == "Text5") text.text =
                    $"Assignment: {assignmentDetails}\nLocation: {eventLocation}\nPostcode: {postcode}\nBreak Time: {breakTime}";
            }
            // 📍 View Location Button
            Button viewButton = itemGO.transform.Find("ViewButton")?.GetComponent<Button>();
            if (viewButton != null)
            {
                double capturedLat = lat;
                double capturedLng = lng;
                viewButton.onClick.RemoveAllListeners();
                viewButton.onClick.AddListener(() =>
                {
                    string mapsUrl = $"https://www.google.com/maps?q={capturedLat},{capturedLng}";
                    Application.OpenURL(mapsUrl);
                });
            }

            // 🖼️ View Check-In Image Button
            Button viewImgButton = itemGO.transform.Find("ViewCheckInImg")?.GetComponent<Button>();
            if (viewImgButton != null)
            {
                if (!string.IsNullOrEmpty(checkInPic))
                {
                    string capturedImgUrl = checkInPic;
                    Debug.Log($"✅ Found ViewCheckInImg button for {date}, URL = {capturedImgUrl}");

                    viewImgButton.onClick.RemoveAllListeners();
                    string capturedCheckIn = checkIn; // 👈 capture checkIn for this row
                    viewImgButton.onClick.RemoveAllListeners();
                    viewImgButton.onClick.AddListener(() =>
                    {
                        Debug.Log($"🖱️ ViewCheckInImg clicked! Loading URL: {capturedImgUrl}");
                        StartCoroutine(LoadImageFromUrl(capturedImgUrl));

                        // ✅ Always update text when button is clicked
                        if (checkInDisplayText != null)
                        {
                            checkInDisplayText.text = $"{capturedCheckIn}";
                            Debug.Log($"🕒 Updated Check-In Display: {capturedCheckIn}");
                        }
                    });
                }
                else
                {
                    Debug.LogWarning($"⚠️ No checkInPic found for {date}");
                    viewImgButton.onClick.RemoveAllListeners();
                    viewImgButton.interactable = false; // disable if no image
                }
            }
            else
            {
                Debug.LogError("❌ ViewCheckInImg button not found inside prefab!");
            }


            // ⭐ Rating Button (kept disabled)
            Button rateButton = itemGO.transform.Find("RateButton")?.GetComponent<Button>();
            if (rateButton != null)
            {
                rateButton.onClick.RemoveAllListeners();
                rateButton.onClick.AddListener(() =>
                {
                    rateGuardPanel.SetActive(true);
                });
            }

            // 💬 Chat Button
            Button chatButton = itemGO.transform.Find("ChatButton")?.GetComponent<Button>();
            if (chatButton != null)
            {
                chatButton.onClick.RemoveAllListeners();
                chatButton.onClick.AddListener(() =>
                {
                    chatPanel.SetActive(true);
                    string chatPartnerId = selectedGuardId;
                    StartChatWithUser(chatPartnerId);
                });
            }
        }

        // ✅ Close button resets image
        if (closeImageButton != null)
        {
            closeImageButton.onClick.RemoveAllListeners();
            closeImageButton.onClick.AddListener(() =>
            {
                if (checkInPreviewImage != null)
                    checkInPreviewImage.texture = null; // reset
                imagePanel.SetActive(false);
                checkInDisplayText.gameObject.SetActive(false);
            });
        }

        publicPanel.SetActive(true);
        publicPanel.SetActive(true);
    }

    // 👇 Coroutine to load image into RawImage
    IEnumerator LoadImageFromUrl(string url)
    {
        Debug.Log($"🌐 Starting image download: {url}");
        imagePanel.SetActive(true);
        using (UnityEngine.Networking.UnityWebRequest www = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                Debug.LogError($"❌ Failed to load image: {www.error}");
            }
            else
            {
                Texture2D texture = DownloadHandlerTexture.GetContent(www);
                checkInPreviewImage.texture = texture;
                Debug.Log($"✅ Image loaded successfully, size = {texture.width}x{texture.height}");
                checkInDisplayText.gameObject.SetActive(true);
            }
        }
    }



    private void StartChatWithUser(string guardId)
    {
        chatInputField.text = "";
        sendChatButton.onClick.RemoveAllListeners();

        // Listen to new messages
        ListenForMessages(guardId);

        // Send button logic
        sendChatButton.onClick.AddListener(() =>
        {
            string message = chatInputField.text.Trim();
            if (string.IsNullOrEmpty(message)) return;

            SendMessageToFirebase(guardId, message);
            chatInputField.text = "";
        });
    }
    private void ListenForMessages(string receiverId)
    {
        dbRef.Child("chat").Child(receiverId).ValueChanged += (object sender, ValueChangedEventArgs args) =>
        {
            foreach (Transform child in chatContentContainer)
                Destroy(child.gameObject);

            if (args.Snapshot == null || !args.Snapshot.Exists) return;

            foreach (var messageSnapshot in args.Snapshot.Children)
            {
                string messageSender = messageSnapshot.Child("sender").Value?.ToString();
                string text = messageSnapshot.Child("message").Value?.ToString();

                GameObject msgGO = Instantiate(chatMessagePrefab, chatContentContainer);
                TMP_Text tmp = msgGO.GetComponentInChildren<TMP_Text>();
                tmp.text = (messageSender == Firebase.Auth.FirebaseAuth.DefaultInstance.CurrentUser.UserId ? "You: " : "Guard: ") + text;
            }
        };
    }


    private void SendMessageToFirebase(string receiverId, string message)
    {
        string senderId = Firebase.Auth.FirebaseAuth.DefaultInstance.CurrentUser.UserId;
        string timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");

        Dictionary<string, object> messageData = new Dictionary<string, object>
    {
        { "sender", senderId },
        { "message", message },
        { "timestamp", timestamp }
    };

        dbRef.Child("chat").Child(receiverId).Child(timestamp).SetValueAsync(messageData).ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted)
            {
                Debug.Log("✅ Message sent to chat");
            }
            else
            {
                Debug.LogError("❌ Failed to send message");
            }
        });
    }

    void SubmitRatingToFirebase()
    {
        int vigilance = vigilanceDropdown.value;     // Assumes dropdown options are "Select", 1, 2, 3, 4, 5
        int punctuality = punctualityDropdown.value;
        int communication = communicationDropdown.value;
        int appearance = appearanceDropdown.value;

        string firebasePath = $"attendance/{selectedGuardIdForRating}/{selectedJobIdForRating}/{selectedDateForRating}/ratings";
        DatabaseReference ratingRef = FirebaseDatabase.DefaultInstance.GetReference(firebasePath);

        RatingData ratingsData = new RatingData
        {
            Vigilance = vigilance,
            Punctuality = punctuality,
            Communication = communication,
            Appearance = appearance
        };

        string jsonData = JsonUtility.ToJson(ratingsData);

        // 🔎 Debug before uploading
        Debug.Log($"📍 Firebase Path: {firebasePath}");
        Debug.Log($"📝 Ratings Data: {jsonData}");

        ratingRef.SetRawJsonValueAsync(jsonData).ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted)
            {
                Debug.Log("✅ Ratings saved to Firebase.");
                rateGuardPanel.SetActive(false);

                // Refresh UI
                StartCoroutine(FetchFullJobDetails(selectedJobIdForRating));
            }
            else
            {
                Debug.LogError("❌ Failed to save ratings.");
            }
        });
    }

}
[System.Serializable]
public class RatingData
{
    public int Vigilance;
    public int Punctuality;
    public int Communication;
    public int Appearance;
}

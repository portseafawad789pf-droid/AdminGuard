using UnityEngine;
using UnityEngine.UI;
using Firebase.Database;
using Firebase.Extensions;
using UI.Dates;
using System;
using TMPro;

public class DailySchedule : MonoBehaviour
{
    public Button fetchButton; // assign in Inspector if needed
    private DatabaseReference dbRef;

    [Header("UI References")]
    public DatePicker datePicker;   // single date picker (assign in Inspector)
    public Transform contentParent;   
    public GameObject buttonPrefab;
    public GameObject AttendencePanel;
    private string selectedDateStr = null; // formatted as in DB
    public TextMeshProUGUI debugTextUI;
    public Button viewLocationButton;
    public TextMeshProUGUI todayDateText;

    [Header("Debug Texts (assign in Inspector)")]
    public TextMeshProUGUI bookInText;
    public TextMeshProUGUI bookOffText;
    public TextMeshProUGUI lateInText;
    public TextMeshProUGUI shiftTimeText;
    public TextMeshProUGUI workedHoursText;
    public TextMeshProUGUI assignmentDetailsText;
    public TextMeshProUGUI eventLocationText;
    public TextMeshProUGUI postcodeText;
    public TextMeshProUGUI breakTimeText;

    [Header("Location")]
    public Button showLocationButton;
    private double storedLat = 0;
    private double storedLng = 0;
    private bool hasLocation = false;



    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        if (showLocationButton != null)
        {
            showLocationButton.onClick.AddListener(ShowLocationOnMap);
            showLocationButton.gameObject.SetActive(false); // hide until coords exist
        }
        // ✅ Set today's date
        DateTime today = DateTime.Today;
        selectedDateStr = today.ToString("yyyy-MM-dd");

        if (todayDateText != null)
            todayDateText.text = today.ToString("dd MMMM yyyy"); // e.g., "22 September 2025"

        Debug.Log($"📅 Auto-loading today’s schedule for {selectedDateStr}");
        Debug.Log("✅ DailySchedule ready. Click the button or call FetchDailySchedule().");
        FetchDailySchedule();
    }

    private bool TryUpdateSelectedDate()
    {
        if (datePicker == null)
        {
            Debug.LogWarning("⚠️ DatePicker is not assigned!");
            return false;
        }

        DateTime? selectedDate = datePicker.SelectedDate;

        if (selectedDate.HasValue)
        {
            // Format to match DB string (adjust if your DB uses another format)
            selectedDateStr = selectedDate.Value.ToString("yyyy-MM-dd");
            Debug.Log($"📅 Selected Date → {selectedDate.Value:dd MMMM yyyy} (DB format: {selectedDateStr})");
            return true;
        }
        else
        {
            Debug.Log("❌ No date selected.");
            return false;
        }
    }

    public void FetchDailySchedule()
    {
        // 🔹 Clear old buttons before adding new ones
        foreach (Transform child in contentParent)
            Destroy(child.gameObject);

        if (string.IsNullOrEmpty(selectedDateStr))
        {
            Debug.LogError("❌ No date selected.");
            return;
        }

        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError("❌ DB Error: " + task.Exception);
                return;
            }

            if (!task.Result.Exists)
            {
                Debug.LogWarning("⚠️ No data under /activejobs.");
                return;
            }

            foreach (DataSnapshot guardSnap in task.Result.Children)
            {
                string guardId = guardSnap.Key;

                foreach (DataSnapshot jobSnap in guardSnap.Children)
                {
                    string jobId = jobSnap.Key;
                    string status = jobSnap.Child("status").Value?.ToString() ?? "N/A";
                    string selectedSlot = jobSnap.Child("selectedSlot").Value?.ToString() ?? "N/A";

                    // 🔹 Fetch job date from /jobs/{jobId}
                    dbRef.Child("jobs").Child(jobId).Child("date").GetValueAsync().ContinueWithOnMainThread(dateTask =>
                    {
                        if (dateTask.IsFaulted || !dateTask.Result.Exists) return;

                        string jobDate = dateTask.Result.Value?.ToString() ?? "N/A";

                        // ✅ Match only if status is correct AND date matches today
                        if ((status == "completed" || status == "awarded") && jobDate == selectedDateStr)
                        {
                            // Fetch guard name from guardusers
                            dbRef.Child("guardusers").Child(guardId).Child("name").GetValueAsync().ContinueWithOnMainThread(nameTask =>
                            {
                                string guardName = "Unknown";
                                if (nameTask.IsCompleted && nameTask.Result.Exists)
                                    guardName = nameTask.Result.Value?.ToString() ?? "Unnamed";

                                string displayTime = selectedSlot;
                                int colonIndex = selectedSlot.IndexOf(':');
                                int parenIndex = selectedSlot.IndexOf('(');
                                if (colonIndex >= 0)
                                {
                                    if (parenIndex > colonIndex)
                                        displayTime = selectedSlot.Substring(colonIndex + 1, parenIndex - colonIndex - 1).Trim();
                                    else
                                        displayTime = selectedSlot.Substring(colonIndex + 1).Trim();
                                }

                                GameObject newButton = Instantiate(buttonPrefab, contentParent);
                                TextMeshProUGUI[] texts = newButton.GetComponentsInChildren<TextMeshProUGUI>();
                                if (texts.Length >= 2)
                                {
                                    texts[0].text = guardName;
                                    texts[1].text = displayTime;
                                }

                                Button btn = newButton.GetComponent<Button>();
                                if (btn != null)
                                {
                                    btn.onClick.AddListener(() =>
                                    {
                                        string attendancePath = $"attendance/{guardId}/{jobId}/{selectedDateStr}";
                                        dbRef.Child(attendancePath).GetValueAsync().ContinueWithOnMainThread(attTask =>
                                        {
                                            if (!attTask.IsCompleted || !attTask.Result.Exists) return;

                                            DataSnapshot attSnap = attTask.Result;
                                            if (debugTextUI != null) debugTextUI.text = "";
                                            if (AttendencePanel != null) AttendencePanel.SetActive(true);

                                            LogSnapshot(attSnap);
                                            ParseSnapshot(attSnap);
                                            FetchAndBindGuardLocation(guardId);
                                            FetchJobDetails(jobId);
                                        });
                                    });
                                }

                                Debug.Log($"✅ MATCH: Guard {guardId} ({guardName}) | Job {jobId} | Status: {status} | Date: {jobDate}");
                            });
                        }
                    });
                }
            }
        });
    }
    private void ParseSnapshot(DataSnapshot snapshot)
    {
        hasLocation = false;
        storedLat = 0;
        storedLng = 0;

        foreach (DataSnapshot child in snapshot.Children)
        {
            string key = child.Key;
            string value = child.Value?.ToString() ?? "N/A";

            if (key == "shiftStartTime" || key == "ratings") continue;

            // direct checkIn/checkOut formatting
            if (key == "checkIn" || key == "checkOut")
            {
                string[] parts = value.Split(' ');
                if (parts.Length >= 3)
                    value = parts[1] + " " + parts[2];
            }

            switch (key)
            {
                case "checkIn": if (bookInText) bookInText.text = $"{value}"; break;
                case "checkOut": if (bookOffText) bookOffText.text = $"{value}"; break;
                case "lateIn": if (lateInText) lateInText.text = $"{value}"; break;
                case "shiftTime": if (shiftTimeText) shiftTimeText.text = $"{value}"; break;
                case "workedHours": if (workedHoursText) workedHoursText.text = $"{value}"; break;
                case "assignmentDetails": if (assignmentDetailsText) assignmentDetailsText.text = $"{value}"; break;
                case "eventLocation": if (eventLocationText) eventLocationText.text = $"{value}"; break;
                case "postcode": if (postcodeText) postcodeText.text = $"{value}"; break;
                case "breakTime": if (breakTimeText) breakTimeText.text = $"{value}"; break;

                // nested object handling
                case "checkInlocation":
                case "checkOutlocation":
                    double lat, lng;
                    string latStr = child.Child("lat").Value?.ToString();
                    string lngStr = child.Child("lng").Value?.ToString();

                    if (!string.IsNullOrEmpty(latStr) && double.TryParse(latStr, out lat) &&
                        !string.IsNullOrEmpty(lngStr) && double.TryParse(lngStr, out lng))
                    {
                        storedLat = lat;
                        storedLng = lng;
                        hasLocation = true;
                    }
                    break;
            }
        }

        if (showLocationButton != null)
            showLocationButton.gameObject.SetActive(hasLocation);
    }


    // 🔘 Called when Location button is clicked
    private void ShowLocationOnMap()
    {
        if (!hasLocation) return;

        string url = $"https://www.google.com/maps?q={storedLat},{storedLng}";
        Application.OpenURL(url);
    }

    // ✅ NEW method for job details
    private void FetchJobDetails(string jobId)
    {
        dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
        {
            if (jobTask.IsFaulted)
            {
                Debug.LogError("❌ Error fetching job details: " + jobTask.Exception);
                return;
            }
            if (!jobTask.IsCompleted || !jobTask.Result.Exists)
            {
                Debug.LogWarning($"⚠️ No job details found for Job ID: {jobId}");
                return;
            }
            DataSnapshot jobSnap = jobTask.Result;
            string assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "N/A";
            string eventLocation = jobSnap.Child("eventLocation").Value?.ToString() ?? "N/A";
            string postcode = jobSnap.Child("postcode").Value?.ToString() ?? "N/A";
            string breakTime = jobSnap.Child("breakTime").Value?.ToString() ?? "N/A";
            Debug.Log($"📌 Site Details — Assignment: {assignmentDetails}, Event Location: {eventLocation}, Postcode: {postcode}, Break Time: {breakTime}");
            // ✅ Update UI Text fields directly here
            if (assignmentDetailsText) assignmentDetailsText.text = $"• Assignment Details {assignmentDetails}";
            if (eventLocationText) eventLocationText.text = $"• Event Location {eventLocation}";
            if (postcodeText) postcodeText.text = $"• Postcode {postcode}";
            if (breakTimeText) breakTimeText.text = $"• Break Time {breakTime}";
            // Keep your debug panel too
            if (debugTextUI != null)
            {
                debugTextUI.text += $"<b><size=110%>--- Job Details ---</size></b>\n\n";
                debugTextUI.text += $"<b><size=105%>• Assignment Details</size></b>\n{assignmentDetails}\n";
                debugTextUI.text += $"<b><size=105%>• Event Location</size></b>\n{eventLocation}\n";
                debugTextUI.text += $"<b><size=105%>• Postcode</size></b>\n{postcode}\n";
                debugTextUI.text += $"<b><size=105%>• Break Time</size></b>\n{breakTime}\n";
            }
        });
    }

    // 👇 Helper method to fetch guard location and bind button
    private void FetchAndBindGuardLocation(string guardId)
    {
        dbRef.Child("guardusers").Child(guardId).Child("currentLocation").GetValueAsync().ContinueWithOnMainThread(locTask =>
        {
            if (locTask.IsFaulted)
            {
                Debug.LogError("❌ Error fetching guard location: " + locTask.Exception);
                return;
            }

            if (!locTask.IsCompleted || !locTask.Result.Exists)
            {
                Debug.LogWarning($"⚠️ No location data found for Guard: {guardId}");
                return;
            }

            DataSnapshot locSnap = locTask.Result;

            string latStr = locSnap.Child("latitude").Value?.ToString();
            string lonStr = locSnap.Child("longitude").Value?.ToString();

            if (string.IsNullOrEmpty(latStr) || string.IsNullOrEmpty(lonStr))
            {
                Debug.LogWarning("⚠️ Location data missing latitude/longitude.");
                return;
            }

            double latitude, longitude;
            if (!double.TryParse(latStr, out latitude) || !double.TryParse(lonStr, out longitude))
            {
                Debug.LogError("❌ Failed to parse latitude/longitude.");
                return;
            }

            Debug.Log($"📍 Guard Location: Lat={latitude}, Lon={longitude}");

            // Bind button to open Google Maps
            if (viewLocationButton != null)
            {
                viewLocationButton.onClick.RemoveAllListeners(); // prevent duplicates
                viewLocationButton.onClick.AddListener(() =>
                {
                    string url = $"https://www.google.com/maps?q={latitude},{longitude}";
                    Application.OpenURL(url);
                });

                viewLocationButton.gameObject.SetActive(true);
            }
        });
    }
    // 🔹 Recursive snapshot logger
    private void LogSnapshot(DataSnapshot snapshot, string indent = "")
    {
        foreach (DataSnapshot child in snapshot.Children)
        {
            string key = child.Key;

            if (child.HasChildren)
            {
                string formattedKey = FormatKey(key);
                string logMsg = $"{indent}🔹 {formattedKey}:";

                Debug.Log(logMsg);

                if (debugTextUI != null)
                {
                    debugTextUI.text += $"<b><size=105%>• {formattedKey}</size></b>\n\n";
                }

                // Recurse deeper
                LogSnapshot(child, indent + "   ");
            }
            else
            {
                string value = child.Value != null ? child.Value.ToString() : "N/A";
                string formattedKey = FormatKey(key);

                // 🟢 Handle Book In / Book Off: remove date, keep only time
                if (key == "checkIn" || key == "checkOut")
                {
                    string[] parts = value.Split(' ');
                    if (parts.Length >= 3)
                    {
                        // Example: "2025-08-05 11:05 AM" → "11:05 AM"
                        value = parts[1] + " " + parts[2];
                    }
                }

                Debug.Log($"{indent}{formattedKey} = {value}");

                if (debugTextUI != null)
                {
                    debugTextUI.text += $"<b><size=105%>• {formattedKey}</size></b>\n";
                    debugTextUI.text += $"{value}\n";
                }
            }
        }
    }

    private string FormatKey(string key)
    {
        switch (key)
        {
            case "checkIn": return "Book In";
            case "checkOut": return "Book Off";
            default:
                // Split camelCase or PascalCase into words
                return System.Text.RegularExpressions.Regex.Replace(key, "(\\B[A-Z])", " $1");
        }
    }


}

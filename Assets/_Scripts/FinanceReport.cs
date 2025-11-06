using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Tab;
using NUnit.Framework;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.TextBox;
using System;
using System.Globalization;
using System.Text.RegularExpressions;
public class FinanceReport : MonoBehaviour
{
    [Header("UI References")]
    public Transform jobListContainer;
    public Transform verticalLayoutContainer;
    public Transform GuardNamePanel;
    public GameObject jobTextPrefab;
    public GameObject closebtn;
    public GameObject closefinancebtn;

    private DatabaseReference dbRef;
    private string selectedJobId;
    private string selectedGuardId;
    public GameObject FinanceReportPanel;
    public Transform financeVerticalGroup; 
    public GameObject financeReportPrefab;
    public GameObject licenseNumberPrefab;

    [Header("Summary UI")]
    public Button calculateSummaryBtn;
    public TextMeshProUGUI workedHoursText;
    public TextMeshProUGUI breakHoursText;
    public TextMeshProUGUI checkinCheckoutText;
    public TextMeshProUGUI payablesalaryText;
    public GameObject checkInPrefab;
    public GameObject checkOutPrefab;
    public GameObject workedHoursPrefab;
    public GameObject datePrefab;

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        if (calculateSummaryBtn != null)
            calculateSummaryBtn.onClick.AddListener(CalculateSummary);
    }
    // ✅ Helper → Convert double hours into "Xh Ym" format
    private string FormatHoursAndMinutes(double totalHours)
    {
        if (totalHours < 0) totalHours = 0; // prevent negative display

        int hours = (int)Math.Floor(totalHours);
        int minutes = (int)Math.Round((totalHours - hours) * 60);

        // handle cases like 59.9m rounding to 60
        if (minutes == 60)
        {
            hours++;
            minutes = 0;
        }

        if (hours > 0 && minutes > 0)
            return $"{hours}h {minutes}m";
        else if (hours > 0)
            return $"{hours}h";
        else
            return $"{minutes}m";
    }

    public void CalculateSummary()
    {
        Debug.Log($"📌 Selected Job ID: {selectedJobId}");

        float actualWorkedHoursDecimal = 0f; // 👈 will store worked hours in decimal (from prefab)

        if (financeVerticalGroup == null)
        {
            Debug.LogWarning("⚠️ financeVerticalGroup is null!");
            return;
        }

        // Debug TMP children of financeVerticalGroup
        foreach (Transform financeData in financeVerticalGroup)
        {
            Debug.Log($"📦 FinanceData child: {financeData.name}");

            if (financeData.childCount > 11)
            {
                int[] indices = { 5, 7, 11 };

                foreach (int i in indices)
                {
                    Transform child = financeData.GetChild(i);
                    TextMeshProUGUI tmp = child.GetComponent<TextMeshProUGUI>();

                    if (tmp != null)
                        Debug.Log($"   🔹 child[{i}] {child.name} = '{tmp.text}'");
                    else
                        Debug.Log($"   ⚪ child[{i}] {child.name} has NO TextMeshProUGUI or data.");
                }

                // Get child[10] (WorkedHours)
                Transform workedHours = financeData.GetChild(10);
                Debug.Log($"   📛 child[10] name = {workedHours.name}");

                // Track total minutes
                int totalMinutes = 0;

                // Loop through all children of WorkedHours
                for (int i = 0; i < workedHours.childCount; i++)
                {
                    Transform subChild = workedHours.GetChild(i);
                    TextMeshProUGUI tmp = subChild.GetComponent<TextMeshProUGUI>();

                    if (tmp != null)
                    {
                        string timeText = tmp.text.Trim();
                        Debug.Log($"      ⏱ WorkedHours[{i}] = '{timeText}'");

                        // Parse into minutes
                        int minutes = 0;
                        var match = System.Text.RegularExpressions.Regex.Match(timeText, @"(?:(\d+)h)?\s*(?:(\d+)m)?");

                        if (match.Success)
                        {
                            int hours = 0, mins = 0;
                            if (int.TryParse(match.Groups[1].Value, out int h)) hours = h;
                            if (int.TryParse(match.Groups[2].Value, out int m)) mins = m;

                            minutes = (hours * 60) + mins;
                        }

                        totalMinutes += minutes;
                    }
                }

                // Convert to hours + minutes
                int totalHours = totalMinutes / 60;
                int remainingMins = totalMinutes % 60;

                // Save decimal worked hours (e.g. 5h 30m = 5.5)
                actualWorkedHoursDecimal = totalHours + (remainingMins / 60f);

                // Final debug
                Debug.Log($"🟢 Total Worked Hours = {totalHours}h {remainingMins}m");
            }
            else
            {
                Debug.LogWarning($"⚠️ {financeData.name} has only {financeData.childCount} children (need at least 12).");
            }
        }

        // 🔍 Now fetch job details from Firebase
        if (!string.IsNullOrEmpty(selectedJobId))
        {
            dbRef.Child("jobs").Child(selectedJobId).GetValueAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsCompleted)
                {
                    DataSnapshot snapshot = task.Result;
                    if (snapshot.Exists)
                    {
                        string date = snapshot.Child("date").Value?.ToString() ?? "N/A";
                        string endDate = snapshot.Child("enddate").Value?.ToString() ?? "N/A";
                        string workingHoursStr = snapshot.Child("workingHours").Value?.ToString() ?? "0";
                        string breakHourStr = snapshot.Child("breakTime").Value?.ToString() ?? "0";
                        string hourRateStr = snapshot.Child("hourRate").Value?.ToString() ?? "0";

                        // Clean hidden chars
                        string cleanDate = System.Text.RegularExpressions.Regex.Replace(date, @"[^\u0020-\u007E\-:/]", "").Trim();
                        string cleanEndDate = System.Text.RegularExpressions.Regex.Replace(endDate, @"[^\u0020-\u007E\-:/]", "").Trim();

                        // Parse break hours
                        float dailyBreakHours = 0;
                        float.TryParse(breakHourStr, out dailyBreakHours);

                        // Parse hour rate
                        float hourRate = 0f;
                        float.TryParse(hourRateStr, out hourRate);

                        // Parse dates
                        if (DateTime.TryParseExact(cleanDate, "yyyy-MM-dd",
                                System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.None, out DateTime startDate) &&
                            DateTime.TryParseExact(cleanEndDate, "yyyy-MM-dd",
                                System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.None, out DateTime finishDate))
                        {
                            int totalDays = (finishDate - startDate).Days + 1; // inclusive
                            float totalBreakHours = dailyBreakHours * totalDays;

                            // 💰 Salary Calculation
                            float payableHours = actualWorkedHoursDecimal - totalBreakHours;
                            if (payableHours < 0) payableHours = 0; // avoid negative
                            float salary = payableHours * hourRate;

                            // ✅ Debug Results
                            Debug.Log($"📅 Job {selectedJobId} → {cleanDate} to {cleanEndDate} | {totalDays} days");
                            Debug.Log($"🟢 Actual Worked = {actualWorkedHoursDecimal:F2}h");
                            Debug.Log($"⏸ Total Break = {totalBreakHours}h");
                            Debug.Log($"💰 Hour Rate = {hourRate}");
                            Debug.Log($"✅ Payable Hours = {payableHours:F2}h");
                            Debug.Log($"💵 Salary = {salary:F2}");

                            // ✅ Show in UI
                            if (workedHoursText != null)
                                workedHoursText.text = $"Actual Worked = {actualWorkedHoursDecimal:F2}h";

                            if (breakHoursText != null)
                                breakHoursText.text = $"Total Break = {totalBreakHours}h";

                            if (checkinCheckoutText != null)
                                checkinCheckoutText.text = $"Payable Hours = {payableHours:F2}h";

                            if (payablesalaryText != null)
                                payablesalaryText.text = $"Salary = £{salary:F2}";

                        }
                    }
                    else
                    {
                        Debug.LogWarning($"⚠️ Job {selectedJobId} not found in Firebase.");
                    }
                }
                else
                {
                    Debug.LogError("❌ Failed to fetch job data: " + task.Exception);
                }
            });
        }
        else
        {
            Debug.LogWarning("⚠️ selectedJobId is empty or null.");
        }
    }









    public void LoadAwardedJobs()
    {
        // Clear old jobs
        foreach (Transform child in jobListContainer)
        {
            Destroy(child.gameObject);
        }

        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || !task.Result.Exists) return;

            foreach (var guardNode in task.Result.Children)
            {
                string guardId = guardNode.Key;

                foreach (var jobNode in guardNode.Children)
                {
                    string jobId = jobNode.Key;
                    string status = jobNode.Child("status").Value?.ToString();
                    if (status == "completed")
                    {
                        GameObject jobBtnObj = Instantiate(jobTextPrefab, jobListContainer);
                        Button btn = jobBtnObj.GetComponent<Button>();
                        TextMeshProUGUI btnText = jobBtnObj.GetComponentInChildren<TextMeshProUGUI>();
                        // 🔹 Fetch job details to get clientId & assignmentDetails
                        dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
                        {
                            if (jobTask.IsCompleted && jobTask.Result.Exists)
                            {
                                DataSnapshot jobSnap = jobTask.Result;
                                string clientId = jobSnap.Child("clientId").Value?.ToString() ?? "";
                                string assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "No Details";

                                // 🔹 Fetch client companyName
                                dbRef.Child("clients").Child(clientId).Child("companyName").GetValueAsync().ContinueWithOnMainThread(clientTask =>
                                {
                                    string companyName = clientTask.IsCompleted && clientTask.Result.Exists
                                        ? clientTask.Result.Value.ToString()
                                        : "Unknown Company";

                                    // ✅ Set button text: Company + Assignment
                                    btnText.text = $" Company Name  ({companyName}) - Job Details ({assignmentDetails})";
                                });
                            }
                        });

                        btn.onClick.AddListener(() =>
                        {
                            selectedJobId = jobId;
                            selectedGuardId = guardId;
                            Debug.Log($"🟢 Button clicked — JobID: {selectedJobId}, GuardID: {selectedGuardId}");

                            // ✅ Fetch guard name
                            dbRef.Child("guardusers").Child(selectedGuardId).Child("name").GetValueAsync().ContinueWithOnMainThread(nameTask =>
                            {
                                if (nameTask.IsCompleted && nameTask.Result.Exists)
                                {
                                    string guardName = nameTask.Result.Value.ToString();
                                    Debug.Log($"👮 Loaded Guard Name: {guardName}");

                                    // ✅ Instantiate prefab
                                    closebtn.gameObject.SetActive(true);
                                    GuardNamePanel.gameObject.SetActive(true);
                                    verticalLayoutContainer.gameObject.SetActive(true);
                                    // ✅ Clear old children before instantiating
                                    foreach (Transform child in verticalLayoutContainer)
                                    {
                                        Destroy(child.gameObject);
                                    }
                                    GameObject newBtn = Instantiate(jobTextPrefab, verticalLayoutContainer);

                                    // Find the child TMP text and assign name
                                    TextMeshProUGUI txt = newBtn.GetComponentInChildren<TextMeshProUGUI>();
                                    if (txt != null)
                                        txt.text = guardName;
                                    else
                                        Debug.LogWarning("⚠️ Prefab button is missing a TextMeshProUGUI child!");

                                    // ✅ Disable job list container
                                    jobListContainer.gameObject.SetActive(false);
                                    Button btn = newBtn.GetComponent<Button>();
                                    btn.onClick.AddListener(() =>
                                    {
                                        Debug.Log($"🟢 Job button clicked! JobID: {jobId}, GuardID: {guardId}");
                                        selectedJobId = jobId;
                                        selectedGuardId = guardId;
                                        // ✅ Disable old panels
                                        closefinancebtn.gameObject.SetActive(true);
                                        GuardNamePanel.gameObject.SetActive(false);
                                        verticalLayoutContainer.gameObject.SetActive(false);
                                        // ✅ Enable finance report parent
                                        FinanceReportPanel.gameObject.SetActive(true);
                                        financeVerticalGroup.gameObject.SetActive(true);
                                        // ✅ Clear old children
                                        foreach (Transform child in financeVerticalGroup)
                                        {
                                            Destroy(child.gameObject);
                                        }
                                        // ✅ Instantiate finance prefab
                                        GameObject financePrefabObj = Instantiate(financeReportPrefab, financeVerticalGroup);
                                        // ✅ Get all TMP_Text components inside prefab
                                        TextMeshProUGUI[] texts = financePrefabObj.GetComponentsInChildren<TextMeshProUGUI>();
                                        // ✅ Fetch guard info
                                        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(guardTask =>
                                        {
                                            if (guardTask.IsCompleted && guardTask.Result.Exists)
                                            {
                                                DataSnapshot guardSnap = guardTask.Result;

                                                string guardName = guardSnap.Child("name").Value?.ToString() ?? "Unknown Guard";
                                                string contactNumber = guardSnap.Child("contactNumber").Value?.ToString() ?? "N/A";

                                                // ✅ Assign to text fields
                                                if (texts.Length > 0) texts[0].text = guardName;
                                                if (texts.Length > 1) texts[1].text = contactNumber;

                                                // Now get the "LicenseNo" container inside THIS instance
                                                Transform FindDeepChild(Transform parent, string childName)
                                                {
                                                    foreach (Transform child in parent)
                                                    {
                                                        if (child.name == childName)
                                                            return child;

                                                        Transform result = FindDeepChild(child, childName);
                                                        if (result != null)
                                                            return result;
                                                    }
                                                    return null;
                                                }

                                                // Usage:
                                                Transform licenseNoParent = FindDeepChild(financePrefabObj.transform, "LicenseContainer");


                                                if (licenseNoParent != null && guardSnap.Child("siaLicenses").Exists)
                                                {
                                                    foreach (var license in guardSnap.Child("siaLicenses").Children)
                                                    {
                                                        string number = license.Child("number").Value?.ToString() ?? "";
                                                        if (!string.IsNullOrEmpty(number))
                                                        {
                                                            // ✅ Instantiate license number prefab under the instance’s container
                                                            GameObject licenseObj = Instantiate(licenseNumberPrefab, licenseNoParent);

                                                            // 🔎 Look for TMP text inside child objects
                                                            TextMeshProUGUI txt = licenseObj.GetComponentInChildren<TextMeshProUGUI>();

                                                            if (txt != null)
                                                            {
                                                                txt.text = number;
                                                            }
                                                            else
                                                            {
                                                                Debug.LogWarning("⚠️ No TextMeshProUGUI found in licenseNumberPrefab's children.");
                                                            }
                                                        }

                                                    }
                                                }

                                                Debug.Log($"👮 Guard → Name: {guardName}, Contact: {contactNumber}, Licenses populated in layout");
                                            }
                                            else
                                            {
                                                Debug.LogWarning("❌ Could not fetch guard info for finance report.");
                                            }
                                        });



                                        // ✅ Fetch job info
                                        dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
                                        {
                                            if (jobTask.IsCompleted && jobTask.Result.Exists)
                                            {
                                                DataSnapshot jobSnap = jobTask.Result;

                                                string assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "No Details";
                                                string hourRate = jobSnap.Child("hourRate").Value?.ToString() ?? "0";
                                                string breakTime = jobSnap.Child("breakTime").Value?.ToString() ?? "N/A";
                                                //string workingHour = jobSnap.Child("workingHours").Value?.ToString() ?? "N/A";
                                                string endDate = jobSnap.Child("enddate").Value?.ToString() ?? "N/A";
                                                string startDate = jobSnap.Child("date").Value?.ToString() ?? "N/A";

                                                if (texts.Length > 2) texts[2].text = assignmentDetails;
                                                if (texts.Length > 4) texts[4].text = hourRate;
                                                if (texts.Length > 5) texts[5].text = breakTime;
                                                //if (texts.Length > 3) texts[3].text = workingHour;

                                                Debug.Log($"📋 Job → JobID: {jobId}, Assignment: {assignmentDetails}, HourRate: {hourRate}, BreakTime: {breakTime}, StartDate: {startDate},EndDate: {endDate}");
                                            }
                                            else
                                            {
                                                Debug.LogWarning("❌ Could not fetch job info for finance report.");
                                            }
                                        });
                                        // ✅ Fetch selectedSlot from activejobs
                                        dbRef.Child("activejobs").Child(guardId).Child(jobId).Child("selectedSlot").GetValueAsync().ContinueWithOnMainThread(slotTask =>
                                        {
                                            if (slotTask.IsCompleted && slotTask.Result.Exists)
                                            {
                                                string selectedSlotRaw = slotTask.Result.Value.ToString();
                                                string timeRange = "N/A";
                                                string formattedDuration = "N/A";

                                                if (!string.IsNullOrEmpty(selectedSlotRaw))
                                                {
                                                    // Extract between ":" and "("
                                                    int colonIndex = selectedSlotRaw.IndexOf(":");
                                                    int parenIndex = selectedSlotRaw.IndexOf("(");

                                                    if (colonIndex >= 0 && parenIndex > colonIndex)
                                                    {
                                                        timeRange = selectedSlotRaw.Substring(colonIndex + 1, parenIndex - colonIndex - 1).Trim();

                                                        // Now parse "9 AM - 12 PM"
                                                        string[] parts = timeRange.Split('-');
                                                        if (parts.Length == 2)
                                                        {
                                                            if (DateTime.TryParse(parts[0].Trim(), out DateTime startTime) &&
                                                                DateTime.TryParse(parts[1].Trim(), out DateTime endTime))
                                                            {
                                                                TimeSpan duration = endTime - startTime;

                                                                // Handle overnight shifts (e.g. 10 PM - 6 AM)
                                                                if (duration.TotalMinutes < 0)
                                                                    duration = duration.Add(TimeSpan.FromHours(24));

                                                                // Format into hr/min
                                                                if (duration.Minutes == 0)
                                                                    formattedDuration = $"{duration.Hours}h";
                                                                else
                                                                    formattedDuration = $"{duration.Hours}h {duration.Minutes}m";
                                                            }
                                                        }
                                                    }
                                                }
                                                if (texts.Length > 6)
                                                    texts[6].text = formattedDuration;

                                                Debug.Log($"🕒 Selected Slot for JobID {jobId}: {timeRange} | Duration: {formattedDuration}");
                                            }
                                            else
                                            {
                                                Debug.LogWarning("❌ Could not fetch selectedSlot from activejobs.");
                                            }
                                        });


                                   

                                        // ✅ Fetch attendance dates
                                        dbRef.Child("attendance").Child(guardId).Child(jobId).GetValueAsync().ContinueWithOnMainThread(attendanceTask =>
                                        {
                                            if (attendanceTask.IsCompleted && attendanceTask.Result.Exists)
                                            {
                                                DataSnapshot attendanceSnap = attendanceTask.Result;

                                                // 🧹 Optional: clear old children before repopulating
                                                Transform dateParent = FindDeepChild(financePrefabObj.transform, "DateContainer");
                                                Transform workedHoursParent = FindDeepChild(financePrefabObj.transform, "WorkedHoursContainer");

                                                if (dateParent != null)
                                                {
                                                    foreach (Transform child in dateParent) Destroy(child.gameObject);
                                                }
                                                if (workedHoursParent != null)
                                                {
                                                    foreach (Transform child in workedHoursParent) Destroy(child.gameObject);
                                                }

                                                foreach (var dateNode in attendanceSnap.Children)
                                                {
                                                    string attendanceDate = dateNode.Key; // key itself is the date (e.g. 2025-08-05)

                                                    // ✅ Show Date
                                                    if (dateParent != null)
                                                    {
                                                        GameObject dateObj = Instantiate(datePrefab, dateParent);
                                                        TextMeshProUGUI dateTxt = dateObj.GetComponentInChildren<TextMeshProUGUI>();
                                                        if (dateTxt != null) dateTxt.text = attendanceDate;
                                                    }

                                                    // ✅ Show checkIn
                                                    if (dateNode.Child("checkIn").Exists)
                                                    {
                                                        string checkInRaw = dateNode.Child("checkIn").Value.ToString();
                                                        string checkInTime = ExtractTimeOnly(checkInRaw);

                                                        Transform bookOnTimeParent = FindDeepChild(financePrefabObj.transform, "Book-OnTime");
                                                        if (bookOnTimeParent != null)
                                                        {
                                                            GameObject inObj = Instantiate(checkInPrefab, bookOnTimeParent);
                                                            TextMeshProUGUI inTxt = inObj.GetComponentInChildren<TextMeshProUGUI>();
                                                            if (inTxt != null) inTxt.text = checkInTime;
                                                        }
                                                    }

                                                    // ✅ Show checkOut
                                                    if (dateNode.Child("checkOut").Exists)
                                                    {
                                                        string checkOutRaw = dateNode.Child("checkOut").Value.ToString();
                                                        string checkOutTime = ExtractTimeOnly(checkOutRaw);

                                                        Transform bookOffTimeParent = FindDeepChild(financePrefabObj.transform, "Book-OffTime");
                                                        if (bookOffTimeParent != null)
                                                        {
                                                            GameObject outObj = Instantiate(checkOutPrefab, bookOffTimeParent);
                                                            TextMeshProUGUI outTxt = outObj.GetComponentInChildren<TextMeshProUGUI>();
                                                            if (outTxt != null) outTxt.text = checkOutTime;
                                                        }
                                                    }

                                                    // ✅ Show workedHours
                                                    if (dateNode.Child("workedHours").Exists)
                                                    {
                                                        string workedHoursVal = dateNode.Child("workedHours").Value.ToString();

                                                        if (workedHoursParent != null)
                                                        {
                                                            GameObject workedObj = Instantiate(workedHoursPrefab, workedHoursParent);
                                                            TextMeshProUGUI workedTxt = workedObj.GetComponentInChildren<TextMeshProUGUI>();
                                                            if (workedTxt != null) workedTxt.text = workedHoursVal;
                                                        }
                                                    }
                                                }

                                                Debug.Log($"🗓️ Attendance loaded for JobID {jobId}: {attendanceSnap.ChildrenCount} dates");
                                            }
                                            else
                                            {
                                                Debug.LogWarning($"⚠️ No attendance data found for JobID {jobId}");
                                            }
                                        });


                                    });
                                }
                                else
                                {
                                    Debug.LogWarning("❌ Could not load guard name from Firebase.");
                                }
                            });
                        });
                    }
                }
            }
        });
    }
    // Utility: recursive child finder (put at class level, not inside the lambda)
    private Transform FindDeepChild(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName)
                return child;

            Transform result = FindDeepChild(child, childName);
            if (result != null)
                return result;
        }
        return null;
    }
    private string ExtractTimeOnly(string dateTimeString)
    {
        if (DateTime.TryParse(dateTimeString, out DateTime dt))
        {
            return dt.ToString("hh:mm tt"); // e.g. "02:05 PM"
        }
        else
        {
            // Fallback if parsing fails: try to split manually
            string[] parts = dateTimeString.Split(' ');
            if (parts.Length >= 3)
                return parts[1] + " " + parts[2]; // "02:05 PM"
            return dateTimeString;
        }
    }

    public void CloseNamePanel()
    {
        closebtn.SetActive(false);
        GuardNamePanel.gameObject.SetActive(false);
        verticalLayoutContainer.gameObject.SetActive(false);
        jobListContainer.gameObject.SetActive(true);
    }
    public void CloseFinancePanel()
    {
        closefinancebtn.SetActive(false);
        closebtn.SetActive(true);
        GuardNamePanel.gameObject.SetActive(true);
        verticalLayoutContainer.gameObject.SetActive(true);
        FinanceReportPanel.gameObject.SetActive(false); 
        financeVerticalGroup.gameObject.SetActive(false); 
    }
}

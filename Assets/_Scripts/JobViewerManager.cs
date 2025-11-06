using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;
using Firebase;
using Firebase.Database;
using Firebase.Extensions;
using System.Linq;
using Firebase.Auth;

public class JobViewerManager : MonoBehaviour
{
    [Header("Prefabs & Containers")]
    public GameObject jobIdButtonPrefab;
    public Transform jobsContainer;

    [Header("Edit Panel")]
    public GameObject editPanel;

    [Header("Input Fields")]
    public TMP_InputField sitenameInput;
    public TMP_InputField locationInput;
    public TMP_InputField postcodeInput;
    public TMP_Dropdown jobNatureDropdown;
    public TMP_InputField staffWorkingAreaInput;
    public TMP_InputField eventDatesInput;
    public TMP_InputField eventEndDateInput;
    public TMP_InputField assignmentDetailsInput;
    public TMP_Dropdown appearanceUniformDropdown;
    public TMP_InputField guardRateInput;
    public TMP_InputField clientRateInput;
    public TMP_InputField emailInput;
    public TMP_Dropdown paymentTermsDropdown; // ✅ NEW PAYMENT TERMS DROPDOWN
    [Header("PPE")]
    public GameObject ppePanel;
    public GameObject ppePrefab;          // Prefab with Dropdown + Add/Remove
    public Transform ppeContainer;        // Parent container for PPE prefabs


    [Header("Break & Time Slots")]
    public Toggle breakTimeToggle;
    public TMP_Dropdown breakTimeDropdown;
    public GameObject timeSlotPrefab;
    public Transform timeSlotsContainer;
    public Button addSlotButton;
    public TMP_Text postedByText;
    public TextMeshProUGUI modifiedByText;

    private string currentAdminName;
    private string currentAdminEmail;

    private DatabaseReference dbRef;
    private string currentJobId = "";

    [Header("Warnings")]
    public TextMeshProUGUI warningText;
    [Header("Requirements")]
    public Toggle reqLicenseToggle;


    // -------------------- UNITY LIFECYCLE --------------------
    void Awake()
    {
        PopulateBreakTimeDropdown();
        PopulatePaymentTermsDropdown(); // ✅ Ensure Payment Terms initialized
    }

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        FirebaseAuth auth = FirebaseAuth.DefaultInstance;
        FirebaseUser user = auth.CurrentUser;

        if (user != null)
        {
            currentAdminEmail = user.Email;
            currentAdminName = !string.IsNullOrEmpty(user.DisplayName) ? user.DisplayName : user.Email.Split('@')[0];
        }
        else
        {
            Debug.LogWarning("⚠️ No logged-in user found.");
            currentAdminEmail = "unknown@domain.com";
            currentAdminName = "Unknown Admin";
        }

        PopulateDropdowns();
        PopulatePaymentTermsDropdown();

        addSlotButton.onClick.AddListener(AddNewSlot);

        if (breakTimeToggle != null)
            breakTimeToggle.onValueChanged.AddListener(OnBreakToggleChanged);

        if (appearanceUniformDropdown != null)
            appearanceUniformDropdown.onValueChanged.AddListener(OnUniformChanged);
    }

    // -------------------- PAYMENT TERMS --------------------
    private void PopulatePaymentTermsDropdown()
    {
        if (paymentTermsDropdown != null)
        {
            paymentTermsDropdown.ClearOptions();
            List<string> options = new List<string>
            {
                "Select Payment Terms...",
                "Weekly",
                "Fortnightly",
                "Same day",
                "After a month",
                "30 days after invoice",
                "45 days after invoice"
            };
            paymentTermsDropdown.AddOptions(options);
            paymentTermsDropdown.value = 0;
        }
    }

    private void OnUniformChanged(int value)
    {
        if (appearanceUniformDropdown == null) return;

        string selectedUniform = appearanceUniformDropdown.options[value].text;

        // Only show PPE container when "Ppe personal protective equipment" is chosen
        if (selectedUniform == "Ppe personal protective equipment")
        {
            ppeContainer.gameObject.SetActive(true);
            ppePanel.gameObject.SetActive(true);

            // Spawn at least one PPE dropdown if none exists
            if (ppeContainer.childCount == 0)
                AddNewPpe();
        }
        else
        {
            // Hide + clear PPEs if uniform is not PPE
            foreach (Transform child in ppeContainer)
                Destroy(child.gameObject);

            ppePanel.gameObject.SetActive(false);
            ppeContainer.gameObject.SetActive(false);
        }
    }

    public void AddNewPpe()
    {
        GameObject newPpe = Instantiate(ppePrefab, ppeContainer);
        TMP_Dropdown dropdown = newPpe.GetComponentInChildren<TMP_Dropdown>();

        dropdown.ClearOptions();
        dropdown.AddOptions(ppeOptions);

        Button addBtn = newPpe.transform.Find("AddButton").GetComponent<Button>();
        Button removeBtn = newPpe.transform.Find("RemoveButton").GetComponent<Button>();

        addBtn.onClick.AddListener(() => AddNewPpe());
        removeBtn.onClick.AddListener(() => Destroy(newPpe));
    }


    void AddNewSlot()
    {
        GameObject newSlot = Instantiate(timeSlotPrefab, timeSlotsContainer);
    }

    private List<string> ppeOptions = new List<string> {
    "Select PPE...","White hard hat","Safety goggles",
    "Safety gloves","Orange suit","Steel toe safety shoes"
};

    private void PopulateDropdowns()
    {
        // ✅ Job Nature
        jobNatureDropdown.ClearOptions();
        jobNatureDropdown.AddOptions(new List<string> {
        "Select Job Nature...","Static","Retail","Event/festival","K9","General labourer",
        "Clining","Mobile responce","Cctv","Close protection",
        "VPI void property inspection","Street patrol","Welfare checks",
        "Banks men/ traffic marshal","Coordinator"
    });

        // ✅ Uniform
        appearanceUniformDropdown.ClearOptions();
        appearanceUniformDropdown.AddOptions(new List<string> {
                "Select Uniform...",
                "Smart formal",
                "Smart casual",
                "All black",
                "Suit",                      // 👔 separate
                "Ppe personal protective equipment" // 🦺 separate
            });

        // ✅ Break Time
        breakTimeDropdown.ClearOptions();
        breakTimeDropdown.AddOptions(new List<string> { "Select...", "15 min", "30 min", "45 min", "60 min" });
    }


    private void PopulateBreakTimeDropdown()
    {
        if (breakTimeDropdown != null)
        {
            breakTimeDropdown.ClearOptions();
            List<string> options = new List<string> {
                "0min", "15min", "30min", "45min", "1hr"
            };
            breakTimeDropdown.AddOptions(options);
        }
    }

    private void OnBreakToggleChanged(bool isOn)
    {
        if (breakTimeDropdown != null)
        {
            breakTimeDropdown.interactable = isOn;
            if (!isOn)
                breakTimeDropdown.value = 0;
        }
    }

    // -------------------- JOBS --------------------
    public void FetchJobs()
    {
        dbRef.Child("jobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted)
            {
                DataSnapshot snapshot = task.Result;

                foreach (Transform child in jobsContainer)
                    Destroy(child.gameObject);

                foreach (DataSnapshot job in snapshot.Children)
                {
                    string jobId = job.Key;
                    string jobTitle = job.Child("siteName").Value?.ToString() ?? "(No Title)";

                    GameObject btn = Instantiate(jobIdButtonPrefab, jobsContainer);
                    btn.GetComponentInChildren<TMP_Text>().text = jobTitle;
                    btn.GetComponent<Button>().onClick.AddListener(() => OnJobIdClick(jobId));
                }
            }
        });
    }

    void OnJobIdClick(string jobId)
    {
        dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted) return;

            DataSnapshot jobSnap = task.Result;
            currentJobId = jobId;

            sitenameInput.text = jobSnap.Child("siteName").Value?.ToString() ?? "";
            locationInput.text = jobSnap.Child("location").Value?.ToString() ?? "";
            postcodeInput.text = jobSnap.Child("postcode").Value?.ToString() ?? "";
            staffWorkingAreaInput.text = jobSnap.Child("staffWorkingArea").Value?.ToString() ?? "";
            eventDatesInput.text = jobSnap.Child("eventStartDate").Value?.ToString() ?? "";
            eventEndDateInput.text = jobSnap.Child("eventEndDate").Value?.ToString() ?? "";
            assignmentDetailsInput.text = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "";
            guardRateInput.text = jobSnap.Child("guardRate").Value?.ToString() ?? "";
            clientRateInput.text = jobSnap.Child("clientRate").Value?.ToString() ?? "";
            emailInput.text = jobSnap.Child("clientEmail").Value?.ToString() ?? "";

            SetDropdownValue(jobNatureDropdown, jobSnap.Child("jobNature").Value?.ToString());
            SetDropdownValue(appearanceUniformDropdown, jobSnap.Child("appearanceUniform").Value?.ToString());
            SetDropdownValue(paymentTermsDropdown, jobSnap.Child("paymentTerms").Value?.ToString()); // ✅ Load Payment Terms

            string breakTime = jobSnap.Child("breakTime").Value?.ToString() ?? "0min";
            SetDropdownValue(breakTimeDropdown, breakTime);
            breakTimeToggle.isOn = breakTime != "0min";
            breakTimeDropdown.interactable = breakTimeToggle.isOn;

            DataSnapshot postedBySnap = jobSnap.Child("jobPostedBy");
            string adminName = postedBySnap.Child("name").Value?.ToString() ?? "N/A";
            string adminEmail = postedBySnap.Child("adminEmail").Value?.ToString() ?? "N/A";
            string date = postedBySnap.Child("postedDate").Value?.ToString() ?? "N/A";
            postedByText.text = $"Posted by:\n{adminName} {adminEmail} {date}";

            string modName = jobSnap.Child("lastModifiedBy").Child("name").Value?.ToString() ?? "N/A";
            string modEmail = jobSnap.Child("lastModifiedBy").Child("email").Value?.ToString() ?? "N/A";
            modifiedByText.text = $"Modified by: {modName} {modEmail}";

            foreach (Transform child in timeSlotsContainer)
                Destroy(child.gameObject);

            if (jobSnap.HasChild("timeSlots"))
            {
                foreach (DataSnapshot slot in jobSnap.Child("timeSlots").Children)
                {
                    string start = slot.Child("start").Value?.ToString() ?? "";
                    string end = slot.Child("end").Value?.ToString() ?? "";
                    string persons = slot.Child("persons").Value?.ToString() ?? "";
                    string shiftDate = slot.Child("shiftDate").Value?.ToString() ?? "";
                    string travelAllowance = slot.Child("travelAllowance").Value?.ToString() ?? "0";

                    GameObject newSlot = Instantiate(timeSlotPrefab, timeSlotsContainer);
                    SetupSlot(newSlot.transform, start, end, persons, shiftDate, travelAllowance);
                }
            }
            // Clear old PPE
            foreach (Transform child in ppeContainer)
                Destroy(child.gameObject);

            if (jobSnap.HasChild("ppe"))
            {
                foreach (DataSnapshot ppeSnap in jobSnap.Child("ppe").Children)
                {
                    string ppeItem = ppeSnap.Value?.ToString() ?? "";

                    GameObject newPpe = Instantiate(ppePrefab, ppeContainer);
                    TMP_Dropdown dd = newPpe.GetComponentInChildren<TMP_Dropdown>();

                    dd.ClearOptions();
                    dd.AddOptions(ppeOptions);
                    dd.value = dd.options.FindIndex(o => o.text == ppeItem);

                    Button addBtn = newPpe.transform.Find("AddButton").GetComponent<Button>();
                    Button removeBtn = newPpe.transform.Find("RemoveButton").GetComponent<Button>();

                    addBtn.onClick.AddListener(() => AddNewPpe());
                    removeBtn.onClick.AddListener(() => Destroy(newPpe));
                }
            }
            else
            {
                ppePanel.gameObject.SetActive(false);
                ppeContainer.gameObject.SetActive(false);
            }
            string licenseRequirement = jobSnap.Child("licenseRequirement").Value?.ToString() ?? "";
            if (licenseRequirement == "Driving license is required for this job")
                reqLicenseToggle.isOn = true;
            else
                reqLicenseToggle.isOn = false;


            editPanel.SetActive(true);
        });
    }

    // -------------------- SAVE --------------------
    public void ConfirmEdit()
    {
        if (string.IsNullOrEmpty(currentJobId))
        {
            ShowWarning("❌ No Job ID selected.");
            return;
        }
        if (!ValidateFields()) return;

        string clientEmail = emailInput.text.Trim();

        dbRef.Child("clients").OrderByChild("email").EqualTo(clientEmail).GetValueAsync().ContinueWithOnMainThread(clientsTask =>
        {
            if (clientsTask.IsCompleted && clientsTask.Result.Exists)
            {
                string foundClientId = clientsTask.Result.Children.First().Key;

                Dictionary<string, object> updatedJob = new Dictionary<string, object>
                {
                    { "siteName", sitenameInput.text },
                    { "location", locationInput.text },
                    { "postcode", postcodeInput.text },
                    { "jobNature", jobNatureDropdown.options[jobNatureDropdown.value].text },
                    { "staffWorkingArea", staffWorkingAreaInput.text },
                    { "eventStartDate", eventDatesInput.text },
                    { "eventEndDate", eventEndDateInput.text },
                    { "assignmentDetails", assignmentDetailsInput.text },
                    { "appearanceUniform", appearanceUniformDropdown.options[appearanceUniformDropdown.value].text },
                    { "paymentTerms", paymentTermsDropdown.options[paymentTermsDropdown.value].text }, // ✅ Save Payment Terms
                    { "guardRate", guardRateInput.text },
                    { "clientRate", clientRateInput.text },
                    { "clientEmail", clientEmail },
                    { "clientId", foundClientId },
                    { "breakTime", breakTimeToggle.isOn ? breakTimeDropdown.options[breakTimeDropdown.value].text : "0min" },
                    { "lastModifiedBy", new Dictionary<string, object>
                        {
                            { "name", currentAdminName },
                            { "email", currentAdminEmail }
                        }
                    },
                    { "licenseRequirement", reqLicenseToggle.isOn
                        ? "Driving license is required for this job"
                        : "Not driving license required" },

                };

                Dictionary<string, object> timeSlots = new Dictionary<string, object>();
                int slotIndex = 1;
                foreach (Transform child in timeSlotsContainer)
                {
                    TMP_Dropdown startHour = child.FindDeepChild("StartHour")?.GetComponent<TMP_Dropdown>();
                    TMP_Dropdown startPeriod = child.FindDeepChild("StartPeriod")?.GetComponent<TMP_Dropdown>();
                    TMP_Dropdown endHour = child.FindDeepChild("EndHour")?.GetComponent<TMP_Dropdown>();
                    TMP_Dropdown endPeriod = child.FindDeepChild("EndPeriod")?.GetComponent<TMP_Dropdown>();
                    TMP_InputField personsInput = child.FindDeepChild("Persons")?.GetComponent<TMP_InputField>();
                    TMP_InputField travelAllowanceInput = child.FindDeepChild("Amount")?.GetComponent<TMP_InputField>(); // ✅

                    if (startHour != null && startPeriod != null && endHour != null && endPeriod != null)
                    {
                        Dictionary<string, string> slotData = new Dictionary<string, string>
                            {
                                { "start", $"{startHour.options[startHour.value].text} {startPeriod.options[startPeriod.value].text}" },
                                { "end",   $"{endHour.options[endHour.value].text} {endPeriod.options[endPeriod.value].text}" },
                                { "persons", personsInput != null ? personsInput.text.Trim() : "0" },
                                { "travelAllowance", travelAllowanceInput != null ? travelAllowanceInput.text.Trim() : "0" } // ✅ Save
                            };
                        timeSlots[$"Slot{slotIndex++}"] = slotData;
                    }
                }

                updatedJob["timeSlots"] = timeSlots;

                // Collect PPEs
                Dictionary<string, object> ppeSelections = new Dictionary<string, object>();
                int ppeIndex = 1;
                foreach (Transform child in ppeContainer)
                {
                    TMP_Dropdown dd = child.GetComponentInChildren<TMP_Dropdown>();
                    if (dd != null && dd.value > 0) // ignore "Select PPE..."
                    {
                        ppeSelections[$"Ppe{ppeIndex++}"] = dd.options[dd.value].text;
                    }
                }
                updatedJob["ppe"] = ppeSelections;


                dbRef.Child("jobs").Child(currentJobId).UpdateChildrenAsync(updatedJob).ContinueWithOnMainThread(task =>
                {
                    if (task.IsCompleted)
                    {
                        editPanel.SetActive(false);
                        FetchJobs();
                        modifiedByText.text = $"Modified by: {currentAdminName} ({currentAdminEmail})";
                    }
                    else
                    {
                        ShowWarning("❌ Failed to update job.");
                    }
                });
            }
            else
            {
                ShowWarning("❌ Client email not found. Enter a correct email. Job not saved.");
            }
        });
    }

    // -------------------- HELPERS --------------------
    private void SetDropdownValue(TMP_Dropdown dropdown, string value)
    {
        if (dropdown == null) return;
        int index = dropdown.options.FindIndex(o => o.text == value);
        dropdown.value = index >= 0 ? index : 0;
    }

    private void SetupSlot(Transform slot, string start, string end, string persons, string shiftDate, string travelAllowance = "0")
    {
        TMP_Dropdown startHour = slot.FindDeepChild("StartHour")?.GetComponent<TMP_Dropdown>();
        TMP_Dropdown startPeriod = slot.FindDeepChild("StartPeriod")?.GetComponent<TMP_Dropdown>();
        TMP_Dropdown endHour = slot.FindDeepChild("EndHour")?.GetComponent<TMP_Dropdown>();
        TMP_Dropdown endPeriod = slot.FindDeepChild("EndPeriod")?.GetComponent<TMP_Dropdown>();
        TMP_InputField personsInput = slot.FindDeepChild("Persons")?.GetComponent<TMP_InputField>();
        TMP_InputField travelAllowanceInput = slot.FindDeepChild("Amount")?.GetComponent<TMP_InputField>(); // ✅ NEW

        List<TMP_Dropdown.OptionData> hourOptions = Enumerable.Range(1, 12).Select(i => new TMP_Dropdown.OptionData(i.ToString())).ToList();
        List<TMP_Dropdown.OptionData> periodOptions = new List<TMP_Dropdown.OptionData> { new TMP_Dropdown.OptionData("AM"), new TMP_Dropdown.OptionData("PM") };

        if (startHour != null) { startHour.ClearOptions(); startHour.AddOptions(hourOptions); }
        if (endHour != null) { endHour.ClearOptions(); endHour.AddOptions(hourOptions); }
        if (startPeriod != null) { startPeriod.ClearOptions(); startPeriod.AddOptions(periodOptions); }
        if (endPeriod != null) { endPeriod.ClearOptions(); endPeriod.AddOptions(periodOptions); }

        string[] startParts = start.Split(' ');
        string[] endParts = end.Split(' ');

        if (startHour != null && startParts.Length > 0)
            startHour.value = startHour.options.FindIndex(o => o.text == startParts[0]);
        if (startPeriod != null && startParts.Length > 1)
            startPeriod.value = startPeriod.options.FindIndex(o => o.text == startParts[1]);
        if (endHour != null && endParts.Length > 0)
            endHour.value = endHour.options.FindIndex(o => o.text == endParts[0]);
        if (endPeriod != null && endParts.Length > 1)
            endPeriod.value = endPeriod.options.FindIndex(o => o.text == endParts[1]);

        if (personsInput != null) personsInput.text = persons;
        if (travelAllowanceInput != null) travelAllowanceInput.text = travelAllowance; // ✅ Populate
    }


    private bool ValidateFields()
    {
        if (string.IsNullOrWhiteSpace(sitenameInput.text)) { ShowWarning("⚠️ Sitename is required."); return false; }
        if (string.IsNullOrWhiteSpace(locationInput.text)) { ShowWarning("⚠️ Location is required."); return false; }
        if (postcodeInput.text.Length == 0) { ShowWarning("⚠️ Postcode is required."); return false; }
        if (jobNatureDropdown.value == 0) { ShowWarning("⚠️ Select Job Nature."); return false; }
        if (string.IsNullOrWhiteSpace(staffWorkingAreaInput.text)) { ShowWarning("⚠️ Staff Working Area is required."); return false; }
        if (string.IsNullOrWhiteSpace(eventDatesInput.text)) { ShowWarning("⚠️ Event Dates are required."); return false; }
        if (string.IsNullOrWhiteSpace(eventEndDateInput.text)) { ShowWarning("⚠️ Event End Date is required."); return false; }
        if (string.IsNullOrWhiteSpace(assignmentDetailsInput.text)) { ShowWarning("⚠️ Assignment Details are required."); return false; }
        if (appearanceUniformDropdown.value == 0) { ShowWarning("⚠️ Select Appearance/Uniform."); return false; }
        if (paymentTermsDropdown.value == 0) { ShowWarning("⚠️ Select Payment Terms."); return false; } // ✅ Validation
        if (string.IsNullOrWhiteSpace(guardRateInput.text)) { ShowWarning("⚠️ Guard Rate is required."); return false; }
        if (string.IsNullOrWhiteSpace(clientRateInput.text)) { ShowWarning("⚠️ Client Rate is required."); return false; }
        if (string.IsNullOrWhiteSpace(emailInput.text)) { ShowWarning("⚠️ Client Email is required."); return false; }

        warningText.gameObject.SetActive(false);
        return true;
    }

    private void ShowWarning(string message)
    {
        warningText.text = message;
        warningText.gameObject.SetActive(true);
    }

    public void CloseEditPanel()
    {
        editPanel.SetActive(false);
        currentJobId = "";
    }
}

// -------------------- EXTENSIONS --------------------
public static class TransformExtensions
{
    public static Transform FindDeepChild(this Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform result = child.FindDeepChild(name);
            if (result != null) return result;
        }
        return null;
    }
}

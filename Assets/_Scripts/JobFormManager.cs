using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;
using Firebase;
using Firebase.Database;
using Firebase.Extensions;
using Firebase.Auth;
using System;

public class JobFormManager : MonoBehaviour
{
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
    public TMP_Dropdown paymentTermsDropdown;
    [Header("PPE Section")]
    public GameObject ppePanel;
    public GameObject ppeItemPrefab;   // prefab with dropdown + add/remove buttons
    public Transform ppeContainer;     // parent panel that holds PPE prefabs

    [Header("Break and Time Slots")]
    public Toggle breakTimeToggle;
    public TMP_Dropdown breakTimeDropdown;
    public Transform timeSlotsContainer;
    public GameObject timeSlotPrefab;
    public Button addMoreButton;

    [Header("UI Panels")]
    public GameObject JobPanel;

    [Header("Warning Text")]
    public TextMeshProUGUI warningText;

    private FirebaseAuth auth;
    private DatabaseReference dbRef;
    private string adminId;
    private string adminEmail;
    public Toggle licenseRequirementToggle;

    void Awake()
    {
        addMoreButton.onClick.AddListener(InstantiateTimeSlot);
        PopulateBreakTimeDropdown();
        PopulateJobNatureDropdown();
        PopulateAppearanceDropdown();
        PopulatePaymentTermsDropdown();
        if (breakTimeToggle != null)
            breakTimeToggle.onValueChanged.AddListener(OnBreakToggleChanged);

        // ✅ Listen for uniform changes
        if (appearanceUniformDropdown != null)
            appearanceUniformDropdown.onValueChanged.AddListener(OnUniformChanged);
    }

    private void OnBreakToggleChanged(bool isOn)
    {
        if (breakTimeDropdown != null)
        {
            breakTimeDropdown.interactable = isOn;
            if (!isOn) breakTimeDropdown.value = 0;
        }
    }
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

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        auth = FirebaseAuth.DefaultInstance;

        if (auth.CurrentUser != null)
        {
            adminId = auth.CurrentUser.UserId;
            adminEmail = auth.CurrentUser.Email;
        }
        else
        {
            Debug.LogWarning("⛔ No admin is currently signed in.");
        }

        InstantiateTimeSlot();
    }

    private void PopulateBreakTimeDropdown()
    {
        if (breakTimeDropdown != null)
        {
            breakTimeDropdown.ClearOptions();
            List<string> options = new List<string> { "0min", "15min", "30min", "45min", "1hr" };
            breakTimeDropdown.AddOptions(options);
        }
    }

    private void PopulateJobNatureDropdown()
    {
        if (jobNatureDropdown != null)
        {
            jobNatureDropdown.ClearOptions();
            List<string> options = new List<string>
            {
                "Select Job Nature...",
                "Static",
                "Retail",
                "Event/festival",
                "K9",
                "General labourer",
                "Cleaning",
                "Mobile responce",
                "Cctv",
                "Close protection",
                "VPI (Void property inspection)",
                "Street patrol",
                "Welfare checks",
                "Banksmen/ traffic marshal",
                "Coordinator"
            };
            jobNatureDropdown.AddOptions(options);
            jobNatureDropdown.value = 0;
        }
    }

    private void PopulateAppearanceDropdown()
    {
        if (appearanceUniformDropdown != null)
        {
            appearanceUniformDropdown.ClearOptions();
            List<string> options = new List<string>
        {
            "Select Uniform...",
            "Smart formal",
            "Smart casual",
            "All black",
            "Suit", // 👔 Suit on its own
            "Ppe (Personal protective equipment)" // 🦺 PPE separate option
        };
            appearanceUniformDropdown.AddOptions(options);
            appearanceUniformDropdown.value = 0;
        }
    }


    private void OnUniformChanged(int value)
    {
        string selectedUniform = appearanceUniformDropdown.options[value].text;

        if (selectedUniform == "Ppe personal protective equipment")
        {
            // Show PPE container
            ppePanel.gameObject.SetActive(true);
            ppeContainer.gameObject.SetActive(true);

            // If empty, add first dropdown
            if (ppeContainer.childCount == 0)
                InstantiatePPEItem();
        }
        else
        {
            // Hide container + clear old items
            foreach (Transform child in ppeContainer)
                Destroy(child.gameObject);

            ppePanel.gameObject.SetActive(false);
            ppeContainer.gameObject.SetActive(false);
        }
    }

    private void InstantiatePPEItem()
    {
        GameObject newItem = Instantiate(ppeItemPrefab, ppeContainer);
        TMP_Dropdown dropdown = newItem.GetComponentInChildren<TMP_Dropdown>();

        // Populate dropdown
        dropdown.ClearOptions();
        List<string> options = new List<string>
    {
        "Select PPE...",
        "White hard hat",
        "Safety goggles",
        "Safety gloves",
        "Orange suit",
        "Steel toe safety shoes"
    };
        dropdown.AddOptions(options);
        dropdown.value = 0;

        // Hook up Add button
        Button addBtn = newItem.transform.Find("AddButton").GetComponent<Button>();
        addBtn.onClick.AddListener(() => InstantiatePPEItem());

        // Hook up Remove button
        Button removeBtn = newItem.transform.Find("RemoveButton").GetComponent<Button>();
        removeBtn.onClick.AddListener(() => Destroy(newItem));
    }

    public void InstantiateTimeSlot()
    {
        Instantiate(timeSlotPrefab, timeSlotsContainer);
    }

    public void Confirm()
    {
        Debug.Log("🚀 Confirm clicked — Sending job to Firebase...");

        // ✅ Validation
        if (string.IsNullOrWhiteSpace(sitenameInput.text)) { ShowWarning("'Site Name' is required."); return; }
        if (string.IsNullOrWhiteSpace(locationInput.text)) { ShowWarning("'Location' is required."); return; }
        if (string.IsNullOrWhiteSpace(postcodeInput.text)) { ShowWarning("'Postcode' is required."); return; }
        if (jobNatureDropdown.value == 0) { ShowWarning("'Job Nature' must be selected."); return; }
        if (string.IsNullOrWhiteSpace(staffWorkingAreaInput.text)) { ShowWarning("'Staff Working Area' is required."); return; }
        if (string.IsNullOrWhiteSpace(eventDatesInput.text)) { ShowWarning("'Event Dates' is required."); return; }
        if (string.IsNullOrWhiteSpace(eventEndDateInput.text)) { ShowWarning("'Event End Date' is required."); return; }
        if (string.IsNullOrWhiteSpace(assignmentDetailsInput.text)) { ShowWarning("'Assignment Details' is required."); return; }
        if (appearanceUniformDropdown.value == 0) { ShowWarning("'Appearance/Uniform' must be selected."); return; }

        string selectedUniform = appearanceUniformDropdown.options[appearanceUniformDropdown.value].text;
        if (selectedUniform == "Ppe personal protective equipment" && ppeContainer.childCount == 0)
        {
            ShowWarning("At least one PPE must be selected when 'Ppe personal protective equipment' is chosen.");
            return;
        }

        if (string.IsNullOrWhiteSpace(guardRateInput.text)) { ShowWarning("'Guard Rate' is required."); return; }
        if (string.IsNullOrWhiteSpace(clientRateInput.text)) { ShowWarning("'Client Rate' is required."); return; }
        if (string.IsNullOrWhiteSpace(emailInput.text)) { ShowWarning("'Client Email' is required."); return; }
        if (paymentTermsDropdown.value == 0) { ShowWarning("'Payment Terms' must be selected."); return; }

        warningText.gameObject.SetActive(false);

        if (string.IsNullOrEmpty(adminId))
        {
            ShowWarning("❌ Admin not signed in.");
            return;
        }

        string jobId = dbRef.Child("jobs").Push().Key;
        string clientEmail = emailInput.text.Trim();
        string paymentTerms = paymentTermsDropdown.options[paymentTermsDropdown.value].text;
        string licenseRequirement = licenseRequirementToggle.isOn
            ? "Driving license is required for this job"
            : "Not driving license required";


        Dictionary<string, object> jobData = new Dictionary<string, object>
    {
        { "siteName", sitenameInput.text },
        { "location", locationInput.text },
        { "postcode", postcodeInput.text },
        { "jobNature", jobNatureDropdown.options[jobNatureDropdown.value].text },
        { "staffWorkingArea", staffWorkingAreaInput.text },
        { "eventStartDate", eventDatesInput.text },
        { "eventEndDate", eventEndDateInput.text },
        { "assignmentDetails", assignmentDetailsInput.text },
        { "appearanceUniform", selectedUniform },
        { "paymentTerms", paymentTerms },
        { "breakTime", breakTimeToggle.isOn ? breakTimeDropdown.options[breakTimeDropdown.value].text : "0min" },
        { "guardRate", guardRateInput.text },
        { "clientRate", clientRateInput.text },
        { "clientEmail", clientEmail },
        { "licenseRequirement", licenseRequirement },
        { "status", true }
    };

        // ✅ Collect multiple PPE items if container is active
        if (ppeContainer.gameObject.activeSelf)
        {
            List<string> selectedPPEs = new List<string>();
            foreach (Transform child in ppeContainer)
            {
                TMP_Dropdown dropdown = child.GetComponentInChildren<TMP_Dropdown>();
                if (dropdown != null && dropdown.value > 0)
                {
                    selectedPPEs.Add(dropdown.options[dropdown.value].text);
                }
            }

            if (selectedPPEs.Count > 0)
            {
                jobData["ppe"] = selectedPPEs; // save array
            }
        }

        // ✅ Add time slots
        Dictionary<string, object> timeSlots = new Dictionary<string, object>();
        int slotCounter = 1;
        foreach (Transform child in timeSlotsContainer)
        {
            TMP_Dropdown[] dropdowns = child.GetComponentsInChildren<TMP_Dropdown>();
            TMP_InputField[] inputs = child.GetComponentsInChildren<TMP_InputField>();

            if (dropdowns.Length < 4) continue;

            if (inputs.Length < 2)
            {
                ShowWarning($"⚠️ Slot {slotCounter} is missing input fields (expected Persons + Travel Allowance).");
                return;
            }

            string persons = inputs[0].text.Trim();
            string travelAllowance = inputs[1].text.Trim();

            if (string.IsNullOrWhiteSpace(persons))
            {
                ShowWarning($"'Persons' is required for Slot {slotCounter}.");
                return;
            }

            // Travel allowance can be optional → fallback to "0" if empty
            if (string.IsNullOrWhiteSpace(travelAllowance))
                travelAllowance = "0";

            Dictionary<string, object> slotData = new Dictionary<string, object>
                {
                    { "start", $"{dropdowns[0].options[dropdowns[0].value].text} {dropdowns[1].options[dropdowns[1].value].text}" },
                    { "end",   $"{dropdowns[2].options[dropdowns[2].value].text} {dropdowns[3].options[dropdowns[3].value].text}" },
                    { "persons", persons },
                    { "travelAllowance", travelAllowance } // ✅ NEW FIELD
                };

            timeSlots[$"Slot{slotCounter++}"] = slotData;
        }

        if (timeSlots.Count > 0)
            jobData["timeSlots"] = timeSlots;


        // --- ✅ First check client email exists ---
        dbRef.Child("clients").OrderByChild("email").EqualTo(clientEmail).GetValueAsync().ContinueWithOnMainThread(clientsTask =>
        {
            if (clientsTask.IsCompleted && clientsTask.Result.Exists)
            {
                string foundClientId = null;
                foreach (DataSnapshot child in clientsTask.Result.Children)
                {
                    foundClientId = child.Key;
                    break;
                }

                Debug.Log($"✅ Client found. clientId: {foundClientId} (email: {clientEmail})");
                jobData["clientId"] = foundClientId;

                // 🔹 Now fetch admin name from adminprofiles
                dbRef.Child("adminprofiles").Child(adminId).GetValueAsync().ContinueWithOnMainThread(adminTask =>
                {
                    string adminName = "Unknown";
                    if (adminTask.IsCompleted && adminTask.Result.Exists)
                    {
                        adminName = adminTask.Result.Child("name").Value?.ToString() ?? "Unknown";
                    }

                    jobData["jobPostedBy"] = new Dictionary<string, object>
                {
                    { "name", adminName },
                    { "adminEmail", adminEmail },
                    { "postedDate", DateTime.Now.ToString("yyyy-MM-dd") }
                };

                    // ✅ Save job
                    dbRef.Child("jobs").Child(jobId).SetValueAsync(jobData).ContinueWithOnMainThread(saveTask =>
                    {
                        if (saveTask.IsCompleted)
                        {
                            Debug.Log("✅ Event job posted successfully to Firebase.");
                            if (JobPanel != null) JobPanel.SetActive(false);
                            ResetForm();
                        }
                        else
                        {
                            Debug.LogError("❌ Failed to post event job: " + saveTask.Exception);
                            ShowWarning("❌ Failed to save job to Firebase.");
                        }
                    });
                });
            }
            else
            {
                Debug.LogError($"❌ Client email not found: {clientEmail}");
                ShowWarning("❌ Client email not found. Enter a correct email. Job not saved.");
            }
        });
    }




    private void ShowWarning(string message)
    {
        warningText.text = message;
        warningText.gameObject.SetActive(true);
    }

    public void OnOpenButtonClick()
    {
        JobPanel.SetActive(true);
    }

    public void OnCloseButtonClick()
    {
        JobPanel.SetActive(false);
        ResetForm();
    }

    private void ResetForm()
    {
        sitenameInput.text = "";
        locationInput.text = "";
        postcodeInput.text = "";
        jobNatureDropdown.value = 0;
        staffWorkingAreaInput.text = "";
        eventDatesInput.text = "";
        eventEndDateInput.text = "";
        assignmentDetailsInput.text = "";
        appearanceUniformDropdown.value = 0;
        guardRateInput.text = "";
        clientRateInput.text = "";
        emailInput.text = "";
        if (licenseRequirementToggle != null) licenseRequirementToggle.isOn = false;
        if (paymentTermsDropdown != null) paymentTermsDropdown.value = 0; // ✅ reset

        if (breakTimeToggle != null) breakTimeToggle.isOn = false;
        if (breakTimeDropdown != null) breakTimeDropdown.value = 0;

        foreach (Transform child in timeSlotsContainer)
            Destroy(child.gameObject);

        // Clear PPE container on reset
        foreach (Transform child in ppeContainer)
            Destroy(child.gameObject);

        ppeContainer.gameObject.SetActive(false);
        ppePanel.gameObject.SetActive(false);


        InstantiateTimeSlot();
    }
}

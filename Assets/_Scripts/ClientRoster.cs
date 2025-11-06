using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections.Generic;
using System;
using System.IO;
using System.Text;
using System.Linq;
using iTextSharp.text;
using iTextSharp.text.pdf;
using System.Globalization;
using SFB;

public class ClientRoster : MonoBehaviour
{
    private DatabaseReference dbRef;

    [Header("UI References")]
    public Transform clientListContainer;
    public GameObject clientButtonPrefab;
    public GameObject rowPrefab;
    public TextMeshProUGUI outputText;

    public Transform weeklyRosterContainer;   // Parent layout
    public GameObject dayCellPrefab;          // For Mon–Sun
    public GameObject dutyPrefab;             // For each guard’s duty

    public Button prevWeekBtn;
    public Button nextWeekBtn;
    public Button currentWeekBtn;

    private DateTime currentWeekStart; // tracks current week’s Monday


    [Header("Export Column Toggles")]
    public GameObject togglePanel;
    public Toggle clientToggle;
    public Toggle siteToggle;
    public Toggle assignmentToggle;
    public Toggle guardNameToggle;
    public Toggle dayToggle;
    public Toggle slotToggle;
    public Toggle addressToggle;
    public Toggle postCodeToggle;
    public Toggle contactToggle;
    public Toggle siaNumberToggle;
    public Toggle siaSectorToggle;
    public Toggle siaExpiryToggle;
    public Button confirmToggleBtn;
    private HashSet<string> selectedColumns = new HashSet<string>();

    [Header("Date Range Filters")]
    public TMP_InputField startDateInput;
    public TMP_InputField endDateInput;
    public List<DutyData> allDuties;     // comes from LoadRoster()

    private DateTime? filterStart;
    private DateTime? filterEnd;

    [Header("UI")]
    public Button exportButton;

    [Header("Filter Panel")]
    public GameObject filterPanel;
    public Toggle siaTypeToggle;
    public Toggle dateToggle;
    public Toggle locationToggle;
    public Toggle dobToggle;
    public Button confirmButton;
    private string selectedClientId; // store which client was clicked
    [Header("🧾 Client Info UI")]
    public GameObject clientInfoPanel;            // The panel that shows client info
    public TMP_Text companyNameText;
    public TMP_Text billingAddressText;
    public TMP_Text telephoneText;
    public TMP_Text vatNumberText;
    public TMP_Text emailText;
    public Button closeClientPanelButton;
    [Header("📋 Site Info UI")]
    public GameObject siteInfoPanel;         // Panel for site info
    public TMP_Text companyNameSiteText;
    public TMP_Text siteNameText;
    public TMP_Text eventLocationText;
    public TMP_Text eventContactText;
    public TMP_Text postcodeText;
    public TMP_Text assignmentDetailsText;
    public Button closeSitePanelButton;


    private void OnClientButtonClicked(string clientId)
    {
        selectedClientId = clientId;
        filterPanel.SetActive(true);  // show checkboxes panel
    }

    // Store mapping clientId → (companyName, jobIds)
    private Dictionary<string, (string companyName, List<(string jobId, string guardId, string selectedSlot)>)> clientData =
      new Dictionary<string, (string, List<(string, string, string)>)>();

    // ---- flattened duty list (one duty per row) ----
    private List<DutyRow> flatDuties = new List<DutyRow>();
    // Master list for ALL duties across weeks
    private List<DutyRow> allDutiesMaster = new List<DutyRow>();
    [System.Serializable]
    public class DutyRow
    {
        public string client;
        public string clientId;
        public string site;
        public string jobId;
        public string assignmentDetails;

        public string guardId;
        public string guardName;
        public string slot;          // cleaned selectedSlot
        public DateTime day;

        // Extra Guard Info
        public string address;
        public string postCode;
        public string contactNumber;

        // Multiple licenses possible
        public List<SIALicense> licenses = new List<SIALicense>();
    }

    [System.Serializable]
    public class SIALicense
    {
        public string number;
        public string type;
        public string expiry;
        public string liclink;
    }

    private void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        //if (confirmButton != null)
        //    confirmButton.onClick.AddListener(OnConfirmFilters);

        // Initialize with current week
        currentWeekStart = GetMondayOfWeek(DateTime.Now);
        // optionally immediately load:
        // LoadRoster(currentWeekStart);

        // Hook up buttons (null-checks)
        if (prevWeekBtn != null)
            prevWeekBtn.onClick.AddListener(() => LoadRoster(currentWeekStart.AddDays(-7)));
        if (nextWeekBtn != null)
            nextWeekBtn.onClick.AddListener(() => LoadRoster(currentWeekStart.AddDays(7)));
        if (currentWeekBtn != null)
            currentWeekBtn.onClick.AddListener(() => LoadRoster(GetMondayOfWeek(DateTime.Now)));
        //if (exportButton != null)
        //    exportButton.onClick.AddListener(OnExportClicked);

        if (confirmToggleBtn != null)
            confirmToggleBtn.onClick.AddListener(OnConfirmToggles);

        if (clientInfoPanel != null)
            clientInfoPanel.SetActive(false); // Hide panel by default

        if (siteInfoPanel != null)
            siteInfoPanel.SetActive(false);

        if (closeClientPanelButton != null)
            closeClientPanelButton.onClick.AddListener(() =>
            {
                clientInfoPanel.SetActive(false);
                companyNameText.text = "";
                billingAddressText.text = "";
                telephoneText.text = "";
                vatNumberText.text = "";
                emailText.text = "";
            });
        if (closeSitePanelButton != null)
            closeSitePanelButton.onClick.AddListener(() =>
            {
                siteInfoPanel.SetActive(false);
                companyNameSiteText.text = "";
                siteNameText.text = "";
                eventLocationText.text = "";
                postcodeText.text = "";
                assignmentDetailsText.text = "";
                eventContactText.text = "";
            });

    }
    private void OnConfirmToggles()
    {
        selectedColumns.Clear();

        if (clientToggle.isOn) selectedColumns.Add("CLIENT");
        if (siteToggle.isOn) selectedColumns.Add("SITE");
        if (assignmentToggle.isOn) selectedColumns.Add("ASSIGNMENT");
        if (guardNameToggle.isOn) selectedColumns.Add("GUARD_NAME");

        // DAY is always included (remove toggle)
        selectedColumns.Add("DAY");

        if (slotToggle.isOn) selectedColumns.Add("SLOT");
        if (addressToggle.isOn) selectedColumns.Add("ADDRESS");
        if (postCodeToggle.isOn) selectedColumns.Add("POSTCODE");
        if (contactToggle.isOn) selectedColumns.Add("CONTACT");
        if (siaNumberToggle.isOn) selectedColumns.Add("SIA_NUMBER");
        if (siaSectorToggle.isOn) selectedColumns.Add("SIA_SECTOR");
        if (siaExpiryToggle.isOn) selectedColumns.Add("SIA_EXPIRY");

        // Parse date range from input fields
        filterStart = ParseDate(startDateInput.text);
        filterEnd = ParseDate(endDateInput.text);

        togglePanel.SetActive(false); // hide panel after confirm
        OnExportClicked();
    }


    private DateTime GetMondayOfWeek(DateTime date)
    {
        int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
        return date.AddDays(-1 * diff).Date;
    }

    public void StartRoaster()
    {
        LoadRoster(GetMondayOfWeek(DateTime.Now));
    }
    private void LoadRoster(DateTime weekStart)
    {
        currentWeekStart = weekStart;

        Debug.Log($"[LoadRoster] Loading roster for week starting: {weekStart:dd MMM yyyy}");

        // ----- SAFETY CHECKS -----
        if (weeklyRosterContainer == null)
        {
            Debug.LogError("[LoadRoster] weeklyRosterContainer is NULL. Assign it in Inspector.");
            return;
        }
        if (rowPrefab == null)
        {
            Debug.LogError("[LoadRoster] rowPrefab is NULL. Assign the rowPrefab (used for header & rows) in Inspector.");
            return;
        }
        if (dutyPrefab == null)
        {
            Debug.LogWarning("[LoadRoster] dutyPrefab is NULL. Duties can't be created without it.");
        }

        // clear UI and data
        for (int i = weeklyRosterContainer.childCount - 1; i >= 0; i--)
            Destroy(weeklyRosterContainer.GetChild(i).gameObject);
        flatDuties.Clear();

        // ----- CREATE HEADER ROW (reuse rowPrefab) -----
        Debug.Log("[LoadRoster] Creating header row...");
        GameObject headerGO = Instantiate(rowPrefab, weeklyRosterContainer);
        headerGO.name = "HeaderRow";

        // Log children for debugging
        Debug.Log("[LoadRoster] HeaderRow children:");
        foreach (Transform child in headerGO.transform)
        {
            bool hasTmp = child.GetComponent<TMPro.TMP_Text>() != null;
            Debug.Log($"  - {child.name} (has TMP_Text: {hasTmp})");
        }

        // Fill header texts
        var clientHeader = headerGO.transform.Find("ClientText")?.GetComponent<TMPro.TMP_Text>();
        var siteHeader = headerGO.transform.Find("SiteText")?.GetComponent<TMPro.TMP_Text>();
        if (clientHeader != null) clientHeader.text = "CLIENT";
        else Debug.LogWarning("[LoadRoster] ClientText not found or missing TMP_Text on HeaderRow.");

        if (siteHeader != null) siteHeader.text = "SITE NAME";
        else Debug.LogWarning("[LoadRoster] SiteText not found or missing TMP_Text on HeaderRow.");

        // Day headers: Day0 .. Day6 should exist under the rowPrefab
        for (int dayIdx = 0; dayIdx < 7; dayIdx++)
        {
            DateTime day = weekStart.AddDays(dayIdx);
            Transform dayTransform = headerGO.transform.Find($"Day{dayIdx}");
            if (dayTransform == null)
            {
                Debug.LogWarning($"[LoadRoster] HeaderRow missing child 'Day{dayIdx}' — please add it to rowPrefab.");
                continue;
            }

            TMPro.TMP_Text dayTmp = dayTransform.GetComponent<TMPro.TMP_Text>() ?? dayTransform.GetComponentInChildren<TMPro.TMP_Text>();
            if (dayTmp != null)
                dayTmp.text = day.ToString("ddd, dd MMM"); // e.g. Mon, 22 Sep
            else
                Debug.LogWarning($"[LoadRoster] Day{dayIdx} found but no TMP_Text present. Add a TMP_Text to Day{dayIdx} for header labels.");
        }

        // ----- FETCH ACTIVE JOBS -----
        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.Result == null || !task.Result.Exists)
            {
                Debug.LogWarning("[LoadRoster] No active jobs found.");
                return;
            }

            Debug.Log($"[LoadRoster] Found {task.Result.ChildrenCount} guards in activejobs.");

            foreach (DataSnapshot guardNode in task.Result.Children) // guardId nodes
            {
                string guardId = guardNode.Key;
                Debug.Log($"[LoadRoster] Processing guardId={guardId}");

                foreach (DataSnapshot jobNode in guardNode.Children) // jobId nodes
                {
                    string jobId = jobNode.Key;
                    string status = jobNode.Child("status")?.Value?.ToString() ?? "N/A";
                    Debug.Log($"[LoadRoster] Checking jobId={jobId}, status={status}");

                    if (status != "awarded" && status != "completed")
                    {
                        Debug.Log($"[LoadRoster] Skipping jobId={jobId}, status not awarded/completed.");
                        continue;
                    }

                    string selectedSlot = jobNode.Child("selectedSlot")?.Value?.ToString() ?? "N/A";

                    // 🧹 Clean slot text (e.g. "Slot1: 9 AM - 6 PM (Persons: 0/1)" -> "9 AM - 6 PM")
                    string cleanSlot = selectedSlot;
                    if (cleanSlot.Contains(":"))
                    {
                        int colonIdx = cleanSlot.IndexOf(':');
                        cleanSlot = cleanSlot.Substring(colonIdx + 1).Trim();
                    }
                    if (cleanSlot.Contains("(Persons"))
                    {
                        int personsIdx = cleanSlot.IndexOf("(Persons");
                        if (personsIdx > 0)
                            cleanSlot = cleanSlot.Substring(0, personsIdx).Trim();
                    }
                    Debug.Log($"[LoadRoster] Clean slot for jobId={jobId}: {cleanSlot}");

                    // 🔹 Fetch job details from /jobs/{jobId}
                    dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jTask =>
                    {
                        if (!jTask.IsCompleted || jTask.Result == null || !jTask.Result.Exists)
                        {
                            Debug.LogWarning($"[LoadRoster] Job {jobId} not found in /jobs");
                            return;
                        }

                        DataSnapshot jobSnap = jTask.Result;

                        string assignmentDetails = jobSnap.Child("assignmentDetails")?.Value?.ToString() ?? "N/A";
                        string eventLocation = jobSnap.Child("eventLocation")?.Value?.ToString() ?? "N/A";
                        string clientId = jobSnap.Child("clientId")?.Value?.ToString() ?? "N/A";

                        Debug.Log($"[LoadRoster] Job details loaded: assignment={assignmentDetails}, site={eventLocation}, clientId={clientId}");

                        string startStr = jobSnap.Child("date")?.Value?.ToString();
                        string endStr = jobSnap.Child("enddate")?.Value?.ToString();

                        DateTime startDate, endDate;
                        if (!DateTime.TryParse(startStr, out startDate)) startDate = DateTime.Today;
                        if (!DateTime.TryParse(endStr, out endDate)) endDate = DateTime.Today;

                        // 🔹 Fetch guard details (name, address, contact, licenses)
                        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(gTask =>
                        {
                            string guardName = "Unknown";
                            string address = "N/A";
                            string postCode = "N/A";
                            string contactNumber = "N/A";
                            List<SIALicense> licenses = new List<SIALicense>();

                            if (gTask.IsCompleted && gTask.Result != null && gTask.Result.Exists)
                            {
                                DataSnapshot gSnap = gTask.Result;
                                guardName = gSnap.Child("name")?.Value?.ToString() ?? guardName;
                                address = gSnap.Child("address")?.Value?.ToString() ?? address;
                                postCode = gSnap.Child("postCode")?.Value?.ToString() ?? postCode;
                                contactNumber = gSnap.Child("contactNumber")?.Value?.ToString() ?? contactNumber;

                                if (gSnap.Child("siaLicenses") != null && gSnap.Child("siaLicenses").Exists)
                                {
                                    foreach (DataSnapshot lic in gSnap.Child("siaLicenses").Children)
                                    {
                                        var s = new SIALicense
                                        {
                                            number = lic.Child("number")?.Value?.ToString() ?? "N/A",
                                            type = lic.Child("type")?.Value?.ToString() ?? "N/A",
                                            expiry = lic.Child("expiry")?.Value?.ToString() ?? "N/A",
                                            liclink = lic.Child("liclink")?.Value?.ToString() ?? "N/A"
                                        };
                                        licenses.Add(s);
                                    }
                                }
                            }

                            string displayName = status == "completed" ? $"{guardName}" :
                                                 status == "awarded" ? $"{guardName}" :
                                                 guardName;

                            Debug.Log($"[LoadRoster] Guard resolved: {displayName} / address={address} / postCode={postCode}");

                            // 🔹 Fetch client name
                            dbRef.Child("clients").Child(clientId).Child("companyName").GetValueAsync().ContinueWithOnMainThread(cTask =>
                            {
                                string clientName = "Unknown Client";
                                if (cTask.IsCompleted && cTask.Result != null && cTask.Result.Exists)
                                    clientName = cTask.Result.Value.ToString();

                                Debug.Log($"[LoadRoster] Client name resolved: {clientName}");

                                // Place duties in a client-row style AND collect flat duties
                                AssignDutiesToRow(
                                    clientName,
                                    assignmentDetails,
                                    eventLocation,
                                    displayName,
                                    cleanSlot,
                                    startDate,
                                    endDate,
                                    weekStart,
                                    clientId,
                                    jobId,
                                    guardId,
                                    address,
                                    postCode,
                                    contactNumber,
                                    licenses
                                );
                            }); // end client fetch
                        }); // end guard fetch
                    }); // end job fetch
                } // end jobNode
            } // end guardNode
        }); // end activejobs
    } // end LoadRoster

    // single helper used by job->guard->client fetch callbacks
    void AssignDutiesToRow(string clientName, string assignmentDetails, string eventLocation,
                       string guardName, string slot,
                       DateTime startDate, DateTime endDate, DateTime weekStartLocal,
                       string clientId, string jobId, string guardId,
                       string address, string postCode, string contactNumber,
                       List<SIALicense> licenses)
    {
        string rowKey = $"{clientName}_{assignmentDetails}_{eventLocation}";
        Transform row = weeklyRosterContainer.Find(rowKey);

        // create row UI if needed
        if (row == null)
        {
            GameObject rowGO = Instantiate(rowPrefab, weeklyRosterContainer);
            rowGO.name = rowKey;
            row = rowGO.transform;

            var clientText = row.Find("ClientText")?.GetComponent<TMPro.TMP_Text>();
            var siteText = row.Find("SiteText")?.GetComponent<TMPro.TMP_Text>();

            if (clientText != null) clientText.text = clientName;
            if (siteText != null) siteText.text = $"{assignmentDetails} {eventLocation}";

            // 🧩 Attach button listeners (if those objects or their parents have Button)
            var clientBtn = row.Find("ClientText")?.GetComponent<Button>();
            var siteBtn = row.Find("SiteText")?.GetComponent<Button>();

            if (clientBtn != null)
            {
                clientBtn.onClick.RemoveAllListeners();
                clientBtn.onClick.AddListener(() =>
                {
                    Debug.Log($"🖱️ ClientText clicked for {clientName} | ClientID: {clientId}");

                    // 🔥 Fetch client details from Firebase
                    FirebaseDatabase.DefaultInstance
                        .GetReference("clients")
                        .Child(clientId)
                        .GetValueAsync()
                        .ContinueWithOnMainThread(task =>
                        {
                            if (task.IsFaulted)
                            {
                                Debug.LogError($"❌ Failed to fetch client data: {task.Exception}");
                                return;
                            }
                            if (!task.Result.Exists)
                            {
                                Debug.LogWarning($"⚠️ No client data found for ID: {clientId}");
                                return;
                            }

                            DataSnapshot snap = task.Result;
                            string companyName = snap.Child("companyName").Value?.ToString() ?? "N/A";
                            string billingAddress = snap.Child("billingAddress").Value?.ToString() ?? "N/A";
                            string telephone = snap.Child("telephone").Value?.ToString() ?? "N/A";
                            string vatNumber = snap.Child("vatNumber").Value?.ToString() ?? "N/A";
                            string email = snap.Child("email").Value?.ToString() ?? "N/A";

                            Debug.Log($"🏢 Client Info:\n" +
                                      $"• Company Name: {companyName}\n" +
                                      $"• Billing Address: {billingAddress}\n" +
                                      $"• Telephone: {telephone}\n" +
                                      $"• VAT Number: {vatNumber}\n" +
                                      $"• Email: {email}");

                            // 🧾 Show data on panel
                            if (clientInfoPanel != null)
                            {
                                clientInfoPanel.SetActive(true);
                            }

                            if (companyNameText != null) companyNameText.text = $"Company: {companyName}";
                            if (billingAddressText != null) billingAddressText.text = $"Address: {billingAddress}";
                            if (telephoneText != null) telephoneText.text = $"Telephone: {telephone}";
                            if (vatNumberText != null) vatNumberText.text = $"VAT: {vatNumber}";
                            if (emailText != null) emailText.text = $"Email: {email}";
                        });
                });
            }


            // 🧠 SITE BUTTON
            if (siteBtn != null)
            {
                siteBtn.onClick.RemoveAllListeners();
                siteBtn.onClick.AddListener(() =>
                {
                    Debug.Log($"📍 SiteText clicked for {assignmentDetails} ({eventLocation}) | JobID: {jobId}");

                    string companyName = "N/A"; // We'll fill this first

                    // 1️⃣ Fetch company name from clients table
                    FirebaseDatabase.DefaultInstance
                        .GetReference("clients")
                        .Child(clientId)
                        .Child("companyName")
                        .GetValueAsync()
                        .ContinueWithOnMainThread(clientTask =>
                        {
                            if (clientTask.IsCompleted && clientTask.Result.Exists)
                            {
                                companyName = clientTask.Result.Value?.ToString() ?? "N/A";
                                Debug.Log($"🏢 Company Name: {companyName}");
                            }
                            else
                            {
                                Debug.LogWarning($"⚠️ Could not find companyName for clientId: {clientId}");
                            }

                            // 2️⃣ Fetch site/job details after company name
                            FirebaseDatabase.DefaultInstance
                                .GetReference("jobs")
                                .Child(jobId)
                                .GetValueAsync()
                                .ContinueWithOnMainThread(jobTask =>
                                {
                                    if (jobTask.IsFaulted)
                                    {
                                        Debug.LogError($"❌ Failed to fetch job data: {jobTask.Exception}");
                                        return;
                                    }
                                    if (!jobTask.Result.Exists)
                                    {
                                        Debug.LogWarning($"⚠️ No job data found for ID: {jobId}");
                                        return;
                                    }

                                    DataSnapshot jobSnap = jobTask.Result;
                                    string siteName = jobSnap.Child("siteName").Value?.ToString() ?? "N/A";
                                    string eventLoc = jobSnap.Child("eventLocation").Value?.ToString() ?? "N/A";
                                    string eventContact = jobSnap.Child("eventContact").Value?.ToString() ?? "N/A";
                                    string postcode = jobSnap.Child("postcode").Value?.ToString() ?? "N/A";
                                    string assignmentDet = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "N/A";

                                    Debug.Log($"📋 SITE INFO:\n" +
                                              $"• Site Name: {siteName}\n" +
                                              $"• Event Location: {eventLoc}\n" +
                                              $"• Event Contact: {eventContact}\n" +
                                              $"• Postcode: {postcode}\n" +
                                              $"• Assignment Details: {assignmentDet}");

                                    // 🧾 Show in UI panel
                                    if (siteInfoPanel != null)
                                        siteInfoPanel.SetActive(true);

                                    if (companyNameSiteText != null) companyNameSiteText.text = $"Company: {companyName}";
                                    if (siteNameText != null) siteNameText.text = $"Site Name: {siteName}";
                                    if (eventLocationText != null) eventLocationText.text = $"Event Location: {eventLoc}";
                                    if (eventContactText != null) eventContactText.text = $"Event Contact: {eventContact}";
                                    if (postcodeText != null) postcodeText.text = $"Postcode: {postcode}";
                                    if (assignmentDetailsText != null) assignmentDetailsText.text = $"Assignment: {assignmentDet}";
                                });
                        });
                });
            }


            Debug.Log($"[AssignDutiesToRow] Created new row for {clientName} / {assignmentDetails} / {eventLocation}");
        }

        else
        {
            Debug.Log($"[AssignDutiesToRow] Reusing existing row: {rowKey}");
        }

        // Add each day's duty
        for (int dayIdx = 0; dayIdx < 7; dayIdx++)
        {
            DateTime day = weekStartLocal.AddDays(dayIdx);
            if (day.Date < startDate.Date || day.Date > endDate.Date) continue;

            // 🔹 Build duty object
            var duty = new DutyRow
            {
                client = clientName,
                clientId = clientId,
                site = eventLocation,
                jobId = jobId,
                assignmentDetails = assignmentDetails,
                guardId = guardId,
                guardName = guardName,
                slot = slot,
                day = day,
                address = address,
                postCode = postCode,
                contactNumber = contactNumber,
                licenses = licenses != null ? new List<SIALicense>(licenses) : new List<SIALicense>()
            };

            // 🔹 Add to both lists
            flatDuties.Add(duty);        // current week
            allDutiesMaster.Add(duty);   // global history for export

            Debug.Log($"[AssignDutiesToRow] Added duty: {guardName} / {slot} / {day:yyyy-MM-dd} " +
                      $"→ flatDuties={flatDuties.Count}, allDutiesMaster={allDutiesMaster.Count}");

            // 🔹 Instantiate UI cell
            Transform dayCell = row.Find($"Day{dayIdx}");
            if (dayCell == null)
            {
                Debug.LogWarning($"[AssignDutiesToRow] Missing Day{dayIdx} container in prefab {row.name}");
                continue;
            }

            GameObject dutyGO = Instantiate(dutyPrefab, dayCell);
            dutyGO.name = $"Duty_{guardName}_{day:yyyyMMdd}";

            var slotText = dutyGO.transform.Find("SlotText")?.GetComponent<TMPro.TMP_Text>();
            var guardNameText = dutyGO.transform.Find("GuardName")?.GetComponent<TMPro.TMP_Text>();

            if (slotText != null) slotText.text = slot;
            else Debug.LogWarning($"[AssignDutiesToRow] SlotText not found in dutyPrefab for {dutyGO.name}.");

            if (guardNameText != null) guardNameText.text = guardName;
            else Debug.LogWarning($"[AssignDutiesToRow] GuardName not found in dutyPrefab for {dutyGO.name}.");

            Debug.Log($"[AssignDutiesToRow] UI Duty created: {slot} / {guardName} on {day:yyyy-MM-dd}");
        }
    }


    private DateTime? ParseDate(string input)
    {
        if (string.IsNullOrEmpty(input)) return null;

        DateTime dt;

        // ✅ First try strict ISO format (yyyy-MM-dd)
        if (DateTime.TryParseExact(input, "yyyy-MM-dd",
                                   System.Globalization.CultureInfo.InvariantCulture,
                                   System.Globalization.DateTimeStyles.None,
                                   out dt))
        {
            return dt.Date;
        }

        // ✅ Fallback: try normal parsing (e.g. "Tue, 30 Sep")
        if (DateTime.TryParse(input, out dt))
        {
            return dt.Date;
        }

        // ❌ Invalid input
        return null;
    }

    public void OnExportClicked()
    {
        if (allDutiesMaster == null || allDutiesMaster.Count == 0)
        {
            Debug.LogWarning("[Export] No roster data available.");
            return;
        }

        string defaultName = $"Roster_{DateTime.Now:yyyyMMdd_HHmm}";
        string path = StandaloneFileBrowser.SaveFilePanel("Save Roster Export", "", defaultName, "csv");

        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("❌ Export cancelled by user");
            return;
        }

        // strip extension
        string basePath = Path.ChangeExtension(path, null);

        string csvPath = basePath + ".csv";
        string pdfPath = basePath + ".pdf";

        Debug.Log($"💾 User chose save location:");
        Debug.Log($"   CSV → {csvPath}");
        Debug.Log($"   PDF → {pdfPath}");

        SaveRosterToCSV(csvPath);
        SaveRosterToPDF(pdfPath);

        Debug.Log("✅ Export Completed!");
    }

    // =================== CSV EXPORT ===================
    public void SaveRosterToCSV(string savePath)
    {
        Debug.Log("📂 Starting CSV export...");

        if (!TryParseDate(startDateInput.text, out DateTime filterStart))
        {
            Debug.LogError($"❌ Could not parse Start Date: {startDateInput.text}");
            return;
        }
        if (!TryParseDate(endDateInput.text, out DateTime filterEnd))
        {
            Debug.LogError($"❌ Could not parse End Date: {endDateInput.text}");
            return;
        }

        var filteredDuties = allDutiesMaster
            .Where(d => d.day.Date >= filterStart.Date && d.day.Date <= filterEnd.Date)
            .OrderBy(d => d.day)
            .ToList();

        Debug.Log($"📊 Total Duties in allDutiesMaster: {allDutiesMaster.Count}, Filtered: {filteredDuties.Count}");

        if (filteredDuties.Count == 0)
        {
            Debug.LogWarning("⚠ No duties found in the selected date range.");
            return;
        }

        using (StreamWriter writer = new StreamWriter(savePath, false))
        {
            writer.WriteLine("Guard Name,Assignment,Location,Day,Slot,Address,PostCode,Contact");

            foreach (var duty in filteredDuties)
            {
                writer.WriteLine($"{duty.guardName},{duty.assignmentDetails},{duty.site},{duty.day:yyyy-MM-dd},{duty.slot},{duty.address},{duty.postCode},{duty.contactNumber}");
            }
        }

        Debug.Log($"✅ CSV Export complete! File saved at: {savePath}");
    }

    // =================== PDF EXPORT ===================
    public void SaveRosterToPDF(string savePath)
    {
        Debug.Log("📂 Starting PDF export...");

        if (!TryParseDate(startDateInput.text, out DateTime filterStart))
        {
            Debug.LogError($"❌ Could not parse Start Date: {startDateInput.text}");
            return;
        }
        if (!TryParseDate(endDateInput.text, out DateTime filterEnd))
        {
            Debug.LogError($"❌ Could not parse End Date: {endDateInput.text}");
            return;
        }

        var filteredDuties = allDutiesMaster
            .Where(d => d.day.Date >= filterStart.Date && d.day.Date <= filterEnd.Date)
            .OrderBy(d => d.day)
            .ToList();

        Debug.Log($"📊 Total Duties in allDutiesMaster: {allDutiesMaster.Count}, Filtered: {filteredDuties.Count}");

        if (filteredDuties.Count == 0)
        {
            Debug.LogWarning("⚠ No duties found in the selected date range.");
            return;
        }

        Document doc = new Document(PageSize.A4, 10f, 10f, 20f, 20f);
        PdfWriter.GetInstance(doc, new FileStream(savePath, FileMode.Create));
        doc.Open();

        Paragraph title = new Paragraph(
            $"Roster Export\nFrom {filterStart:yyyy-MM-dd} To {filterEnd:yyyy-MM-dd}\n\n",
            FontFactory.GetFont("Arial", 14, iTextSharp.text.Font.BOLD)
        );
        doc.Add(title);

        PdfPTable table = new PdfPTable(7);
        table.WidthPercentage = 100;

        string[] headers = { "Guard Name", "Assignment", "Site", "Day", "Slot", "Address", "PostCode" };
        foreach (var h in headers)
        {
            PdfPCell cell = new PdfPCell(new Phrase(
                h,
                FontFactory.GetFont("Arial", 10, iTextSharp.text.Font.BOLD)
            ));
            cell.BackgroundColor = new BaseColor(200, 200, 200);
            table.AddCell(cell);
        }

        foreach (var duty in filteredDuties)
        {
            table.AddCell(duty.guardName);
            table.AddCell(duty.assignmentDetails);
            table.AddCell(duty.site);
            table.AddCell(duty.day.ToString("yyyy-MM-dd"));
            table.AddCell(duty.slot);
            table.AddCell(duty.address);
            table.AddCell(duty.postCode);
        }

        doc.Add(table);
        doc.Close();

        Debug.Log($"✅ PDF Export complete! File saved at: {savePath}");
    }


    // 📌 Universal date parser (handles both yyyy-MM-dd and ddd, dd MMM)
    private bool TryParseDate(string input, out DateTime date)
    {
        input = input.Trim();
        string[] formats = { "yyyy-MM-dd", "ddd, dd MMM", "dd/MM/yyyy" };
        return DateTime.TryParseExact(
            input,
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date
        );
    }


    private void AddDutyRowPDF(PdfPTable table, DutyRow duty, SIALicense lic, iTextSharp.text.Font font)
    {
        foreach (var col in selectedColumns)
        {
            switch (col)
            {
                case "CLIENT": table.AddCell(duty.client); break;
                case "SITE": table.AddCell(duty.site); break;
                case "ASSIGNMENT": table.AddCell(duty.assignmentDetails); break;
                case "GUARD_NAME": table.AddCell(duty.guardName); break;
                case "DAY": table.AddCell(duty.day.ToString("ddd dd MMM")); break;
                case "SLOT": table.AddCell(duty.slot); break;
                case "ADDRESS": table.AddCell(duty.address); break;
                case "POSTCODE": table.AddCell(duty.postCode); break;
                case "CONTACT": table.AddCell(duty.contactNumber); break;
                case "SIA_NUMBER": table.AddCell(lic != null ? lic.number : "N/A"); break;
                case "SIA_SECTOR": table.AddCell(lic != null ? lic.type : "N/A"); break;
                case "SIA_EXPIRY": table.AddCell(lic != null ? lic.expiry : "N/A"); break;
            }
        }
    }



    // small helper to quote fields that contain commas/newlines
    private string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(",") || value.Contains("\"") || value.Contains("\n"))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }













    private void OnConfirmFilters()
    {
        filterPanel.SetActive(false);
        if (string.IsNullOrEmpty(selectedClientId) || !clientData.ContainsKey(selectedClientId))
            return;
        outputText.text = "";
        var data = clientData[selectedClientId];
        LogDivider();
        LogToUI($"🏢 Company: {data.companyName}");
        LogToUI("📋 Jobs:");
        foreach (var job in data.Item2)
        {
            // ✅ Show Slot if toggle is ON
            if (slotToggle.isOn)
            {
                LogToUI($"     ⏰ Slot: {job.selectedSlot}");
                string hours = CalculateHoursFromSlot(job.selectedSlot);
                LogToUI($"     ⏳ Hours: {hours}");
            }
            // Other details (guard + job fields)
            if (locationToggle.isOn || dateToggle.isOn || assignmentToggle.isOn || postCodeToggle.isOn || dobToggle.isOn || addressToggle.isOn || 
                guardNameToggle.isOn || contactToggle.isOn || siaNumberToggle.isOn || siaTypeToggle.isOn || siaExpiryToggle.isOn)
            {
                FetchGuardAndJobDetails_Filtered(job.guardId, job.jobId);
            }
        }
        LogDivider();
    }

    private void FetchGuardAndJobDetails_Filtered(string guardId, string jobId)
    {
        // Guard Details
        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(guardTask =>
        {
            if (guardTask.IsCompleted && guardTask.Result.Exists)
            {
                DataSnapshot guardSnap = guardTask.Result;

                string guardName = guardSnap.Child("name").Value?.ToString() ?? "N/A";
                string contactNumber = guardSnap.Child("contactNumber").Value?.ToString() ?? "N/A";
                string address = guardSnap.Child("address").Value?.ToString() ?? "N/A";
                string postCode = guardSnap.Child("postCode").Value?.ToString() ?? "N/A";
                string dob = guardSnap.Child("dob").Value?.ToString() ?? "N/A";

                string siaNumber = "N/A";
                string siaType = "N/A";
                string siaExpiry = "N/A";

                if (guardSnap.Child("siaLicenses").HasChildren)
                {
                    foreach (DataSnapshot license in guardSnap.Child("siaLicenses").Children)
                    {
                        siaNumber = license.Child("number").Value?.ToString() ?? "N/A";
                        siaType = license.Child("type").Value?.ToString() ?? "N/A";
                        siaExpiry = license.Child("expiry").Value?.ToString() ?? "N/A";
                        break;
                    }
                }

                if (guardNameToggle.isOn) LogToUI($"       👤 Guard Name: {guardName}");
                if (contactToggle.isOn) LogToUI($"       📞 Contact: {contactNumber}");
                if (addressToggle.isOn) LogToUI($"       📞 Address: {address}");
                if (postCodeToggle.isOn) LogToUI($"       📞 PostCode: {postCode}");
                if (dobToggle.isOn) LogToUI($"       📞 Date of Birth: {dob}");
                if (siaNumberToggle.isOn) LogToUI($"       🔑 SIA Number: {siaNumber}");
                if (siaTypeToggle.isOn) LogToUI($"       🏷️ SIA Type: {siaType}");
                if (siaExpiryToggle.isOn) LogToUI($"       📅 SIA Expiry: {siaExpiry}");
            }
        });

        // Job Details
        dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
        {
            if (jobTask.IsCompleted && jobTask.Result.Exists)
            {
                DataSnapshot jobSnap = jobTask.Result;

                string assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "N/A";
                string date = jobSnap.Child("date").Value?.ToString() ?? "N/A";
                string enddate = jobSnap.Child("enddate").Value?.ToString() ?? "N/A";
                string eventLocation = jobSnap.Child("eventLocation").Value?.ToString() ?? "N/A";

                if (assignmentToggle.isOn) LogToUI($"       📌 Assignment: {assignmentDetails}");
                if (dateToggle.isOn) LogToUI($"       📅 Date: {date} → {enddate}");
                if (locationToggle.isOn) LogToUI($"       📍 Location: {eventLocation}");
            }
        });
    }


    public void LoadClientRoster()
    {
        outputText.text = "";
        foreach (Transform child in clientListContainer)
            Destroy(child.gameObject);

        clientData.Clear();

        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                DataSnapshot activeJobsSnap = task.Result;
                HashSet<string> processedJobs = new HashSet<string>();

                foreach (DataSnapshot guardNode in activeJobsSnap.Children) // guardId
                {
                    string guardId = guardNode.Key;

                    foreach (DataSnapshot jobNode in guardNode.Children) // jobId
                    {
                        string jobId = jobNode.Key;
                        string status = jobNode.Child("status").Value?.ToString() ?? "N/A";

                        if ((status == "completed" || status == "awarded") && !processedJobs.Contains(jobId))
                        {
                            processedJobs.Add(jobId);

                            string selectedSlot = jobNode.Child("selectedSlot").Value?.ToString() ?? "N/A";

                            Debug.Log($"📌 Job {jobId} | Guard {guardId} | Slot {selectedSlot}");

                            // 👉 Pass guardId + slot forward
                            //FetchClientForJob(jobId, guardId, selectedSlot);
                        }
                    }
                }
            }
            else
            {
                LogToUI("❌ No active jobs found.");
            }
        });
    }

    private void FetchClientForJob(string jobId, string guardId, string selectedSlot)
    {
        dbRef.Child("jobs").Child(jobId).Child("clientId").GetValueAsync().ContinueWithOnMainThread(jobTask =>
        {
            if (jobTask.IsCompleted && jobTask.Result.Exists)
            {
                string clientId = jobTask.Result.Value?.ToString() ?? "N/A";

                if (clientId != "N/A")
                {
                    LoadClientDetails(clientId, jobId, guardId, selectedSlot);
                }
            }
        });
    }

    private void LoadClientDetails(string clientId, string jobId, string guardId, string selectedSlot)
    {
        dbRef.Child("clients").Child(clientId).GetValueAsync().ContinueWithOnMainThread(clientTask =>
        {
            if (clientTask.IsCompleted && clientTask.Result.Exists)
            {
                DataSnapshot clientSnap = clientTask.Result;

                string companyName = clientSnap.Child("companyName").Value?.ToString() ?? "N/A";
                string telephone = clientSnap.Child("telephone").Value?.ToString() ?? "N/A"; // ✅ Added

                if (!clientData.ContainsKey(clientId))
                {
                    // store telephone as part of companyName so we can access later
                    clientData[clientId] = ($"{companyName} (📞 {telephone})", new List<(string, string, string)>());
                    CreateClientButton(clientId, companyName);
                }

                // ✅ Store jobId + guardId + cleaned slot
                string cleanedSlot = selectedSlot;

                // Remove "SlotX:" if present
                int colonIndex = cleanedSlot.IndexOf(':');
                if (colonIndex >= 0)
                    cleanedSlot = cleanedSlot.Substring(colonIndex + 1).Trim();

                // Remove "(Persons...)" part if present
                int personsIndex = cleanedSlot.IndexOf("(Persons");
                if (personsIndex >= 0)
                    cleanedSlot = cleanedSlot.Substring(0, personsIndex).Trim();

                clientData[clientId].Item2.Add((jobId, guardId, cleanedSlot));
            }
        });
    }


    private void CreateClientButton(string clientId, string companyName)
    {
        GameObject btnObj = Instantiate(clientButtonPrefab, clientListContainer);
        TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();
        btnText.text = $"🏢 {companyName}";

        Button btn = btnObj.GetComponent<Button>();
        btn.onClick.AddListener(() =>
        {
            OnClientButtonClicked(clientId);
        });
    }

    private void FetchGuardAndJobDetails(string guardId, string jobId)
    {
        // --- Fetch Guard Details ---
        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(guardTask =>
        {
            if (guardTask.IsCompleted && guardTask.Result.Exists)
            {
                DataSnapshot guardSnap = guardTask.Result;

                string guardName = guardSnap.Child("name").Value?.ToString() ?? "N/A";
                string contactNumber = guardSnap.Child("contactNumber").Value?.ToString() ?? "N/A";

                string siaNumber = "N/A";
                string siaType = "N/A";
                string siaExpiry = "N/A";

                if (guardSnap.Child("siaLicenses").HasChildren)
                {
                    foreach (DataSnapshot license in guardSnap.Child("siaLicenses").Children)
                    {
                        siaNumber = license.Child("number").Value?.ToString() ?? "N/A";
                        siaType = license.Child("type").Value?.ToString() ?? "N/A";
                        siaExpiry = license.Child("expiry").Value?.ToString() ?? "N/A";
                        break; // first license only
                    }
                }

                LogToUI($"       👤 Guard Name: {guardName}");
                LogToUI($"       📞 Contact: {contactNumber}");
                LogToUI($"       🔑 SIA Number: {siaNumber}");
                LogToUI($"       🏷️ SIA Type: {siaType}");
                LogToUI($"       📅 SIA Expiry: {siaExpiry}");
            }
        });

        // --- Fetch Job Details ---
        dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(jobTask =>
        {
            if (jobTask.IsCompleted && jobTask.Result.Exists)
            {
                DataSnapshot jobSnap = jobTask.Result;

                string assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "N/A";
                string date = jobSnap.Child("date").Value?.ToString() ?? "N/A";
                string enddate = jobSnap.Child("enddate").Value?.ToString() ?? "N/A";
                string eventLocation = jobSnap.Child("eventLocation").Value?.ToString() ?? "N/A";
                string postcode = jobSnap.Child("postcode").Value?.ToString() ?? "N/A";

                LogToUI($"       📌 Assignment: {assignmentDetails}");
                LogToUI($"       📅 Date: {date} → {enddate}");
                LogToUI($"       📍 Location: {eventLocation}");
                LogToUI($"       📍 postcode: {postcode}");
            }
        });
    }
    private string CalculateHoursFromSlot(string slot)
    {
        if (string.IsNullOrEmpty(slot) || !slot.Contains("-"))
            return "0";

        string[] parts = slot.Split('-');
        if (parts.Length != 2)
            return "0";

        // Trim both parts
        string startStr = parts[0].Trim();
        string endStr = parts[1].Trim();

        if (System.DateTime.TryParse(startStr, out System.DateTime startTime) &&
            System.DateTime.TryParse(endStr, out System.DateTime endTime))
        {
            // Handle overnight shifts (end < start, e.g. 10:00 PM - 6:00 AM)
            if (endTime < startTime)
                endTime = endTime.AddDays(1);

            System.TimeSpan diff = endTime - startTime;
            return diff.TotalHours.ToString("F1"); // show 1 decimal place
        }

        return "0";
    }

    private void LogToUI(string message)
    {
        Debug.Log(message);
        if (outputText != null)
        {
            outputText.gameObject.SetActive(true);
            outputText.text += message + "\n";
        }
    }

    private void LogDivider()
    {
        LogToUI("━━━━━━━━━━━━━━━━━━━━━━");
    }
}
[Serializable]
public class DutyData
{
    public string guardName;
    public string assignmentDetails;
    public string location;
    public DateTime day;
    public string startTime;
    public string endTime;
    public double hours;
}
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using Firebase.Auth;
using iTextSharp.text.pdf;
using iTextSharp.text;
using SFB;
using System.IO;
using System.Text.RegularExpressions;
using System;
using System.Collections;
using System.Linq;
using UnityEngine.Audio;
using UnityEngine.Networking;

public class ViewGuardsProfile : MonoBehaviour
{
    [Header("UI References")]
    public GameObject mainPanel;
    public Transform guardListLayout;
    public GameObject guardButtonPrefab;
    public TextMeshProUGUI guardDetailsText;
    public Toggle verifyToggle;  // ✅ For marking as "active"
    public Toggle denyToggle;    // ✅ For marking as "deny"
    public GameObject detailsSection;

    private DatabaseReference dbRef;
    private string selectedGuardId = "";
    public TextMeshProUGUI adminNameTxt, adminEmailTxt; //  Add this
    public TextMeshProUGUI VerifiedGuards;

    public TMP_InputField subcontractorInputField;  // Input field for subcontractor name
    public TextMeshProUGUI debugText;
    public TMP_Dropdown subcontractorDropdown;  // Dropdown to fill
    public GameObject subcontractorPanel;

    [Header("Guard Profile Fields")]
    public TextMeshProUGUI nameText;
    public TextMeshProUGUI genderText;
    public TextMeshProUGUI dobText;
    public TextMeshProUGUI contactNumberText;
    public TextMeshProUGUI alternativeContactText;
    public TextMeshProUGUI cityText;
    public TextMeshProUGUI postCodeText;
    public TextMeshProUGUI nationalityText;
    public TextMeshProUGUI otherEmploymentText;
    public TextMeshProUGUI leisureText;
    public TextMeshProUGUI criminalRecordText;
    public TextMeshProUGUI bankruptcyText;
    public TextMeshProUGUI unavailableShiftsText;
    public TextMeshProUGUI holidayCommitmentsText;
    public TextMeshProUGUI k9CertificateText;
    public TextMeshProUGUI addressText;
    public TextMeshProUGUI nextOfKinText;
    public TextMeshProUGUI nextOfKinContactText;
    public TextMeshProUGUI relationshipText;

    [Header("Passport Section")]
    public TextMeshProUGUI needPassportText;
    public GameObject needPassportData;
    public TextMeshProUGUI passportNumberText;
    public TextMeshProUGUI passportExpiryText;
    public Button viewPassportButton;

    [Header("K9 Certificate Section")]
    public GameObject k9Object,k9sOpject; // parent container with 6 buttons
    public Button k9DogPicButton;
    public Button cagePicButton;
    public Button nasduCertificateButton;
    public Button highfieldCertificateButton;
    public Button teamCertificateButton;

    [Header("Visa Section")]
    public GameObject needVisaData;
    public GameObject needVisaData2;
    public TextMeshProUGUI needVisaText;
    public TextMeshProUGUI visaTypeText;
    public TextMeshProUGUI visaStartText;
    public TextMeshProUGUI visaEndText;
    public Button viewVisaButton;

    [Header("Vehicle Section")]
    public GameObject vehicleData;
    public TextMeshProUGUI doYouHaveCarText;
    public TextMeshProUGUI vehicleTypeText;
    public Button viewCarButton;


    [Header("Shared Image Viewer")]
    public GameObject ImagePanel; // panel with RawImage 
    public RawImage LoadImage;

    [Header("Addresses Section")]
    public Transform addressContainer;   // Vertical Layout Group container
    public GameObject addressPrefab;     // Prefab with text fields

    [Header("Payment Details")]
    public TextMeshProUGUI bankAccountNameText;
    public TextMeshProUGUI bankAccountNumberText;
    public TextMeshProUGUI bankNameText;
    public TextMeshProUGUI bankSortCodeText;
    public TextMeshProUGUI otherInformationText;

    [Header("Employment Section")]
    public GameObject employmentPrefab;
    public Transform employmentContainer; // Vertical Layout Group container

    [Header("Prefabs & Parents")]
    public GameObject licensePrefab; // Prefab with nested TextMesh + Button
    public Transform licenseParent;  // VerticalLayoutGroup container

    public RawImage profilePicImage;
    public Button profilePicButton;


    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        // Set up listeners
        verifyToggle.onValueChanged.AddListener(OnVerifyToggleChanged);
        denyToggle.onValueChanged.AddListener(OnDenyToggleChanged);

        // Hide panels on start
        mainPanel.SetActive(false);
        detailsSection.SetActive(false);
    }
    public void FetchActiveGuards()
    {
        ShowGuardsByStatus("active");
    }

    public void FetchDeniedGuards()
    {
        ShowGuardsByStatus("deny");
    }

    private void ShowGuardsByStatus(string statusToFilter)
    {
        mainPanel.SetActive(true);
        detailsSection.SetActive(false);

        foreach (Transform child in guardListLayout)
            Destroy(child.gameObject);

        dbRef.Child("guardusers").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError("❌ Failed to fetch guards: " + task.Exception);
                return;
            }

            if (task.IsCompleted && task.Result.Exists)
            {
                foreach (DataSnapshot guardSnapshot in task.Result.Children)
                {
                    string guardId = guardSnapshot.Key;
                    Dictionary<string, object> guardData = guardSnapshot.Value as Dictionary<string, object>;

                    if (guardData.ContainsKey("status") && guardData["status"].ToString() == statusToFilter)
                    {
                        string guardDisplayName = guardData.ContainsKey("name") ? guardData["name"].ToString() : guardId;

                        GameObject btnObj = Instantiate(guardButtonPrefab, guardListLayout);
                        btnObj.GetComponentInChildren<TextMeshProUGUI>().text = guardDisplayName;

                        btnObj.GetComponent<Button>().onClick.AddListener(() =>
                        {
                            ShowGuardDetails(guardId);
                            ShowGuardBasicProfile();
                        });
                        VerifiedGuards.gameObject.SetActive(false);
                    }
                    else
                    {
                        VerifiedGuards.gameObject.SetActive(true);
                        VerifiedGuards.text = "No Data to display";
                    }
                }
            }
            else
            {
                Debug.LogWarning("⚠️ No guard data found.");
            }
        });
    }

    public void FetchAllGuards()
    {
        mainPanel.SetActive(true);
        detailsSection.SetActive(false);

        foreach (Transform child in guardListLayout)
            Destroy(child.gameObject);

        dbRef.Child("guardusers").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError("❌ Failed to fetch guards: " + task.Exception);
                return;
            }

            if (task.IsCompleted && task.Result.Exists)
            {
                foreach (DataSnapshot guardSnapshot in task.Result.Children)
                {
                    string guardId = guardSnapshot.Key;
                    Dictionary<string, object> guardData = guardSnapshot.Value as Dictionary<string, object>;

                    string guardDisplayName = guardData.ContainsKey("name") ? guardData["name"].ToString() : guardId;

                    GameObject btnObj = Instantiate(guardButtonPrefab, guardListLayout);
                    btnObj.GetComponentInChildren<TextMeshProUGUI>().text = guardDisplayName;

                    btnObj.GetComponent<Button>().onClick.AddListener(() =>
                    {
                        ShowGuardDetails(guardId); // ✅ Now re-fetches latest
                    });

                }
            }
            else
            {
                Debug.LogWarning("⚠️ No guard data found.");
            }
        });
    }

    void ShowGuardDetails(string guardId)
    {
        selectedGuardId = guardId;

        dbRef.Child("guardusers").Child(guardId).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || !task.Result.Exists)
            {
                Debug.LogError("❌ Failed to fetch updated guard data.");
                return;
            }

            Dictionary<string, object> guardData = task.Result.Value as Dictionary<string, object>;
            guardDetailsText.text = ""; // Don’t show guard ID here

            List<string> excludeKeys = new List<string>
        {
            "jobid",
            "guardid",
            "status",
            "profilepic",
            "lastmodifiedby",
            "fcmtoken",
            "verification"
        };

            foreach (var field in guardData)
            {
                if (excludeKeys.Contains(field.Key.ToLower()))
                    continue;

                // ✅ Handle SIA Licenses
                if (field.Key == "siaLicenses")
                {
                    guardDetailsText.text += $"<b><size=105%>📜 SIA Licenses:</size></b>\n";
                    if (field.Value is List<object> licenseList)
                    {
                        for (int i = 0; i < licenseList.Count; i++)
                        {
                            guardDetailsText.text += $"  <b><size=100%>🔹 License {i + 1}:</size></b>\n";
                            if (licenseList[i] is Dictionary<string, object> licenseData)
                            {
                                foreach (var licField in licenseData)
                                {
                                    guardDetailsText.text += $"    <b><size=100%>{FormatKey(licField.Key)}:</size></b>\n";
                                    guardDetailsText.text += $"    <color=#444>{licField.Value}</color>\n\n";
                                }
                            }
                        }
                    }
                    else
                    {
                        guardDetailsText.text += "  No licenses found.\n\n";
                    }
                }
                // ✅ Handle Addresses
                else if (field.Key == "Addresses" && field.Value is Dictionary<string, object> addressMap)
                {
                    guardDetailsText.text += $"<b><size=105%>🏠 Address Details:</size></b>\n";
                    foreach (var addrEntry in addressMap)
                    {
                        guardDetailsText.text += $"  <b><size=100%>🔹 {FormatKey(addrEntry.Key)}:</size></b>\n";
                        if (addrEntry.Value is Dictionary<string, object> addrDetails)
                        {
                            foreach (var addrField in addrDetails)
                            {
                                guardDetailsText.text += $"    <b><size=100%>{FormatKey(addrField.Key)}:</size></b>\n";
                                guardDetailsText.text += $"    <color=#444>{addrField.Value}</color>\n\n";
                            }
                        }
                    }
                }
                // ✅ Handle Employment (like Addresses)
                else if (field.Key == "Employment" && field.Value is Dictionary<string, object> employmentDict)
                {
                    guardDetailsText.text += $"<b><size=105%>📌 Employment History:</size></b>\n\n";
                    foreach (var emp in employmentDict)
                    {
                        if (emp.Value is Dictionary<string, object> empDetails)
                        {
                            guardDetailsText.text += $"<b><size=100%>• {FormatKey(emp.Key)}:</size></b>\n";
                            foreach (var empField in empDetails)
                            {
                                guardDetailsText.text += $"   <b><size=100%>{FormatKey(empField.Key)}:</size></b>\n";
                                guardDetailsText.text += $"   <color=#444>{empField.Value}</color>\n\n";
                            }
                            guardDetailsText.text += "\n";
                        }
                    }
                }
                // ✅ Handle nested dictionary
                else if (field.Value is Dictionary<string, object> nestedDict)
                {
                    guardDetailsText.text += $"<b><size=105%>🔹 {FormatKey(field.Key)}:</size></b>\n";
                    foreach (var subField in nestedDict)
                    {
                        guardDetailsText.text += $"  <b><size=100%>{FormatKey(subField.Key)}:</size></b>\n";
                        guardDetailsText.text += $"  <color=#444>{subField.Value}</color>\n\n";
                    }
                }
                // ✅ Normal key-value
                else
                {
                    guardDetailsText.text += $"<b><size=105%>• {FormatKey(field.Key)}:</size></b>\n";
                    guardDetailsText.text += $"<color=#444>{field.Value}</color>\n\n";
                }
            }
            // ✅ Toggle logic
            verifyToggle.onValueChanged.RemoveListener(OnVerifyToggleChanged);
            denyToggle.onValueChanged.RemoveListener(OnDenyToggleChanged);

            verifyToggle.gameObject.SetActive(true);
            denyToggle.gameObject.SetActive(true);
            verifyToggle.interactable = true;
            denyToggle.interactable = true;

            string status = guardData.ContainsKey("status") ? guardData["status"].ToString() : "";
            verifyToggle.isOn = status == "active";
            denyToggle.isOn = status == "deny";

            verifyToggle.onValueChanged.AddListener(OnVerifyToggleChanged);
            denyToggle.onValueChanged.AddListener(OnDenyToggleChanged);

            detailsSection.SetActive(true);

            // ✅ Show last modified by (separate from details text)
            // ✅ Show last modified by (separate fields)
            if (guardData.ContainsKey("lastModifiedBy") && guardData["lastModifiedBy"] is Dictionary<string, object> modInfo)
            {
                string modName = modInfo.ContainsKey("name") ? modInfo["name"].ToString() : "Unknown";
                string modEmail = modInfo.ContainsKey("email") ? modInfo["email"].ToString() : "Unknown";

                if (adminNameTxt != null)
                    adminNameTxt.text = $"{modName}";

                if (adminEmailTxt != null)
                    adminEmailTxt.text = $"{modEmail}";
            }
            else
            {
                if (adminNameTxt != null) adminNameTxt.text = "";
                if (adminEmailTxt != null) adminEmailTxt.text = "";
            }

        });
    }


    private string FormatKey(string key)
    {
        // Converts camelCase or PascalCase to spaced and titled
        return System.Text.RegularExpressions.Regex.Replace(key, "(\\B[A-Z])", " $1").Replace("_", " ");
    }
    void OnVerifyToggleChanged(bool isOn)
    {
        if (string.IsNullOrEmpty(selectedGuardId)) return;
        if (isOn)
        {
            denyToggle.isOn = false; // uncheck deny
            UpdateStatusInFirebase("active");
        }
    }

    void OnDenyToggleChanged(bool isOn)
    {
        if (string.IsNullOrEmpty(selectedGuardId)) return;
        if (isOn)
        {
            verifyToggle.isOn = false; // uncheck verify
            UpdateStatusInFirebase("deny");
        }
    }

    void UpdateStatusInFirebase(string statusValue)
    {
        FirebaseUser currentUser = FirebaseAuth.DefaultInstance.CurrentUser;

        if (currentUser == null)
        {
            Debug.LogWarning("⛔ No admin user is currently signed in.");
            return;
        }

        string adminId = currentUser.UserId;
        string adminEmail = currentUser.Email;

        dbRef.Child("adminprofiles").Child(adminId).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                string adminName = task.Result.Child("name").Value?.ToString() ?? "Unknown";

                string debugMessage = $"🛠️ Admin '{adminName}' ({adminEmail}) is updating guard status to \"{statusValue}\" for Guard ID: {selectedGuardId}";
                Debug.Log(debugMessage);

                if (adminNameTxt != null)
                    adminNameTxt.text = $"{adminName}";

                if (adminEmailTxt != null)
                    adminEmailTxt.text = $"{adminEmail}";


                // Save status
                dbRef.Child("guardusers").Child(selectedGuardId).Child("status").SetValueAsync(statusValue)
                    .ContinueWithOnMainThread(setTask =>
                    {
                        if (setTask.IsCompleted)
                            Debug.Log($"✅ Status updated to \"{statusValue}\" for Guard ID: {selectedGuardId}");
                        else
                            Debug.LogError("❌ Failed to update status: " + setTask.Exception);
                    });

                AdminInfo adminInfo = new AdminInfo(adminName, adminEmail);
                string json = JsonUtility.ToJson(adminInfo);

                dbRef.Child("guardusers").Child(selectedGuardId).Child("lastModifiedBy").SetRawJsonValueAsync(json)
                    .ContinueWithOnMainThread(saveTask =>
                    {
                        if (saveTask.IsCompleted)
                            Debug.Log("✅ Admin info saved under lastModifiedBy.");
                        else
                            Debug.LogError("❌ Failed to save admin info: " + saveTask.Exception);
                    });

            }
            else
            {
                Debug.LogError("❌ Failed to fetch admin name or admin profile not found.");
            }
        });
    }


    public void CloseDetails()
    {
        detailsSection.SetActive(false);
        guardDetailsText.text = "";
        selectedGuardId = "";
        verifyToggle.gameObject.SetActive(false);
        denyToggle.gameObject.SetActive(false);
    }

    public void CloseMainPanel()
    {
        mainPanel.SetActive(false);
        CloseDetails();
    }
    // 📌 Save Client Details as CSV + PDF
    public void SaveGaurdDetailsToFile()
    {
        if (guardDetailsText == null)
        {
            Debug.LogWarning("⚠️ guardDetailsText not assigned!");
            return;
        }

        // ✅ Ask user where to save
        string defaultName = "GuardDetails";
        string path = StandaloneFileBrowser.SaveFilePanel("Save Guard Report", "", defaultName, "csv");

        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("❌ Save cancelled");
            return;
        }

        // Ensure base name (without extension)
        string basePath = Path.ChangeExtension(path, null);

        string csvPath = basePath + ".csv";
        string pdfPath = basePath + ".pdf";

        Debug.Log($"💾 Saving CSV data to: {csvPath}");
        Debug.Log($"💾 Saving PDF data to: {pdfPath}");

        // ---------------- CSV SAVE ----------------
        using (StreamWriter writer = new StreamWriter(csvPath, false))
        {
            writer.WriteLine("Field,Value");

            Dictionary<string, string> details = ParseClientDetails(guardDetailsText.text);

            foreach (var kv in details)
                writer.WriteLine($"{kv.Key},{kv.Value}");
        }
        Debug.Log("✅ CSV Save Completed!");

        // ---------------- PDF SAVE ----------------
        Document doc = new Document(PageSize.A4);
        PdfWriter.GetInstance(doc, new FileStream(pdfPath, FileMode.Create));
        doc.Open();

        doc.Add(new Paragraph("📊 Guard Details Report"));
        doc.Add(new Paragraph($"Date Exported: {DateTime.Now:yyyy-MM-dd HH:mm}\n\n"));

        PdfPTable table = new PdfPTable(2);
        table.WidthPercentage = 100;

        string[] headers = { "Field", "Value" };
        foreach (string header in headers)
        {
            PdfPCell cell = new PdfPCell(new Phrase(header));
            cell.BackgroundColor = BaseColor.LIGHT_GRAY;
            table.AddCell(cell);
        }

        Dictionary<string, string> pdfDetails = ParseClientDetails(guardDetailsText.text);
        foreach (var kv in pdfDetails)
        {
            table.AddCell(kv.Key);
            table.AddCell(kv.Value);
        }

        doc.Add(table);
        doc.Close();

        Debug.Log("✅ PDF Save Completed!");
    }

    // 🔹 Parse key/value pairs from formatted TMP text
    private Dictionary<string, string> ParseClientDetails(string rawText)
    {
        var result = new Dictionary<string, string>();
        var lines = rawText.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);

        string section = null;       // e.g. Addresses, Employment, SIA Licenses, Vehicle
        string subsection = null;    // e.g. address1, employment1, License 1
        string pendingKey = null;

        foreach (var ln in lines)
        {
            var clean = CleanText(ln).Trim();
            if (string.IsNullOrEmpty(clean)) continue;

            // ====== Major section headers ======
            if (clean.StartsWith("🏠")) { section = "Addresses"; subsection = null; continue; }
            if (clean.StartsWith("📌")) { section = "Employment"; subsection = null; continue; }
            if (clean.StartsWith("📜")) { section = "SIA Licenses"; subsection = null; continue; }
            if (Regex.IsMatch(clean, @"^🔹\s*vehicle\s*:$", RegexOptions.IgnoreCase))
            { section = "Vehicle"; subsection = null; continue; }

            // ====== Subsections ======
            if (section == "Addresses" && clean.StartsWith("🔹") && clean.EndsWith(":"))
            { subsection = RemoveMarkers(clean); continue; }

            if (section == "Employment" && clean.StartsWith("•") && clean.EndsWith(":"))
            { subsection = RemoveMarkers(clean); continue; }

            if (section == "SIA Licenses" && clean.StartsWith("🔹") && clean.EndsWith(":"))
            { subsection = RemoveMarkers(clean); continue; }

            // ====== Flat fields (top-level profile fields) ======
            if (clean.StartsWith("•"))
            {
                var label = RemoveMarkers(clean).TrimEnd(':');

                // If we are still inside Employment AND the line is like "• employment1:" → treat as subsection
                if (section == "Employment" && label.StartsWith("employment", StringComparison.OrdinalIgnoreCase))
                {
                    subsection = label;
                    continue;
                }

                // Otherwise → treat as top-level (profile field)
                section = null;
                subsection = null;
                pendingKey = label;
                continue;
            }


            // ====== Normal key lines ======
            if (clean.EndsWith(":"))
            {
                var label = RemoveMarkers(clean);

                if (section != null && subsection != null)
                    pendingKey = $"{section} → {subsection} → {label}";
                else if (section != null)
                    pendingKey = $"{section} → {label}";
                else
                    pendingKey = label;

                continue;
            }

            // ====== Value for last key ======
            if (pendingKey != null)
            {
                result[pendingKey] = clean;
                pendingKey = null;
            }
        }

        return result;
    }

    // 🔹 Remove bullets/emojis and trailing colon; collapse spaces
    private string RemoveMarkers(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        var s = input.Trim();
        s = Regex.Replace(s, @"^[^\p{L}\p{N}]+", ""); // drop bullets/emojis
        s = s.Trim().TrimEnd(':');
        return Regex.Replace(s, @"\s+", " ");
    }

    private string CleanText(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        return Regex.Replace(input, "<.*?>", string.Empty);
    }


    // 🔹 Safe CSV
    private string CsvEscape(string s)
    {
        if (s == null) return "";
        s = s.Replace("\"", "\"\"");
        return (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) ? $"\"{s}\"" : s;
    }
    public void SaveSubcontractor()
    {
        string originalName = subcontractorInputField.text.Trim();
        string normalizedName = originalName.ToLower(); // ✅ normalize

        if (string.IsNullOrEmpty(originalName))
        {
            debugText.text = "⚠️ Please enter a subcontractor name.";
            return;
        }

        // Check if this subcontractor (case-insensitive) already exists
        dbRef.Child("subcontractors").Child(normalizedName).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                debugText.text = "❌ Error checking name.";
            }
            else if (task.Result.Exists)
            {
                debugText.text = $"'{originalName}' already exists.";
            }
            else
            {
                // Save original name for display, but use lowercase key
                SubcontractorData data = new SubcontractorData
                {
                    subcontractorId = originalName, // store as entered
                    createdAt = System.DateTime.UtcNow.ToString("s")
                };

                string json = JsonUtility.ToJson(data);

                // Save using lowercase key
                dbRef.Child("subcontractors").Child(normalizedName).SetRawJsonValueAsync(json).ContinueWithOnMainThread(saveTask =>
                {
                    if (saveTask.IsCompleted)
                    {
                        debugText.text = $"✅ Subcontractor '{originalName}' saved!";
                        subcontractorInputField.text = ""; // clear field

                        // ✅ Refresh dropdown after successful save
                        FillDropdownFromFirebase();
                    }
                    else
                    {
                        debugText.text = "❌ Failed to save subcontractor.";
                    }
                });
            }
        });
    }
    public void FillDropdownFromFirebase()
    {
        Debug.Log(selectedGuardId);
        subcontractorPanel.SetActive(true);
        dbRef.Child("subcontractors").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                debugText.text = "❌ Error fetching subcontractors.";
                return;
            }

            if (!task.Result.Exists)
            {
                debugText.text = "⚠️ No subcontractors found.";
                subcontractorDropdown.ClearOptions();
                return;
            }

            List<string> options = new List<string>();
            options.Add("Select..."); // default first option

            foreach (var child in task.Result.Children)
            {
                // Each child key is lowercase, we saved original casing in data
                if (child.Child("subcontractorId").Exists)
                {
                    string displayName = child.Child("subcontractorId").Value.ToString();
                    options.Add(displayName);
                }
            }

            // Clear and add new options
            subcontractorDropdown.ClearOptions();
            subcontractorDropdown.AddOptions(options);

            debugText.text = $"✅ Loaded {options.Count - 1} subcontractors.";
        });
    }
    public void ClosePanel()
    {
        // Reset fields
        subcontractorInputField.text = "";
        debugText.text = "";
        subcontractorDropdown.ClearOptions();
        subcontractorDropdown.AddOptions(new List<string> { "Select..." });
        // Hide panel
        subcontractorPanel.SetActive(false);
    }
    public void ConfirmSelection()
    {
        int index = subcontractorDropdown.value;

        // Ensure user picked a real subcontractor (not "Select...")
        if (index == 0)
        {
            debugText.text = "⚠️ Please select a subcontractor first.";
            return;
        }

        // Get selected subcontractor name (original casing from dropdown)
        string selectedName = subcontractorDropdown.options[index].text;
        string normalizedName = selectedName.ToLower();

        if (string.IsNullOrEmpty(selectedGuardId))
        {
            debugText.text = "⚠️ No guard selected. Please set selectedGuardId first.";
            return;
        }

        // First: check if this guard is already assigned under another subcontractor
        dbRef.Child("subcontractors").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                debugText.text = "❌ Error fetching subcontractors.";
                return;
            }

            string previousSubcontractor = null;

            if (task.Result.Exists)
            {
                foreach (var child in task.Result.Children)
                {
                    if (child.Child("guards").Exists)
                    {
                        foreach (var guardNode in child.Child("guards").Children)
                        {
                            if (guardNode.Value != null && guardNode.Value.ToString() == selectedGuardId)
                            {
                                previousSubcontractor = child.Key;
                                break;
                            }
                        }
                    }
                    if (previousSubcontractor != null) break;
                }
            }

            // If found, remove from old subcontractor
            if (!string.IsNullOrEmpty(previousSubcontractor) && previousSubcontractor != normalizedName)
            {
                dbRef.Child("subcontractors").Child(previousSubcontractor).Child("guards")
                    .OrderByValue().EqualTo(selectedGuardId).GetValueAsync()
                    .ContinueWithOnMainThread(removeTask =>
                    {
                        if (removeTask.IsCompleted && removeTask.Result.Exists)
                        {
                            foreach (var match in removeTask.Result.Children)
                            {
                                dbRef.Child("subcontractors").Child(previousSubcontractor)
                                    .Child("guards").Child(match.Key).RemoveValueAsync();
                            }
                        }
                    });
            }

            // Add to new subcontractor under a "guards" list
            string newKey = dbRef.Child("subcontractors").Child(normalizedName).Child("guards").Push().Key;
            dbRef.Child("subcontractors").Child(normalizedName).Child("guards").Child(newKey)
                .SetValueAsync(selectedGuardId)
                .ContinueWithOnMainThread(saveTask =>
                {
                    if (saveTask.IsCompleted)
                    {
                        debugText.text = $"✅ Guard '{selectedGuardId}' assigned to subcontractor '{selectedName}'.";
                    }
                    else
                    {
                        debugText.text = "❌ Failed to assign guard to subcontractor.";
                    }
                });
        });
    }

    public void ShowGuardBasicProfile()
    {
        if (string.IsNullOrEmpty(selectedGuardId))
        {
            Debug.LogWarning("⚠️ No guard selected.");
            return;
        }

        dbRef.Child("guardusers").Child(selectedGuardId).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || !task.Result.Exists)
            {
                Debug.LogError("❌ Failed to fetch guard profile.");
                return;
            }

            Dictionary<string, object> guardData = task.Result.Value as Dictionary<string, object>;

            // ✅ Fill texts individually (safe with null checks)
            nameText.text = guardData.ContainsKey("name") ? guardData["name"].ToString() : "";
            genderText.text = guardData.ContainsKey("gender") ? guardData["gender"].ToString() : "";
            dobText.text = guardData.ContainsKey("dob") ? guardData["dob"].ToString() : "";
            contactNumberText.text = guardData.ContainsKey("contactNumber") ? guardData["contactNumber"].ToString() : "";
            alternativeContactText.text = guardData.ContainsKey("alternativeContact") ? guardData["alternativeContact"].ToString() : "";
            cityText.text = guardData.ContainsKey("city") ? guardData["city"].ToString() : "";
            postCodeText.text = guardData.ContainsKey("postCode") ? guardData["postCode"].ToString() : "";
            nationalityText.text = guardData.ContainsKey("nationality") ? guardData["nationality"].ToString() : "";
            otherEmploymentText.text = guardData.ContainsKey("otherEmployment") ? guardData["otherEmployment"].ToString() : "";
            leisureText.text = guardData.ContainsKey("leisure") ? guardData["leisure"].ToString() : "";
            criminalRecordText.text = guardData.ContainsKey("criminalRecord") ? guardData["criminalRecord"].ToString() : "";
            bankruptcyText.text = guardData.ContainsKey("bankruptcy") ? guardData["bankruptcy"].ToString() : "";
            unavailableShiftsText.text = guardData.ContainsKey("unavailableShifts") ? guardData["unavailableShifts"].ToString() : "";
            holidayCommitmentsText.text = guardData.ContainsKey("holidayCommitments") ? guardData["holidayCommitments"].ToString() : "";
            k9CertificateText.text = guardData.ContainsKey("k9Certificate") ? guardData["k9Certificate"].ToString() : "";

            // ✅ New fields
            addressText.text = guardData.ContainsKey("address") ? guardData["address"].ToString() : "";
            nextOfKinText.text = guardData.ContainsKey("nextOfKin") ? guardData["nextOfKin"].ToString() : "";
            nextOfKinContactText.text = guardData.ContainsKey("nextOfKinContact") ? guardData["nextOfKinContact"].ToString() : "";
            relationshipText.text = guardData.ContainsKey("relationship") ? guardData["relationship"].ToString() : "";

            // ✅ Handle Passport Section
            if (guardData.ContainsKey("needPassport") && guardData["needPassport"] is Dictionary<string, object> passportDict)
            {
                string passportValue = passportDict.ContainsKey("value") ? passportDict["value"].ToString() : "no";
                needPassportText.text = passportValue;
                Debug.Log($"🛂 Passport Node Found | Value = {passportValue}");

                if (passportValue.ToLower() == "no")
                {
                    needPassportData.SetActive(false);
                    Debug.Log("❌ Passport not required. Hiding passport data object.");
                }
                else
                {
                    needPassportData.SetActive(true);
                    Debug.Log("✅ Passport required. Showing passport data object.");

                    passportNumberText.text = passportDict.ContainsKey("passportNumber") ? passportDict["passportNumber"].ToString() : "N/A";
                    passportExpiryText.text = passportDict.ContainsKey("passportExpiry") ? passportDict["passportExpiry"].ToString() : "N/A";

                    Debug.Log($"📌 Passport Number: {passportNumberText.text}, Expiry: {passportExpiryText.text}");

                    string passportImageUrl = passportDict.ContainsKey("passportImage") ? passportDict["passportImage"].ToString() : "";

                    viewPassportButton.onClick.RemoveAllListeners();
                    if (!string.IsNullOrEmpty(passportImageUrl))
                    {
                        viewPassportButton.interactable = true;
                        Debug.Log($"🖼 Passport Image URL found: {passportImageUrl}");
                        viewPassportButton.onClick.AddListener(() =>
                        {
                            Debug.Log("🖼 View Passport button clicked. Opening panel...");
                            ImagePanel.SetActive(true);
                            StartCoroutine(LoadImageFromUrl(passportImageUrl));
                        });
                    }
                    else
                    {
                        viewPassportButton.interactable = false;
                        Debug.Log("⚠️ No passport image URL found.");
                    }
                }
            }
            else
            {
                Debug.LogWarning("⚠️ No 'needPassport' node found in guardData!");
            }

            // ✅ Handle K9 Certificate Section (auto detect yes/no + dictionary URLs)
            if (guardData.ContainsKey("k9Certificate"))
            {
                string k9CertValue = "no";

                if (guardData["k9Certificate"] is Dictionary<string, object> k9Dict)
                {
                    Debug.Log("🐶 K9 Certificate node is a DICTIONARY");

                    // If dictionary has at least 1 URL → treat as YES
                    if (k9Dict.Count > 0)
                    {
                        k9CertValue = "yes";
                        k9Object.SetActive(true);
                        k9sOpject.SetActive(true);
                        Debug.Log("✅ K9 Certificate = YES. Showing K9 objects.");

                        // ✅ Extract URLs safely
                        string k9DogPicUrl = k9Dict.ContainsKey("K9DogPic") ? k9Dict["K9DogPic"].ToString() : "";
                        string cagePicUrl = k9Dict.ContainsKey("CagePic") ? k9Dict["CagePic"].ToString() : "";
                        string nasduUrl = k9Dict.ContainsKey("nasduCertificate") ? k9Dict["nasduCertificate"].ToString() : "";
                        string highfieldUrl = k9Dict.ContainsKey("highfieldCertificate") ? k9Dict["highfieldCertificate"].ToString() : "";
                        string teamUrl = k9Dict.ContainsKey("teamCertificate") ? k9Dict["teamCertificate"].ToString() : "";

                        Debug.Log($"📸 K9 Image URLs -> DogPic: {k9DogPicUrl}, CagePic: {cagePicUrl}, NASDU: {nasduUrl}, Highfield: {highfieldUrl}, Team: {teamUrl}");

                        // ✅ Assign buttons only if URLs exist
                        SetupImageButton(k9DogPicButton, k9DogPicUrl);
                        SetupImageButton(cagePicButton, cagePicUrl);
                        SetupImageButton(nasduCertificateButton, nasduUrl);
                        SetupImageButton(highfieldCertificateButton, highfieldUrl);
                        SetupImageButton(teamCertificateButton, teamUrl);
                    }
                    else
                    {
                        k9CertValue = "no";
                        k9Object.SetActive(false);
                        k9sOpject.SetActive(false);
                        Debug.Log("❌ K9 Certificate = NO (empty dictionary). Hiding K9 objects.");
                    }
                }
                else
                {
                    // If it's just "yes"/"no" string
                    k9CertValue = guardData["k9Certificate"]?.ToString() ?? "no";
                    Debug.Log("🐶 K9 Certificate node is a STRING");

                    if (k9CertValue.ToLower() == "yes")
                    {
                        k9Object.SetActive(true);
                        k9sOpject.SetActive(true);
                        Debug.Log("✅ K9 Certificate = YES. (string mode)");
                    }
                    else
                    {
                        k9Object.SetActive(false);
                        k9sOpject.SetActive(false);
                        Debug.Log("❌ K9 Certificate = NO. (string mode)");
                    }
                }

                k9CertificateText.text = k9CertValue;
            }
            else
            {
                k9CertificateText.text = "No";
                k9Object.SetActive(false);
                k9sOpject.SetActive(false);
                Debug.Log("⚠️ No K9 Certificate node found. Defaulted to NO.");
            }
            // ✅ Handle Visa Section
            if (guardData.ContainsKey("needVisa") && guardData["needVisa"] is Dictionary<string, object> visaDict)
            {
                string visaValue = visaDict.ContainsKey("value") ? visaDict["value"].ToString() : "no";
                needVisaText.text = visaValue; // a TextMeshProUGUI you declare for yes/no
                Debug.Log($"🛂 Visa Node Found | Value = {visaValue}");

                if (visaValue.ToLower() == "no")
                {
                    needVisaData.SetActive(false); // parent panel for visa data
                    needVisaData2.SetActive(false); // parent panel for visa data
                    Debug.Log("❌ Visa not required. Hiding visa data object.");
                }
                else
                {
                    needVisaData.SetActive(true);
                    needVisaData2.SetActive(true);
                    Debug.Log("✅ Visa required. Showing visa data object.");

                    // ✅ Populate fields
                    visaTypeText.text = visaDict.ContainsKey("visaType") ? visaDict["visaType"].ToString() : "N/A";
                    visaStartText.text = visaDict.ContainsKey("visaStart") ? visaDict["visaStart"].ToString() : "N/A";
                    visaEndText.text = visaDict.ContainsKey("visaEnd") ? visaDict["visaEnd"].ToString() : "N/A";

                    Debug.Log($"📌 Visa Type: {visaTypeText.text}, Start: {visaStartText.text}, End: {visaEndText.text}");

                    string visaImageUrl = visaDict.ContainsKey("visaImage") ? visaDict["visaImage"].ToString() : "";

                    // ✅ Hook image button
                    viewVisaButton.onClick.RemoveAllListeners();
                    if (!string.IsNullOrEmpty(visaImageUrl))
                    {
                        viewVisaButton.interactable = true;
                        Debug.Log($"🖼 Visa Image URL found: {visaImageUrl}");
                        viewVisaButton.onClick.AddListener(() =>
                        {
                            Debug.Log("🖼 View Visa button clicked. Opening panel...");
                            ImagePanel.SetActive(true);
                            StartCoroutine(LoadImageFromUrl(visaImageUrl)); // reuse passport loader
                        });
                    }
                    else
                    {
                        viewVisaButton.interactable = false;
                        Debug.Log("⚠️ No visa image URL found.");
                    }
                }
            }
            else
            {
                Debug.LogWarning("⚠️ No 'needVisa' node found in guardData!");
            }

            // ✅ Handle Vehicle Section
            if (guardData.ContainsKey("vehicle") && guardData["vehicle"] is Dictionary<string, object> vehicleDict)
            {
                string hasCar = vehicleDict.ContainsKey("DoYouHaveCar") ? vehicleDict["DoYouHaveCar"].ToString() : "no";
                doYouHaveCarText.text = hasCar; // TMP text for yes/no
                Debug.Log($"🚗 Vehicle Node Found | DoYouHaveCar = {hasCar}");

                if (hasCar.ToLower() == "no")
                {
                    vehicleData.SetActive(false); // parent panel for vehicle data
                    Debug.Log("❌ No vehicle. Hiding vehicle data object.");
                }
                else
                {
                    vehicleData.SetActive(true);
                    Debug.Log("✅ Vehicle available. Showing vehicle data object.");

                    // ✅ Populate Vehicle Type
                    vehicleTypeText.text = vehicleDict.ContainsKey("VehicleType") ? vehicleDict["VehicleType"].ToString() : "N/A";
                    Debug.Log($"📌 Vehicle Type: {vehicleTypeText.text}");

                    // ✅ Car Image
                    string carImageUrl = vehicleDict.ContainsKey("CarImageLink") ? vehicleDict["CarImageLink"].ToString() : "";

                    viewCarButton.onClick.RemoveAllListeners();
                    if (!string.IsNullOrEmpty(carImageUrl))
                    {
                        viewCarButton.interactable = true;
                        Debug.Log($"🖼 Car Image URL found: {carImageUrl}");
                        viewCarButton.onClick.AddListener(() =>
                        {
                            Debug.Log("🖼 View Car button clicked. Opening panel...");
                            ImagePanel.SetActive(true);
                            StartCoroutine(LoadImageFromUrl(carImageUrl)); // shared loader
                        });
                    }
                    else
                    {
                        viewCarButton.interactable = false;
                        Debug.Log("⚠️ No car image URL found.");
                    }
                }
            }
            else
            {
                Debug.LogWarning("⚠️ No 'vehicle' node found in guardData!");
            }

            // ✅ Handle Addresses Section
            if (guardData.ContainsKey("Addresses") && guardData["Addresses"] is Dictionary<string, object> addressesDict)
            {
                Debug.Log("🏠 Addresses node found. Populating address list...");

                // Clear old addresses
                foreach (Transform child in addressContainer)
                    Destroy(child.gameObject);

                foreach (var entry in addressesDict)
                {
                    if (entry.Value is Dictionary<string, object> addrDict)
                    {
                        string location = addrDict.ContainsKey("location") ? addrDict["location"].ToString() : "N/A";
                        string currentAddress = addrDict.ContainsKey("currentAddress") ? addrDict["currentAddress"].ToString() : "N/A";
                        string city = addrDict.ContainsKey("city") ? addrDict["city"].ToString() : "N/A";
                        string postCode = addrDict.ContainsKey("postCode") ? addrDict["postCode"].ToString() : "N/A";
                        string fromMonth = addrDict.ContainsKey("fromMonth") ? addrDict["fromMonth"].ToString() : "N/A";
                        string fromYear = addrDict.ContainsKey("fromYear") ? addrDict["fromYear"].ToString() : "N/A";

                        // Instantiate prefab
                        GameObject newAddress = Instantiate(addressPrefab, addressContainer);

                        // Assign values
                        FindTMP(newAddress.transform, "Addresstitle").text = location;
                        FindTMP(newAddress.transform, "CurrentAddresstitle").text = currentAddress;
                        FindTMP(newAddress.transform, "Citytitle").text = city;
                        FindTMP(newAddress.transform, "PostCodetitle").text = postCode;
                        FindTMP(newAddress.transform, "FromMonthtitle").text = fromMonth;
                        FindTMP(newAddress.transform, "FromYeartitle").text = fromYear;
                        Debug.Log($"📌 Address Added: {location}, {currentAddress}, {city}, {postCode}, {fromMonth} {fromYear}");
                    }
                }
            }
            else
            {
                Debug.Log("⚠️ No Addresses node found in guardData!");
            }

            // ✅ Handle Payment Details Section
            if (guardData.ContainsKey("paymentDetails") && guardData["paymentDetails"] is Dictionary<string, object> paymentDict)
            {
                string bankAccountName = paymentDict.ContainsKey("bankAccountName") ? paymentDict["bankAccountName"].ToString() : "N/A";
                string bankAccountNumber = paymentDict.ContainsKey("bankAccountNumber") ? paymentDict["bankAccountNumber"].ToString() : "N/A";
                string bankName = paymentDict.ContainsKey("bankName") ? paymentDict["bankName"].ToString() : "N/A";
                string bankSortCode = paymentDict.ContainsKey("bankSortCode") ? paymentDict["bankSortCode"].ToString() : "N/A";
                string otherInformation = paymentDict.ContainsKey("otherInformation") ? paymentDict["otherInformation"].ToString() : "N/A";

                // Assign to UI (public TMP_Text fields you declare in Inspector)
                bankAccountNameText.text = bankAccountName;
                bankAccountNumberText.text = bankAccountNumber;
                bankNameText.text = bankName;
                bankSortCodeText.text = bankSortCode;
                otherInformationText.text = otherInformation;

                Debug.Log($"💳 Payment Details -> Name: {bankAccountName}, Number: {bankAccountNumber}, Bank: {bankName}, Sort: {bankSortCode}, Other: {otherInformation}");
            }
            else
            {
                Debug.LogWarning("⚠️ No 'paymentDetails' node found in guardData!");
            }

            // ✅ Handle Employment Section
            if (guardData.ContainsKey("Employment") && guardData["Employment"] is Dictionary<string, object> employmentDict)
            {
                Debug.Log("💼 Employment node found. Populating employment list...");

                // Clear old entries
                foreach (Transform child in employmentContainer)
                    Destroy(child.gameObject);

                foreach (var entry in employmentDict)
                {
                    Debug.Log($"🔎 Processing Employment Entry: {entry.Key}");

                    if (entry.Value is Dictionary<string, object> empDict)
                    {
                        // Extract values
                        string jobTitle = empDict.ContainsKey("jobTitle") ? empDict["jobTitle"].ToString() : "N/A";
                        string jobDescription = empDict.ContainsKey("jobDescription") ? empDict["jobDescription"].ToString() : "N/A";
                        string contactEmail = empDict.ContainsKey("contactEmail") ? empDict["contactEmail"].ToString() : "N/A";
                        string phoneNumber = empDict.ContainsKey("phoneNumber") ? empDict["phoneNumber"].ToString() : "N/A";
                        string address = empDict.ContainsKey("address") ? empDict["address"].ToString() : "N/A";
                        string reasonForLeaving = empDict.ContainsKey("reasonForLeaving") ? empDict["reasonForLeaving"].ToString() : "N/A";
                        string contactName = empDict.ContainsKey("contactName") ? empDict["contactName"].ToString() : "N/A";
                        string contactNumber = empDict.ContainsKey("contactNumber") ? empDict["contactNumber"].ToString() : "N/A";
                        string fromMonth = empDict.ContainsKey("fromMonth") ? empDict["fromMonth"].ToString() : "N/A";
                        string fromYear = empDict.ContainsKey("fromYear") ? empDict["fromYear"].ToString() : "N/A";

                        Debug.Log($"📄 Employment Data -> " +
                                  $"JobTitle={jobTitle}, JobDesc={jobDescription}, " +
                                  $"Email={contactEmail}, Phone={phoneNumber}, " +
                                  $"Address={address}, Reason={reasonForLeaving}, " +
                                  $"ContactName={contactName}, ContactNumber={contactNumber}, " +
                                  $"From={fromMonth} {fromYear}");

                        // Instantiate prefab
                        GameObject newEmployment = Instantiate(employmentPrefab, employmentContainer);
                        Debug.Log($"✅ Employment prefab instantiated: {newEmployment.name}");

                        // Assign values via helper
                        SetTMP(newEmployment.transform, "JobTitle", jobTitle);
                        SetTMP(newEmployment.transform, "JobDescriptiontitle", jobDescription);
                        SetTMP(newEmployment.transform, "ContactEmailtitle", contactEmail);
                        SetTMP(newEmployment.transform, "PhoneNumbertitle", phoneNumber);
                        SetTMP(newEmployment.transform, "Addresstitle", address);
                        SetTMP(newEmployment.transform, "ReasonforLeavingtitle", reasonForLeaving);
                        SetTMP(newEmployment.transform, "ContactNametitle", contactName);
                        SetTMP(newEmployment.transform, "ContactNumbertitle", contactNumber);
                        SetTMP(newEmployment.transform, "FromMonthtitle", fromMonth);
                        SetTMP(newEmployment.transform, "FromYeartitle", fromYear);

                        Debug.Log($"💼 Employment Added Successfully: {jobTitle}");
                    }
                    else
                    {
                        Debug.LogWarning($"⚠️ Employment entry '{entry.Key}' is not a dictionary!");
                    }
                }
            }
            else
            {
                Debug.Log("⚠️ No Employment node found in guardData!");
            }

            // ✅ Handle SIA Licenses Section
            if (guardData.ContainsKey("siaLicenses"))
            {
                object siaRaw = guardData["siaLicenses"];

                // Clear old licenses in UI
                foreach (Transform child in licenseParent)
                    Destroy(child.gameObject);

                List<Dictionary<string, object>> siaLicenses = new List<Dictionary<string, object>>();

                // 🔹 Case 1: Stored as List<object>
                if (siaRaw is List<object> siaList)
                {
                    foreach (var entry in siaList)
                    {
                        if (entry is Dictionary<string, object> dict)
                            siaLicenses.Add(dict);
                    }
                }
                // 🔹 Case 2: Stored as Dictionary<string, object> with numeric keys
                else if (siaRaw is Dictionary<string, object> siaDict)
                {
                    foreach (var kvp in siaDict)
                    {
                        if (kvp.Value is Dictionary<string, object> dict)
                            siaLicenses.Add(dict);
                    }
                }

                Debug.Log($"🛂 SIA Licenses Node Found | Count = {siaLicenses.Count}");

                foreach (var licDict in siaLicenses)
                {
                    string number = licDict.ContainsKey("number") ? licDict["number"].ToString() : "N/A";
                    string expiry = licDict.ContainsKey("expiry") ? licDict["expiry"].ToString() : "N/A";
                    string type = licDict.ContainsKey("type") ? licDict["type"].ToString() : "N/A";
                    string licLink = licDict.ContainsKey("liclink") ? licDict["liclink"].ToString() : "";

                    // Instantiate prefab
                    GameObject newLicense = Instantiate(licensePrefab, licenseParent);

                    // Assign text fields safely
                    TextMeshProUGUI numberTMP = FindTMP(newLicense.transform, "LicenseNumbertitle");
                    TextMeshProUGUI expiryTMP = FindTMP(newLicense.transform, "ExpiryDatetitle");
                    TextMeshProUGUI typeTMP = FindTMP(newLicense.transform, "Licensetypetitle");

                    if (numberTMP) numberTMP.text = number;
                    if (expiryTMP) expiryTMP.text = expiry;
                    if (typeTMP) typeTMP.text = type;

                    // Button setup
                    Button viewButton = FindButton(newLicense.transform, "ViewLicense");
                    if (viewButton != null)
                    {
                        viewButton.onClick.RemoveAllListeners();
                        if (!string.IsNullOrEmpty(licLink))
                        {
                            viewButton.interactable = true;
                            viewButton.onClick.AddListener(() =>
                            {
                                Debug.Log($"🖼 Viewing License: {licLink}");
                                ImagePanel.SetActive(true);
                                StartCoroutine(LoadImageFromUrl(licLink));
                            });
                        }
                        else
                        {
                            viewButton.interactable = false;
                            Debug.LogWarning("⚠️ No license image link found for this license.");
                        }
                    }
                }
            }
            else
            {
                Debug.LogWarning("⚠️ No 'siaLicenses' node found in guardData!");
            }
            // ✅ Handle Profile Picture
            if (guardData.ContainsKey("profilepic"))
            {
                string profileUrl = guardData["profilepic"]?.ToString();
                Debug.Log($"🖼 Profile Picture Found: {profileUrl}");

                if (!string.IsNullOrEmpty(profileUrl))
                {
                    // Load profile image into small RawImage
                    StartCoroutine(LoadProfileImage(profileUrl));

                    // Setup click to open full panel
                    SetupImageButton(profilePicButton, profileUrl);
                }
                else
                {
                    Debug.LogWarning("⚠️ Profile picture URL is empty!");
                    profilePicButton.interactable = false;
                }
            }
            else
            {
                Debug.LogWarning("⚠️ No profilepic node found in guardData!");
            }


            Debug.Log($"✅ Guard profile fully loaded for {selectedGuardId}");

        });
    }
    // 🔹 Load into small profile image
    private IEnumerator LoadProfileImage(string url)
    {
        using (UnityEngine.Networking.UnityWebRequest www = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                Debug.LogError("❌ Failed to load profile image: " + www.error);
            }
            else
            {
                Texture2D tex = ((UnityEngine.Networking.DownloadHandlerTexture)www.downloadHandler).texture;
                profilePicImage.texture = tex; // small thumbnail
            }
        }
    }
    private TextMeshProUGUI FindTMP(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name)
                return child.GetComponent<TextMeshProUGUI>();
        }
        return null;
    }

    // 🔎 Helper to find Button by name
    private Button FindButton(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name)
                return child.GetComponent<Button>();
        }
        return null;
    }
    // 🔧 Helper with extra logging
    private void SetTMP(Transform parent, string childName, string value)
    {
        TextMeshProUGUI tmp = null;
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName)
            {
                tmp = child.GetComponent<TextMeshProUGUI>();
                break;
            }
        }

        if (tmp != null)
        {
            tmp.text = value;
            Debug.Log($"✅ Set {childName} = {value}");
        }
        else
        {
            Debug.LogWarning($"❌ Could not find TMP child '{childName}' in prefab {parent.name}");
        }
    }


    private void SetupImageButton(Button btn, string url)
    {
        btn.onClick.RemoveAllListeners();
        if (!string.IsNullOrEmpty(url))
        {
            btn.interactable = true;
            btn.onClick.AddListener(() =>
            {
                ImagePanel.SetActive(true);
                StartCoroutine(LoadImageFromUrl(url));
            });
        }
        else
        {
            btn.interactable = false;
        }
    }

    private IEnumerator LoadImageFromUrl(string url)
    {
        using (UnityEngine.Networking.UnityWebRequest www = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                Debug.LogError("❌ Failed to load image: " + www.error);
            }
            else
            {
                Texture2D tex = ((UnityEngine.Networking.DownloadHandlerTexture)www.downloadHandler).texture;
                LoadImage.texture = tex;
            }
        }
    }
    public TMP_Text SpeakingdebugText;
    public TMP_Text SpeakingText;    
    public Button playButton;
    private bool isPlaying = false;
    private bool isAudioReady = false;
    public TMP_Text ListeningText;
    public TMP_Text ReadingText;
    public TMP_Text WritingText;
    public TMP_Text WritingAnswerText;

    [Header("Audio")]
    public AudioSource audioSource;
    public void EnglishTest()
    {
        playButton.onClick.RemoveAllListeners();
        playButton.onClick.AddListener(OnPlayOrStopPressed);

        if (string.IsNullOrEmpty(selectedGuardId))
        {
            Log("❌ selectedGuardId is empty!");
            return;
        }

        StopAudio();
        audioSource.clip = null;
        isAudioReady = false;
        isPlaying = false;
        playButton.GetComponentInChildren<TMP_Text>().text = "Wait...";
        SpeakingdebugText.text = "";

        StartCoroutine(FetchEnglishTestData(selectedGuardId));
    }

    private IEnumerator FetchEnglishTestData(string guardId)
    {
        Log($"🔍 Fetching EnglishTestResult for Guard: {guardId}");

        var dataTask = dbRef.Child("EnglishTestResult").Child(guardId).GetValueAsync();
        yield return new WaitUntil(() => dataTask.IsCompleted);

        if (dataTask.Exception != null)
        {
            Log("❌ Firebase Error: " + dataTask.Exception.Message);
            yield break;
        }

        DataSnapshot resultSnapshot = dataTask.Result;
        if (!resultSnapshot.Exists)
        {
            Log("⚠️ No EnglishTestResult found for this guard.");
            yield break;
        }

        // ✅ Extract Data
        double listeningScore = 0;
        if (resultSnapshot.Child("listening").HasChild("score"))
            double.TryParse(resultSnapshot.Child("listening").Child("score").Value.ToString(), out listeningScore);

        // ✅ Reading total (sum all q#)
        double readingScore = 0;
        if (resultSnapshot.Child("reading").HasChildren)
        {
            foreach (DataSnapshot q in resultSnapshot.Child("reading").Children)
            {
                double val = 0;
                double.TryParse(q.Value?.ToString() ?? "0", out val);
                readingScore += val;
            }
        }

        // ✅ Writing answer
        string writingAnswer = "";
        if (resultSnapshot.Child("writing").HasChild("answer"))
            writingAnswer = resultSnapshot.Child("writing").Child("answer").Value.ToString();

        // ✅ Speaking video name (used for fetching audio)
        string videoName = "";
        if (resultSnapshot.Child("writing").HasChild("videoName"))
            videoName = resultSnapshot.Child("writing").Child("videoName").Value.ToString();

        Log($"🎯 Listening: {listeningScore}, Reading: {readingScore}, Writing Answer: {writingAnswer}, Video: {videoName}");

        // ✅ Update UI
        ListeningText.text = $"Score: {listeningScore}";
        ReadingText.text = $"Score: {readingScore}";
        WritingText.text = "Video " + videoName;
        WritingAnswerText.text = writingAnswer;

        // ✅ Audio file link (you can modify how this is built)
        //if (!string.IsNullOrEmpty(videoName))
        //{
        //    string audioUrl = $"https://firebasestorage.googleapis.com{UnityWebRequest.EscapeURL(videoName + ".wav")}?alt=media";
        //    Log($"🎵 Fetching audio from: {audioUrl}");
        //    yield return DownloadAndPrepareAudio(audioUrl);
        //}
        //else
        //{
        //    Log("⚠️ No videoName found for audio.");
        //}
    }


    private IEnumerator DownloadAndPrepareAudio(string audioUrl)
    {
        isAudioReady = false;
        playButton.interactable = false;
        playButton.GetComponentInChildren<TMP_Text>().text = "Wait...";

        if (audioSource.clip != null)
        {
            Destroy(audioSource.clip);
            audioSource.clip = null;
        }

        using (UnityWebRequest www = UnityWebRequestMultimedia.GetAudioClip(audioUrl, AudioType.WAV))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                Log("❌ Audio download failed: " + www.error);
                playButton.GetComponentInChildren<TMP_Text>().text = "Play";
                playButton.interactable = true;
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(www);
            audioSource.clip = clip;
            isAudioReady = true;
            Log($"✅ Audio ready: {clip.name} ({clip.length:F1}s)");
            playButton.GetComponentInChildren<TMP_Text>().text = "Play";
            playButton.interactable = true;
        }
    }

    private void OnPlayOrStopPressed()
    {
        if (!isAudioReady)
        {
            Log("📥 Fetching EnglishTest data...");
            playButton.GetComponentInChildren<TMP_Text>().text = "Wait...";
            StartCoroutine(FetchEnglishTestData(selectedGuardId));
            return;
        }

        if (!isPlaying)
            StartCoroutine(PlayAudio());
        else
            StopAudio();
    }

    private IEnumerator PlayAudio()
    {
        isPlaying = true;
        playButton.GetComponentInChildren<TMP_Text>().text = "Playing...";
        audioSource.Play();
        Log("▶️ Playing audio...");
        yield return new WaitWhile(() => audioSource.isPlaying);
        StopAudio();
    }

    private void StopAudio()
    {
        audioSource.Stop();
        isPlaying = false;
        playButton.GetComponentInChildren<TMP_Text>().text = "Play";
        Log("⏹️ Audio stopped.");
    }

    private void Log(string msg)
    {
        Debug.Log(msg);
        if (SpeakingdebugText != null)
            SpeakingdebugText.text += msg + "\n";
    }

}


[System.Serializable]
public class AdminInfo
{
    public string name;
    public string email;

    public AdminInfo(string name, string email)
    {
        this.name = name;
        this.email = email;
    }
}
[System.Serializable]
public class SubcontractorData
{
    public string subcontractorId;
    public string createdAt;
}

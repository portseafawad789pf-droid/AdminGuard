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
using static System.Windows.Forms.VisualStyles.VisualStyleElement.ListView;

public class ViewClientsProfile : MonoBehaviour
{
    [Header("UI References")]
    public GameObject mainPanel;
    public Transform clientListLayout;                
    public GameObject clientButtonPrefab;
    public TextMeshProUGUI clientDetailsText;
    public Toggle verificationToggle;
    public GameObject detailsSection;
    public Toggle banToggle;
    public TextMeshProUGUI lastModifiedByText;
    public TextMeshProUGUI VerifiedClients;


    private DatabaseReference dbRef;
    private string selectedClientId = "";

    [Header("Client Details Texts")]
    public TextMeshProUGUI companyNameText;
    public TextMeshProUGUI billingAddressText;
    public TextMeshProUGUI businessNatureText;
    public TextMeshProUGUI companyRegNoText;
    public TextMeshProUGUI vatNumberText;
    public TextMeshProUGUI telephoneText;
    public TextMeshProUGUI emailText;


    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        verificationToggle.onValueChanged.AddListener(OnVerificationToggleChanged);
        banToggle.onValueChanged.AddListener(OnBanToggleChanged);

        mainPanel.SetActive(false);
        detailsSection.SetActive(false);
    }


    public void ShowMainPanel()
    {
        mainPanel.SetActive(true);
        detailsSection.SetActive(false);
        ClearClientList();
    }

    // ✅ Clears current buttons in list
    private void ClearClientList()
    {
        foreach (Transform child in clientListLayout)
            Destroy(child.gameObject);
    }
    private void OnBanToggleChanged(bool isOn)
    {
        if (isOn && verificationToggle.isOn)
        {
            verificationToggle.onValueChanged.RemoveListener(OnVerificationToggleChanged);
            verificationToggle.isOn = false;
            verificationToggle.onValueChanged.AddListener(OnVerificationToggleChanged);
        }
        else if (!isOn && !verificationToggle.isOn)
        {
            verificationToggle.onValueChanged.RemoveListener(OnVerificationToggleChanged);
            verificationToggle.isOn = true;
            verificationToggle.onValueChanged.AddListener(OnVerificationToggleChanged);
        }

        if (string.IsNullOrEmpty(selectedClientId)) return;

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

                string debugMessage = $"🛠️ Admin '{adminName}' ({adminEmail}) is setting verification to {!isOn} for Client ID: {selectedClientId}";
                Debug.Log(debugMessage);

                if (lastModifiedByText != null)
                {
                    lastModifiedByText.text = $"Last modified by:Admin Name: ({adminName})  Admin Email: ({adminEmail})";
                }

                var updates = new Dictionary<string, object>
            {
                { "verification", !isOn },
                { "lastModifiedBy/name", adminName },
                { "lastModifiedBy/email", adminEmail }
            };

                dbRef.Child("clients").Child(selectedClientId).UpdateChildrenAsync(updates)
                    .ContinueWithOnMainThread(setTask =>
                    {
                        if (setTask.IsCompleted)
                            Debug.Log("✅ Verification and admin info updated.");
                        else
                            Debug.LogError("❌ Failed to update data: " + setTask.Exception);
                    });
            }
            else
            {
                Debug.LogError("❌ Failed to fetch admin name or profile.");
            }
        });
    }



    // ✅ Fetch and show only verified clients
    public void FetchVerifiedClients()
    {
        ShowMainPanel();

        dbRef.Child("clients").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                foreach (DataSnapshot snapshot in task.Result.Children)
                {
                    string clientId = snapshot.Key;
                    Dictionary<string, object> clientData = snapshot.Value as Dictionary<string, object>;

                    if (clientData.ContainsKey("verification") && clientData["verification"].ToString().ToLower() == "true")
                    {
                        AddClientButton(clientId, clientData);
                        VerifiedClients.gameObject.SetActive(false);
                    }
                    else
                    {
                        VerifiedClients.gameObject.SetActive(true);
                        VerifiedClients.text = "No Data to display";
                    }
                }
            }
            else
            {
                Debug.LogWarning("⚠️ Could not fetch verified clients.");
            }
        });
    }

    // ✅ Fetch and show only unverified clients
    public void FetchUnverifiedClients()
    {
        ShowMainPanel();

        dbRef.Child("clients").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                foreach (DataSnapshot snapshot in task.Result.Children)
                {
                    string clientId = snapshot.Key;
                    Dictionary<string, object> clientData = snapshot.Value as Dictionary<string, object>;

                    if (!clientData.ContainsKey("verification") || clientData["verification"].ToString().ToLower() != "true")
                    {
                        AddClientButton(clientId, clientData);
                        VerifiedClients.gameObject.SetActive(false);
                    }
                    else
                    {
                        VerifiedClients.gameObject.SetActive(true);
                        VerifiedClients.text = "No Data to display";
                    }
                }
            }
            else
            {
                Debug.LogWarning("⚠️ Could not fetch unverified clients.");
            }
        });
    }

    // ✅ Add button to shared container
    void AddClientButton(string clientId, Dictionary<string, object> clientData)
    {
        string displayName = clientData.ContainsKey("companyName") ? clientData["companyName"].ToString() : clientId;

        GameObject btnObj = Instantiate(clientButtonPrefab, clientListLayout);
        btnObj.GetComponentInChildren<TextMeshProUGUI>().text = displayName;

        btnObj.GetComponent<Button>().onClick.AddListener(() =>
        {
            ShowClientDetails(clientId, clientData);
        });
    }

    void ShowClientDetails(string clientId, Dictionary<string, object> clientData)
    {
        selectedClientId = clientId;
        clientDetailsText.text = ""; // Don’t show Client ID

        foreach (var field in clientData)
        {
            string keyLower = field.Key.ToLower();

            // ❌ Skip fields we don't want to show
            if (keyLower == "clientid" ||
                keyLower == "lastmodifiedby" ||
                keyLower == "role" ||
                keyLower == "verification")
                continue;

            clientDetailsText.text += $"<b><size=105%>• {FormatKey(field.Key)}:</size></b>\n";
            clientDetailsText.text += $"<color=#444>{field.Value}</color>\n\n";

            // ✅ Assign individual fields if present
            companyNameText.text = clientData.ContainsKey("companyName")
                ? clientData["companyName"].ToString()
                : "";

            billingAddressText.text = clientData.ContainsKey("billingAddress")
                ? clientData["billingAddress"].ToString()
                : "";

            businessNatureText.text = clientData.ContainsKey("businessNature")
                ? clientData["businessNature"].ToString()
                : "";

            companyRegNoText.text = clientData.ContainsKey("companyRegistrationNumber")
                ? clientData["companyRegistrationNumber"].ToString()
                : "";

            vatNumberText.text = clientData.ContainsKey("vatNumber")
                ? clientData["vatNumber"].ToString()
                : "";

            telephoneText.text = clientData.ContainsKey("telephone")
                ? clientData["telephone"].ToString()
                : "";

            emailText.text = clientData.ContainsKey("email")
                ? clientData["email"].ToString()
                : "";
        }

        // ✅ Keep verification toggle working but hidden from text
        verificationToggle.onValueChanged.RemoveListener(OnVerificationToggleChanged);
        verificationToggle.isOn = clientData.ContainsKey("verification") && (bool)clientData["verification"];
        verificationToggle.gameObject.SetActive(true);
        verificationToggle.onValueChanged.AddListener(OnVerificationToggleChanged);

        detailsSection.SetActive(true);

        // ✅ Still show lastModifiedBy separately in lastModifiedByText
        if (clientData.ContainsKey("lastModifiedBy"))
        {
            var lastModifiedBy = clientData["lastModifiedBy"] as Dictionary<string, object>;
            if (lastModifiedBy != null)
            {
                string name = lastModifiedBy.ContainsKey("name") ? lastModifiedBy["name"].ToString() : "Unknown";
                string email = lastModifiedBy.ContainsKey("email") ? lastModifiedBy["email"].ToString() : "Unknown";

                lastModifiedByText.text = $"Last modified by:Admin Name: ({name})  Admin Email: ({email})";
            }
        }
        else
        {
            lastModifiedByText.text = "";
        }
    }
    private string FormatKey(string key)
    {
        // Split camelCase or PascalCase into words, capitalize first letters
        return System.Text.RegularExpressions.Regex.Replace(key, "(\\B[A-Z])", " $1");
    }



    void OnVerificationToggleChanged(bool isOn)
    {
        if (isOn && banToggle.isOn)
        {
            banToggle.onValueChanged.RemoveListener(OnBanToggleChanged);
            banToggle.isOn = false;
            banToggle.onValueChanged.AddListener(OnBanToggleChanged);
        }

        if (string.IsNullOrEmpty(selectedClientId)) return;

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

                string debugMessage = $"🛠️ Admin '{adminName}' ({adminEmail}) is setting verification to {isOn} for Client ID: {selectedClientId}";
                Debug.Log(debugMessage);

                if (lastModifiedByText != null)
                {
                    lastModifiedByText.text = $"Last modified by:Admin Name: ({adminName})  Admin Email: ({adminEmail})";
                }

                var updates = new Dictionary<string, object>
            {
                { "verification", isOn },
                { "lastModifiedBy/name", adminName },
                { "lastModifiedBy/email", adminEmail }
            };

                dbRef.Child("clients").Child(selectedClientId).UpdateChildrenAsync(updates)
                    .ContinueWithOnMainThread(setTask =>
                    {
                        if (setTask.IsCompleted)
                            Debug.Log("✅ Verification and admin info updated.");
                        else
                            Debug.LogError("❌ Failed to update data: " + setTask.Exception);
                    });
            }
            else
            {
                Debug.LogError("❌ Failed to fetch admin name or profile.");
            }
        });
    }

    // 📌 Save Client Details as CSV + PDF
    public void SaveClientDetailsToFile()
    {
        if (clientDetailsText == null)
        {
            Debug.LogWarning("⚠️ clientDetailsText not assigned!");
            return;
        }

        // ✅ Ask user where to save
        string defaultName = "ClientDetails";
        string path = StandaloneFileBrowser.SaveFilePanel("Save Client Report", "", defaultName, "csv");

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

            Dictionary<string, string> details = ParseClientDetails(clientDetailsText.text);

            foreach (var kv in details)
                writer.WriteLine($"{kv.Key},{kv.Value}");
        }
        Debug.Log("✅ CSV Save Completed!");

        // ---------------- PDF SAVE ----------------
        Document doc = new Document(PageSize.A4);
        PdfWriter.GetInstance(doc, new FileStream(pdfPath, FileMode.Create));
        doc.Open();

        doc.Add(new Paragraph("📊 Client Details Report"));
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

        Dictionary<string, string> pdfDetails = ParseClientDetails(clientDetailsText.text);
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
        Dictionary<string, string> result = new Dictionary<string, string>();

        // Split into lines, clean HTML tags
        string[] lines = rawText.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);

        string lastKey = null;
        foreach (string line in lines)
        {
            string clean = CleanText(line).Trim();

            if (clean.StartsWith("• "))
            {
                // New field key
                lastKey = clean.Substring(2).TrimEnd(':');
            }
            else if (lastKey != null)
            {
                // Value for last key
                result[lastKey] = clean;
                lastKey = null;
            }
        }

        return result;
    }

    // 🔹 Strip out <b>, <size>, <color> etc.
    private string CleanText(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        return Regex.Replace(input, "<.*?>", string.Empty);
    }

    public void CloseDetails()
    {
        detailsSection.SetActive(false);
        clientDetailsText.text = "";
        selectedClientId = "";
        verificationToggle.gameObject.SetActive(false);
    }

    public void CloseMainPanel()
    {
        mainPanel.SetActive(false);
        CloseDetails();
    }
}

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Storage;
using Firebase.Extensions;
using System;
using System.IO;
using System.Text.RegularExpressions;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class SubcontractorProfileManager : MonoBehaviour
{
    private DatabaseReference dbRef;
    private FirebaseStorage storage;

    [Header("Input Fields")]
    public TMP_InputField nameField;
    public TMP_InputField companyRegField;
    public TMP_InputField contactField;
    public GameObject vatField; // ✅ GameObject container
    public TMP_InputField vatInputField; // ✅ actual input inside the field
    public TMP_InputField managingDirectorField;
    public TMP_InputField directorNoField;
    public TMP_InputField operationsManagerField;
    public TMP_InputField operationsNoField;
    public TMP_InputField accountsManagerField;
    public TMP_InputField accountsFoneNoField;
    public TMP_InputField payableRateField;
    public TextMeshProUGUI errorText;

    [Header("VAT Toggles")]
    public Toggle vatYesToggle;
    public Toggle vatNoToggle;

    [Header("UI")]
    public Button uploadInsuranceBtn;
    public TextMeshProUGUI uploadStatusText;

    private string insuranceFilePath = "";
    private string insuranceDownloadUrl = "";

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        storage = FirebaseStorage.DefaultInstance;

        uploadInsuranceBtn.onClick.AddListener(SelectInsuranceFile);

        // ✅ VAT toggle logic
        vatYesToggle.onValueChanged.AddListener(OnVatYesChanged);
        vatNoToggle.onValueChanged.AddListener(OnVatNoChanged);

        // Default state
        vatField.SetActive(false);
        vatInputField.text = "GB-";
        vatInputField.onValueChanged.AddListener(EnsurePrefix);
    }
    private void EnsurePrefix(string text)
    {
        // Always ensure it starts with GB-
        if (!text.StartsWith("GB-"))
        {
            vatInputField.text = "GB-";
            vatInputField.caretPosition = vatInputField.text.Length;
            return;
        }

        // Extract the part after GB-
        string digitsOnly = text.Substring(3);

        // Keep only digits
        digitsOnly = Regex.Replace(digitsOnly, @"\D", "");

        // Limit to 9 digits max
        if (digitsOnly.Length > 9)
            digitsOnly = digitsOnly.Substring(0, 9);

        // Combine back
        string finalText = "GB-" + digitsOnly;

        // Only update if changed (avoid recursive updates)
        if (vatInputField.text != finalText)
        {
            vatInputField.text = finalText;
            vatInputField.caretPosition = vatInputField.text.Length;
        }
    }

    private void OnVatYesChanged(bool isOn)
    {
        if (isOn)
        {
            // ✅ Ensure only one toggle active
            if (vatNoToggle.isOn) vatNoToggle.isOn = false;

            vatField.SetActive(true);
            vatInputField.text = "GB-";
        }
        else
        {
            // if unchecking Yes, ensure VAT field hides only if No is checked
            if (!vatNoToggle.isOn)
                vatField.SetActive(false);
        }
    }

    private void OnVatNoChanged(bool isOn)
    {
        if (isOn)
        {
            // ✅ Ensure only one toggle active
            if (vatYesToggle.isOn) vatYesToggle.isOn = false;

            vatField.SetActive(false);
            vatInputField.text = "No";

            // ✅ Optional: auto-save "No" to Firebase immediately
            /*
            string subcontractorId = SanitizeKey(nameField.text.Trim());
            if (!string.IsNullOrEmpty(subcontractorId))
            {
                dbRef.Child("subcontractors").Child(subcontractorId).Child("vat").SetValueAsync("No")
                    .ContinueWithOnMainThread(t =>
                    {
                        if (t.IsCompleted) Debug.Log("Saved VAT: No");
                    });
            }
            */
        }
        else
        {
            // if unchecking No, only show field again if Yes is on
            if (vatYesToggle.isOn)
                vatField.SetActive(true);
        }
    }

    void SelectInsuranceFile()
    {
#if UNITY_EDITOR
        insuranceFilePath = EditorUtility.OpenFilePanel("Select Insurance Certificate", "", "jpg,png,pdf");
#endif
        if (!string.IsNullOrEmpty(insuranceFilePath))
        {
            uploadStatusText.text = "Uploading...";
            UploadInsuranceToFirebase();
        }
        else
        {
            uploadStatusText.text = "No file selected";
        }
    }

    void UploadInsuranceToFirebase()
    {
        if (string.IsNullOrEmpty(insuranceFilePath)) return;

        string subcontractorId = Guid.NewGuid().ToString();
        var storageRef = storage.GetReference($"insurance/{subcontractorId}_{Path.GetFileName(insuranceFilePath)}");

        storageRef.PutFileAsync(insuranceFilePath).ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted)
            {
                storageRef.GetDownloadUrlAsync().ContinueWithOnMainThread(urlTask =>
                {
                    if (!urlTask.IsFaulted && !urlTask.IsCanceled)
                    {
                        insuranceDownloadUrl = urlTask.Result.ToString();
                        uploadStatusText.text = "✅ Upload Complete";
                        Debug.Log("Insurance uploaded: " + insuranceDownloadUrl);
                    }
                });
            }
            else
            {
                uploadStatusText.text = "❌ Upload Failed";
                Debug.LogError("Upload error: " + task.Exception);
            }
        });
    }

    public void SaveProfile()
    {
        errorText.text = "";

        string rawName = nameField.text.Trim();
        string companyReg = companyRegField.text.Trim();
        string contact = contactField.text.Trim();
        string vat = vatInputField.text.Trim();
        string managingDirector = managingDirectorField.text.Trim();
        string directorNo = directorNoField.text.Trim();
        string operationsManager = operationsManagerField.text.Trim();
        string operationsNo = operationsNoField.text.Trim();
        string accountsManager = accountsManagerField.text.Trim();
        string accountsFoneNo = accountsFoneNoField.text.Trim();
        string payableRateText = payableRateField.text.Trim();

        // --- VALIDATIONS ---
        if (string.IsNullOrEmpty(rawName)) { errorText.text = "Name is required."; return; }
        if (string.IsNullOrEmpty(companyReg)) { errorText.text = "Company Registration is required."; return; }
        if (string.IsNullOrEmpty(contact)) { errorText.text = "Contact is required."; return; }
        if (string.IsNullOrEmpty(managingDirector)) { errorText.text = "Managing Director is required."; return; }
        if (string.IsNullOrEmpty(directorNo)) { errorText.text = "Director No is required."; return; }
        if (string.IsNullOrEmpty(operationsManager)) { errorText.text = "Operations Manager is required."; return; }
        if (string.IsNullOrEmpty(operationsNo)) { errorText.text = "Operations Phone No is required."; return; }
        if (string.IsNullOrEmpty(accountsManager)) { errorText.text = "Accounts Manager is required."; return; }
        if (string.IsNullOrEmpty(accountsFoneNo)) { errorText.text = "Accounts Phone No is required."; return; }
        if (string.IsNullOrEmpty(insuranceDownloadUrl))
        {
            errorText.text = "Insurance Certificate must be uploaded before saving.";
            return;
        }

        // ✅ Payable rate validation (integer only)
        if (string.IsNullOrEmpty(payableRateText) || !Regex.IsMatch(payableRateText, @"^\d+$"))
        {
            errorText.text = "Payable Rate must be an integer number.";
            return;
        }

        int payableRate = int.Parse(payableRateText);

        // ✅ VAT validation
        if (vatYesToggle.isOn)
        {
            if (!Regex.IsMatch(vat, @"^GB-\d{9}$"))
            {
                errorText.text = "VAT must follow format GB-######### (9 digits).";
                return;
            }
        }
        else if (vatNoToggle.isOn)
        {
            vat = "No";
        }
        else
        {
            errorText.text = "Please select VAT Yes or No.";
            return;
        }

        string subcontractorId = SanitizeKey(rawName);
        if (string.IsNullOrEmpty(subcontractorId))
        {
            errorText.text = "Invalid Subcontractor Name.";
            return;
        }

        // --- DUPLICATE CHECK ---
        dbRef.Child("subcontractors").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                errorText.text = "❌ Failed to check duplicates: " + task.Exception.Message;
                return;
            }

            if (task.IsCompleted)
            {
                bool duplicateFound = false;
                DataSnapshot snapshot = task.Result;

                foreach (var child in snapshot.Children)
                {
                    if (child.HasChild("name"))
                    {
                        string existingName = child.Child("name").Value.ToString();
                        if (existingName.ToLowerInvariant() == rawName.ToLowerInvariant())
                        {
                            duplicateFound = true;
                            break;
                        }
                    }
                }

                if (duplicateFound)
                {
                    errorText.text = $"❌ Subcontractor '{rawName}' already exists.";
                    return;
                }

                // --- CREATE DATA OBJECT ---
                SubcontractorProfileData data = new SubcontractorProfileData
                {
                    subcontractorId = subcontractorId,
                    createdAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss"),
                    name = rawName,
                    companyRegistration = companyReg,
                    contact = contact,
                    vat = vat,
                    managingDirector = managingDirector,
                    directorNo = directorNo,
                    operationsManager = operationsManager,
                    operationsNo = operationsNo,
                    accountsManager = accountsManager,
                    accountsFoneNo = accountsFoneNo,
                    payableRate = payableRate,
                    insuranceCertificateUrl = insuranceDownloadUrl
                };

                string json = JsonUtility.ToJson(data);
                dbRef.Child("subcontractors").Child(subcontractorId).SetRawJsonValueAsync(json)
                    .ContinueWithOnMainThread(saveTask =>
                    {
                        if (saveTask.IsCompleted)
                            errorText.text = "✅ Subcontractor profile saved successfully!";
                        else
                            errorText.text = "❌ Failed to save profile: " + saveTask.Exception;
                    });
            }
        });
    }

    private string SanitizeKey(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        input = input.Trim();
        input = Regex.Replace(input, @"[.$#\[\]/]", "");
        input = Regex.Replace(input, @"\s+", "_").ToLowerInvariant();
        return input;
    }
}

[Serializable]
public class SubcontractorProfileData
{
    public string subcontractorId;
    public string createdAt;
    public string name;
    public string companyRegistration;
    public string contact;
    public string vat;
    public string managingDirector;
    public string directorNo;
    public string operationsManager;
    public string operationsNo;
    public string accountsManager;
    public string accountsFoneNo;
    public int payableRate;
    public string insuranceCertificateUrl;
}
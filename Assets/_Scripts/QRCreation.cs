using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections.Generic;
using ZXing;
using ZXing.QrCode;
using ZXing.Unity;
using Firebase.Storage;
using System.Collections;
using UnityEngine.Networking;

public class QRCreation : MonoBehaviour
{
    [Header("Job UI References")]
    //public Transform jobListContainer;
    //public GameObject jobButtonPrefab;
    public GameObject jobPanel;

    [Header("Guard UI References")]
    public GameObject guardPanel;
    public Transform guardListContainer;
    public GameObject guardButtonPrefab;
    private FirebaseStorage storage;
    [Header("QR Code UI")]
    public RawImage qrCodeImage; // 🧾 Display QR code here
    public GameObject qrPanel;   // 🪟 Panel to show QR code
    public Button generateQRButton; // 👆 Your public button to generate QR

    private DatabaseReference dbRef;
    private HashSet<string> displayedJobIds = new HashSet<string>();
    private Dictionary<string, List<string>> jobGuardMap = new Dictionary<string, List<string>>();
    private string selectedJobId = null; 
    [Header("QR Item Prefab Setup")]
    public Button addQRItemButton;     // ➕ Button to add new QR item row
    public GameObject qrItemPrefab;    // 🧱 Prefab with InputField, RawImage, Generate & Remove buttons
    public Transform qrListContainer;  // 🧩 VerticalLayoutGroup parent

    public TMP_InputField searchInputField;  // 🆕 Public search input for job/site name suggestion
    public Button confirmSearchBtn;          // 🆕 Public confirm button
    public GameObject suggestionPanel;       // 🆕 Optional panel to display suggestion results
    public Transform suggestionContainer;    // 🆕 Optional container to show matching job suggestions
    public GameObject suggestionPrefab;

    [Header("📦 Data & Firebase")]
    private Dictionary<string, string> jobIdToSiteName = new(); // Maps JobID → SiteName
    private Dictionary<string, string> siteNameToJobId = new(); // Maps SiteName → JobID
    string selectedSlotGlobal;

    private void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        storage = FirebaseStorage.DefaultInstance;
        jobPanel?.SetActive(false);
        guardPanel?.SetActive(false);
        qrPanel?.SetActive(false);

        if (generateQRButton != null)
            generateQRButton.onClick.AddListener(GenerateQRCodesForAllGuards);
        if (addQRItemButton != null)
            addQRItemButton.onClick.AddListener(AddNewQRItem);

    }

    // 🟩 Fetch awarded jobs
    public void FetchCompletedOrAwardedJobs()
    {
        Debug.Log("📡 Fetching active jobs with status = 'awarded'");

        // ✅ Clear search input field before loading
        if (searchInputField != null)
            searchInputField.text = string.Empty;

        // ✅ Hide suggestion panel initially
        if (suggestionPanel != null)
            suggestionPanel.SetActive(false);

        // 🧹 Clear previous data
        displayedJobIds.Clear();
        jobIdToSiteName.Clear();
        siteNameToJobId.Clear();
        jobGuardMap.Clear();

        foreach (Transform child in suggestionContainer)
            Destroy(child.gameObject);

        dbRef.Child("activejobs").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError("❌ Firebase fetch failed: " + task.Exception);
                return;
            }

            DataSnapshot root = task.Result;
            if (!root.Exists)
            {
                Debug.Log("📭 No active jobs found.");
                return;
            }

            int matchCount = 0;

            foreach (DataSnapshot guardNode in root.Children)
            {
                string guardId = guardNode.Key;

                foreach (DataSnapshot jobNode in guardNode.Children)
                {
                    string jobId = jobNode.Key;
                    if (!jobNode.HasChild("status")) continue;

                    string status = jobNode.Child("status").Value.ToString().ToLower();
                    if (status != "awarded") continue;

                    if (!jobGuardMap.ContainsKey(jobId))
                        jobGuardMap[jobId] = new List<string>();

                    jobGuardMap[jobId].Add(guardId);

                    if (displayedJobIds.Contains(jobId)) continue;
                    displayedJobIds.Add(jobId);
                    matchCount++;

                    // 🔍 Fetch siteName from jobs table
                    // 🔍 Fetch siteName and selectedSlot from jobs table
                    dbRef.Child("jobs").Child(jobId).GetValueAsync().ContinueWithOnMainThread(siteTask =>
                    {
                        if (siteTask.IsFaulted || !siteTask.IsCompleted)
                        {
                            Debug.LogError("❌ Failed to fetch job data: " + siteTask.Exception);
                            return;
                        }

                        DataSnapshot jobSnapshot = siteTask.Result;
                        if (!jobSnapshot.Exists)
                        {
                            Debug.LogWarning($"⚠️ Job not found: {jobId}");
                            return;
                        }

                        // ✅ Get siteName (fallback to jobId)
                        string siteName = jobSnapshot.Child("siteName").Exists
                            ? jobSnapshot.Child("siteName").Value.ToString()
                            : jobId;

                        // ✅ Get selectedSlot (if available)
                        string selectedSlot = jobSnapshot.Child("selectedSlot").Exists
                            ? jobSnapshot.Child("selectedSlot").Value.ToString()
                            : "NotSelected";

                        // 🌍 Save globally
                        selectedSlotGlobal = selectedSlot;

                        // ✅ Store mappings for quick access
                        jobIdToSiteName[jobId] = siteName;
                        siteNameToJobId[siteName.ToLower()] = jobId;

                        // 🆕 Add suggestion option to UI
                        AddSuggestionOption(siteName, jobId);

                        Debug.Log($"✅ Job data loaded | siteName: {siteName}, selectedSlot: {selectedSlot}");
                    });
                }
            }

            if (matchCount > 0)
            {
                jobPanel?.SetActive(true);
                Debug.Log($"✅ Found {matchCount} awarded job(s).");

                SetupSearchAndConfirm();
            }
            else
            {
                Debug.Log("📭 No awarded or completed jobs found.");
            }
        });
    }


    private void AddSuggestionOption(string siteName, string jobId)
    {
        if (suggestionPrefab == null || suggestionContainer == null) return;

        GameObject suggestionObj = Instantiate(suggestionPrefab, suggestionContainer);
        TMP_Text text = suggestionObj.GetComponentInChildren<TMP_Text>();
        if (text != null)
            text.text = siteName;

        Button suggestionBtn = suggestionObj.GetComponent<Button>();
        if (suggestionBtn != null)
        {
            suggestionBtn.onClick.RemoveAllListeners();
            suggestionBtn.onClick.AddListener(() =>
            {
                // ✅ Fill input with selected site name
                searchInputField.text = siteName;

                // ❌ Remove this line to prevent closing panel prematurely
                // suggestionPanel.SetActive(false);

                Debug.Log($"🔍 Selected suggestion: {siteName} ({jobId})");
            });
        }

        suggestionObj.SetActive(true); // hide initially until filtered
    }


    private void SetupSearchAndConfirm()
    {
        if (searchInputField == null || confirmSearchBtn == null) return;

        searchInputField.onValueChanged.RemoveAllListeners();
        confirmSearchBtn.onClick.RemoveAllListeners();

        // 🧭 Live filter suggestions as user types
        searchInputField.onValueChanged.AddListener(query =>
        {
            if (suggestionPanel == null || suggestionContainer == null) return;

            suggestionPanel.SetActive(true);

            foreach (Transform child in suggestionContainer)
            {
                TMP_Text txt = child.GetComponentInChildren<TMP_Text>();
                if (txt != null)
                {
                    bool show = string.IsNullOrEmpty(query) || txt.text.ToLower().Contains(query.ToLower());
                    child.gameObject.SetActive(show);
                }
            }
        });

        // ✅ Confirm button confirms final choice
        confirmSearchBtn.onClick.AddListener(() =>
        {
            string query = searchInputField.text.Trim().ToLower();
            if (string.IsNullOrEmpty(query))
            {
                Debug.Log("⚠️ Search query empty.");
                return;
            }

            if (siteNameToJobId.TryGetValue(query, out string matchedJobId))
            {
                Debug.Log($"✅ Confirmed job: {query} | JobID: {matchedJobId}");

                // ✅ Hide panel AFTER confirming
                if (suggestionPanel != null)
                    suggestionPanel.SetActive(false);

                OnJobClicked(matchedJobId);
            }
            else
            {
                Debug.Log($"❌ No job found for: {query}");
            }
        });
    }
    private void LoadExistingQRItems()
    {
        foreach (Transform child in qrListContainer)
        {
            Debug.Log($"🧹 [LoadExistingQRItems] Destroying old QR item: {child.name}");
            Destroy(child.gameObject);
        }
        Debug.Log("🔄 [LoadExistingQRItems] Started loading existing QR items...");

        if (string.IsNullOrEmpty(selectedJobId))
        {
            Debug.LogWarning("⚠️ [LoadExistingQRItems] No job selected while trying to load QR items.");
            return;
        }

        Debug.Log($"📡 [LoadExistingQRItems] Fetching data from Firebase path: QRCodesData/{selectedJobId}");

        dbRef.Child("QRCodesData").Child(selectedJobId).GetValueAsync().ContinueWithOnMainThread(task =>
        {
            Debug.Log("📨 [LoadExistingQRItems] Firebase request completed.");

            if (task.IsFaulted)
            {
                Debug.LogError($"❌ [LoadExistingQRItems] Firebase fetch failed: {task.Exception}");
                return;
            }

            if (task.Result == null)
            {
                Debug.LogWarning("⚠️ [LoadExistingQRItems] task.Result is null.");
                return;
            }

            DataSnapshot snapshot = task.Result;

            if (!snapshot.Exists)
            {
                Debug.Log($"📭 [LoadExistingQRItems] No existing QR codes found for job: {selectedJobId}");
                return;
            }

            Debug.Log($"📦 [LoadExistingQRItems] Found {snapshot.ChildrenCount} existing QR entries for job {selectedJobId}");

            // 🧹 Clear old UI
           

            // 🧩 Iterate over each site node
            foreach (DataSnapshot siteNode in snapshot.Children)
            {
                Debug.Log($"🔍 [LoadExistingQRItems] Reading node: {siteNode.Key}");

                string siteName = siteNode.Key;
                string qrUrl = siteNode.Child("qrUrl").Exists ? siteNode.Child("qrUrl").Value.ToString() : "";
                string guards = siteNode.Child("guards").Exists ? siteNode.Child("guards").Value.ToString() : "";

                Debug.Log($"📄 [LoadExistingQRItems] Site: {siteName}, QR URL: {qrUrl}, Guards: {guards}");

                // 🧱 Instantiate prefab
                if (qrItemPrefab == null)
                {
                    Debug.LogError("❌ [LoadExistingQRItems] qrItemPrefab is NULL!");
                    return;
                }
                if (qrListContainer == null)
                {
                    Debug.LogError("❌ [LoadExistingQRItems] qrListContainer is NULL!");
                    return;
                }

                GameObject qrItem = Instantiate(qrItemPrefab, qrListContainer);
                qrItem.transform.localScale = Vector3.one;
                Debug.Log($"🧱 [LoadExistingQRItems] Instantiated prefab for {siteName}");

                // 🧩 Get prefab components
                TMP_InputField siteInput = qrItem.transform.Find("SiteNameInput")?.GetComponent<TMP_InputField>();
                RawImage qrImage = qrItem.transform.Find("QRImage")?.GetComponent<RawImage>();
                Button generateBtn = qrItem.transform.Find("GenerateButton")?.GetComponent<Button>();
                Button removeBtn = qrItem.transform.Find("RemoveButton")?.GetComponent<Button>();
                Button saveQRBtn = qrItem.transform.Find("SaveQRButton")?.GetComponent<Button>();
                TMP_Text statusText = qrItem.transform.Find("StatusText")?.GetComponent<TMP_Text>();

                if (siteInput == null) Debug.LogError("❌ [LoadExistingQRItems] SiteNameInput not found in prefab!");
                if (qrImage == null) Debug.LogError("❌ [LoadExistingQRItems] QRImage not found in prefab!");
                if (generateBtn == null) Debug.LogError("❌ [LoadExistingQRItems] GenerateButton not found in prefab!");
                if (removeBtn == null) Debug.LogError("❌ [LoadExistingQRItems] RemoveButton not found in prefab!");

                // 🧾 Fill site name
                if (siteInput != null)
                {
                    siteInput.text = siteName;
                    Debug.Log($"✏️ [LoadExistingQRItems] Set site input to: {siteName}");
                }

                // 🖼️ Load QR image if URL exists
                if (!string.IsNullOrEmpty(qrUrl))
                {
                    Debug.Log($"🌐 [LoadExistingQRItems] Starting to load image from URL: {qrUrl}");
                    StartCoroutine(LoadImageFromUrl(qrUrl, qrImage, saveQRBtn));
                }
                else
                {
                    Debug.Log($"⚠️ [LoadExistingQRItems] No QR URL found for site: {siteName}");
                }

                // 🧩 Button logic
                if (generateBtn != null)
                {
                    generateBtn.onClick.RemoveAllListeners();
                    generateBtn.onClick.AddListener(() =>
                    {
                        Debug.Log($"🧩 [GenerateButton] Clicked for site {siteInput.text}");
                        if (string.IsNullOrEmpty(siteInput.text))
                        {
                            Debug.LogWarning("⚠️ [GenerateButton] Please enter a site name before generating QR.");
                            return;
                        }
                        GenerateAndSaveQR(siteInput.text, qrImage);
                    });
                }

                if (removeBtn != null)
                {
                    removeBtn.onClick.RemoveAllListeners();
                    removeBtn.onClick.AddListener(() =>
                    {
                        Debug.Log($"🗑 [RemoveButton] Removing site {siteName} from UI and Firebase...");
                        Destroy(qrItem);
                        dbRef.Child("QRCodesData").Child(selectedJobId).Child(siteName).RemoveValueAsync().ContinueWithOnMainThread(removeTask =>
                        {
                            if (removeTask.IsCompleted)
                                Debug.Log($"✅ [RemoveButton] Removed {siteName} from Firebase.");
                            else
                                Debug.LogError($"❌ [RemoveButton] Failed to remove {siteName}: {removeTask.Exception}");
                        });
                    });
                }
                if (saveQRBtn != null)
                {
                    // Disable if QR not loaded yet
                    saveQRBtn.interactable = qrImage != null && qrImage.texture != null;

                    saveQRBtn.onClick.RemoveAllListeners();
                    saveQRBtn.onClick.AddListener(() =>
                    {
                        if (qrImage == null || qrImage.texture == null)
                        {
                            Debug.LogWarning($"⚠️ [SaveQRButton] No QR texture available for {siteName}");
                            if (statusText != null)
                            {
                                statusText.text = "⚠️ Generate or load QR first!";
                                statusText.color = Color.yellow;
                            }
                            return;
                        }

                        if (string.IsNullOrEmpty(siteName))
                        {
                            Debug.LogWarning("⚠️ [SaveQRButton] Missing site name!");
                            if (statusText != null)
                            {
                                statusText.text = "⚠️ Missing site name!";
                                statusText.color = Color.yellow;
                            }
                            return;
                        }

                        SaveQRToFile((Texture2D)qrImage.texture, selectedJobId, siteName);

                        if (statusText != null)
                        {
                            statusText.text = "💾 QR saved to file!";
                            statusText.color = Color.cyan;
                        }

                        Debug.Log($"✅ [SaveQRButton] QR saved for site {siteName}");
                    });
                }
                else
                {
                    Debug.LogWarning($"⚠️ [LoadExistingQRItems] SaveQRButton not found in prefab for site {siteName}");
                }

                Debug.Log($"✅ [LoadExistingQRItems] Finished setup for site: {siteName}");
            }

            Debug.Log($"🏁 [LoadExistingQRItems] Finished populating all items for job {selectedJobId}");
        });
    }

    private IEnumerator LoadImageFromUrl(string url, RawImage targetImage, Button saveQRBtn = null)
    {
        using (UnityWebRequest uwr = UnityWebRequestTexture.GetTexture(url))
        {
            Debug.Log($"🌐 [LoadImageFromUrl] Downloading QR from {url}");
            yield return uwr.SendWebRequest();

            if (uwr.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"❌ [LoadImageFromUrl] Failed to load image: {uwr.error}");
            }
            else
            {
                Texture2D texture = DownloadHandlerTexture.GetContent(uwr);
                if (texture != null)
                {
                    targetImage.texture = texture;
                    targetImage.color = Color.white;

                    Debug.Log("✅ [LoadImageFromUrl] Image loaded successfully.");

                    // 🔓 Auto-enable Save button once loaded
                    if (saveQRBtn != null)
                    {
                        saveQRBtn.interactable = true;
                        Debug.Log("💡 [LoadImageFromUrl] Save button enabled after image load.");
                    }
                }
            }
        }
    }




    // 🟢 When a job is clicked, show guards
    private void OnJobClicked(string jobId)
    {
        selectedJobId = jobId; // ✅ Save selected job
        Debug.Log($"👆 Selected Job: {jobId}");
        foreach (Transform child in guardListContainer)
            Destroy(child.gameObject);

        jobPanel?.SetActive(false);
        guardPanel?.SetActive(true);

        if (jobGuardMap.ContainsKey(jobId))
        {
            foreach (string guardId in jobGuardMap[jobId])
            {
                GameObject guardBtnObj = Instantiate(guardButtonPrefab, guardListContainer);
                TMP_Text label = guardBtnObj.GetComponentInChildren<TMP_Text>();

                if (label != null)
                    label.text = $"Guard ID: {guardId} (Loading...)";

                // Fetch guard name
                dbRef.Child("guardusers").Child(guardId).Child("name").GetValueAsync().ContinueWithOnMainThread(nameTask =>
                {
                    if (nameTask.IsCompleted && nameTask.Result.Exists)
                    {
                        string guardName = nameTask.Result.Value.ToString();
                        if (label != null)
                            label.text = guardName;
                    }
                    else if (label != null)
                    {
                        label.text = guardId;
                    }
                });
            }
        }
        else
        {
            Debug.Log($"⚠️ No guards found for job {jobId}");
        }
    }

    // 🟢 Generate QR Codes for all guards in the selected job
    public void GenerateQRCodesForAllGuards()
    {
        if (string.IsNullOrEmpty(selectedJobId))
        {
            Debug.LogWarning("⚠️ No job selected for QR generation!");
            return;
        }

        if (!jobGuardMap.ContainsKey(selectedJobId) || jobGuardMap[selectedJobId].Count == 0)
        {
            Debug.LogWarning("⚠️ No guards found for this job!");
            return;
        }

        guardPanel?.SetActive(false);
        qrPanel?.SetActive(true);

        Debug.Log("✅ QR panel opened. Loading saved QR codes if any...");
        LoadExistingQRItems(); // ⬅️ this line
    }


    private void AddNewQRItem()
    {
        GameObject newQRItem = Instantiate(qrItemPrefab, qrListContainer);
        newQRItem.transform.localScale = Vector3.one;

        TMP_InputField siteInput = newQRItem.transform.Find("SiteNameInput").GetComponent<TMP_InputField>();
        RawImage qrImage = newQRItem.transform.Find("QRImage").GetComponent<RawImage>();
        Button generateBtn = newQRItem.transform.Find("GenerateButton").GetComponent<Button>();
        Button saveQRBtn = newQRItem.transform.Find("SaveQRButton").GetComponent<Button>();
        Button removeBtn = newQRItem.transform.Find("RemoveButton").GetComponent<Button>();
        TMP_Text statusText = newQRItem.transform.Find("StatusText")?.GetComponent<TMP_Text>();

        // 📴 Disable Save button initially
        if (saveQRBtn != null)
            saveQRBtn.interactable = false;

        // 🔁 Generate button
        if (generateBtn != null)
        {
            generateBtn.onClick.AddListener(() =>
            {
                if (string.IsNullOrEmpty(siteInput.text))
                {
                    Debug.LogWarning("⚠️ Please enter a site name before generating QR.");
                    if (statusText != null)
                    {
                        statusText.text = "⚠️ Please enter site name first!";
                        statusText.color = Color.yellow;
                    }
                    return;
                }

                GenerateAndSaveQR(siteInput.text, qrImage);

                // ✅ Enable Save button once generated
                if (saveQRBtn != null)
                    saveQRBtn.interactable = true;
            });
        }

        // 💾 Save QR button (export to PNG)
        if (saveQRBtn != null)
        {
            saveQRBtn.onClick.AddListener(() =>
            {
                if (qrImage.texture == null)
                {
                    Debug.LogWarning("⚠️ No QR image to save!");
                    if (statusText != null)
                    {
                        statusText.text = "⚠️ Generate QR first before saving!";
                        statusText.color = Color.yellow;
                    }
                    return;
                }

                string siteName = siteInput.text.Trim();
                if (string.IsNullOrEmpty(siteName))
                {
                    Debug.LogWarning("⚠️ Site name missing while saving QR!");
                    return;
                }

                SaveQRToFile((Texture2D)qrImage.texture, selectedJobId, siteName);
                if (statusText != null)
                {
                    statusText.text = "💾 QR saved to file!";
                    statusText.color = Color.cyan;
                }
            });
        }

        // ❌ Remove button
        if (removeBtn != null)
            removeBtn.onClick.AddListener(() => Destroy(newQRItem));

        Debug.Log("🧱 Added new QR item row.");
    }

    private void SaveQRToFile(Texture2D qrTexture, string jobId, string siteName)
    {
        try
        {
            if (qrTexture == null)
            {
                Debug.LogWarning("⚠️ No QR texture available to save!");
                return;
            }

            // 🖼️ Create a higher resolution (HD) version of the QR code
            int hdSize = 1024;
            Texture2D hdTex = new Texture2D(hdSize, hdSize, TextureFormat.RGBA32, false);

            // Scale pixels manually for HD (simple upscale)
            for (int y = 0; y < hdSize; y++)
            {
                for (int x = 0; x < hdSize; x++)
                {
                    float u = (float)x / hdSize;
                    float v = (float)y / hdSize;
                    Color color = qrTexture.GetPixelBilinear(u, v);
                    hdTex.SetPixel(x, y, color);
                }
            }
            hdTex.Apply();

            // Encode to PNG
            byte[] pngBytes = hdTex.EncodeToPNG();

            // 💾 Ask user where to save (Windows Save File dialog)
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.SaveFilePanel(
                "Save QR Code Image",
                "",
                $"{siteName}_QR.png",
                "png"
            );
#else
        string path = StandaloneFileBrowser.SaveFilePanel(
            "Save QR Code Image",
            "",
            $"{jobId}_{siteName}_QR_HD.png",
            "png"
        );
#endif

            if (!string.IsNullOrEmpty(path))
            {
                System.IO.File.WriteAllBytes(path, pngBytes);
                Debug.Log($"Saved HD QR image successfully at: {path}");
            }
            else
            {
                Debug.Log("⚠️ Save operation canceled by user.");
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"❌ Failed to save QR image: {ex}");
        }
    }



    // 🧩 Generate QR + Upload + Save
    private void GenerateAndSaveQR(string siteName, RawImage qrDisplay)
    {
        if (string.IsNullOrEmpty(selectedJobId))
        {
            Debug.LogWarning("⚠️ No job selected!");
            return;
        }

        if (!jobGuardMap.ContainsKey(selectedJobId))
        {
            Debug.LogWarning("⚠️ No guards found for selected job!");
            return;
        }

        // 🔍 Check if this siteName already exists for the current job
        dbRef.Child("QRCodesData").Child(selectedJobId).Child(siteName)
            .GetValueAsync().ContinueWithOnMainThread(checkTask =>
            {
                if (checkTask.IsFaulted)
                {
                    Debug.LogError($"❌ Failed to check for existing data: {checkTask.Exception}");
                    return;
                }

                if (checkTask.Result.Exists)
                {
                    Debug.LogWarning($"⚠️ Site '{siteName}' already exists in database for job {selectedJobId}!");

                    // 🧾 Find warning text inside prefab and show message
                    TMP_Text warningText = qrDisplay.transform.parent.Find("StatusText")?.GetComponent<TMP_Text>();
                    if (warningText != null)
                    {
                        warningText.text = "⚠️ This site already exists in database!";
                        warningText.color = Color.yellow;
                    }

                    return; // 🚫 Stop here — don’t overwrite
                }

                // ✅ If not exists, continue normal QR generation
                List<string> guards = jobGuardMap[selectedJobId];
                string formattedGuards = string.Join("\n - ", guards);

                // Create QR text
                string qrText = $"Site: {siteName}\nJob ID: {selectedJobId}\nGuards:\n - {formattedGuards}";

                // Generate QR texture
                Texture2D qrTexture = GenerateQRCodeTexture(qrText);
                if (qrDisplay != null)
                    qrDisplay.texture = qrTexture;

                // Convert QR to bytes for upload
                byte[] qrBytes = qrTexture.EncodeToPNG();
                string storagePath = $"QRCodes/{selectedJobId}/{siteName}.png";
                var storageRef = storage.GetReference(storagePath);

                // Upload to Firebase Storage
                storageRef.PutBytesAsync(qrBytes).ContinueWithOnMainThread(uploadTask =>
                {
                    if (uploadTask.IsFaulted || uploadTask.IsCanceled)
                    {
                        Debug.LogError($"❌ Upload failed for site {siteName}: {uploadTask.Exception}");
                        return;
                    }

                    storageRef.GetDownloadUrlAsync().ContinueWithOnMainThread(urlTask =>
                    {
                        if (urlTask.IsFaulted || !urlTask.IsCompleted)
                        {
                            Debug.LogError($"❌ Failed to get download URL for {siteName}: {urlTask.Exception}");
                            return;
                        }

                        string downloadUrl = urlTask.Result.ToString();
                        Debug.Log($"✅ QR Uploaded: {downloadUrl}");

                        // Save full data to Firebase
                        SaveQRCodeDataToFirebase(siteName, formattedGuards, downloadUrl);

                        // 🧾 Success message in prefab
                        TMP_Text statusText = qrDisplay.transform.parent.Find("StatusText")?.GetComponent<TMP_Text>();
                        if (statusText != null)
                        {
                            statusText.text = "✅ QR successfully saved!";
                            statusText.color = Color.green;
                        }
                    });
                });
            });
    }


    // 💾 Save QR Data to Realtime Database
    private void SaveQRCodeDataToFirebase(string siteName, string guardsText, string qrUrl)
    {
        if (string.IsNullOrEmpty(selectedJobId)) return;

        var data = new Dictionary<string, object>
        {
            { "siteName", siteName },
            { "jobId", selectedJobId },
            { "guards", guardsText },
            { "qrUrl", qrUrl },
            { "timestamp", ServerValue.Timestamp }
        };

        dbRef.Child("QRCodesData").Child(selectedJobId).Child(siteName).SetValueAsync(data).ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted)
                Debug.Log($"🟢 Saved QR data for site '{siteName}' under job '{selectedJobId}'");
            else
                Debug.LogError($"❌ Failed to save QR data: {task.Exception}");
        });
    }

    // 🧠 Generate QR texture using ZXing
    private Texture2D GenerateQRCodeTexture(string text)
    {
        var writer = new BarcodeWriterPixelData
        {
            Format = BarcodeFormat.QR_CODE,
            Options = new QrCodeEncodingOptions
            {
                Width = 256,
                Height = 256,
                Margin = 0
            }
        };

        var pixelData = writer.Write(text);
        Texture2D tex = new Texture2D(pixelData.Width, pixelData.Height, TextureFormat.RGBA32, false);
        tex.LoadRawTextureData(pixelData.Pixels);
        tex.Apply();
        return tex;
    }

    // 🔙 Back buttons
    public void BackToJobsPanel()
    {
        guardPanel?.SetActive(false);
        jobPanel?.SetActive(true);
    }

    public void BackToGuardsPanel()
    {
        qrPanel?.SetActive(false);
        guardPanel?.SetActive(true);
    }

    public void CloseAllPanels()
    {
        ResetContainer();
        jobPanel?.SetActive(false);
        guardPanel?.SetActive(false);
        qrPanel?.SetActive(false);
    }

    // 🧹 Clean up
    public void ResetContainer()
    {
        //foreach (Transform child in jobListContainer)
        //    Destroy(child.gameObject);
        foreach (Transform child in guardListContainer)
            Destroy(child.gameObject);

        displayedJobIds.Clear();
        jobGuardMap.Clear();
    }
}

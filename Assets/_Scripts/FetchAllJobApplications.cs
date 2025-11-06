using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections.Generic;
using UnityEngine.Networking;
using System.Collections;
using Firebase.Auth;

public class FetchAllJobApplications : MonoBehaviour
{
    [Header("Panels")]
    public GameObject jobPanel;
    public GameObject applicantPanel;

    [Header("Job UI")]
    public Button fetchJobsButton;
    public Button closeJobsButton;
    public Transform jobListContainer;
    public GameObject jobButtonPrefab;

    [Header("Applicant UI")]
    public Transform applicantListContainer;
    public Button closeApplicantsButton;
    public TextMeshProUGUI jobDetailsText;
    public TextMeshProUGUI statusText;

    [Header("Applicant Detail Panel")]
    public GameObject applicantDetailPanel;      // New panel for jobDetailsText
    public Button closeDetailButton;             // Close button
    public Button assignJobButton;
    private string selectedJobId;
    private string selectedGuardId;
    private Dictionary<string, object> selectedJobData;

    public TextMeshProUGUI assignedByText;
    private DatabaseReference dbRef;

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
    public GameObject k9Object, k9sOpject; // parent container with 6 buttons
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


    private void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        // Attach button events
        fetchJobsButton.onClick.AddListener(ShowAllJobs);
        closeJobsButton.onClick.AddListener(() =>
        {
            jobPanel.SetActive(false);
            ClearContainer(jobListContainer);
        });

        closeApplicantsButton.onClick.AddListener(() =>
        {
            applicantPanel.SetActive(false);
            jobDetailsText.text = "";
            ClearContainer(applicantListContainer);
        });
        closeDetailButton.onClick.AddListener(() =>
        {
            applicantDetailPanel.SetActive(false);
            jobDetailsText.text = "";
        });

        // Start with both panels hidden
        jobPanel.SetActive(false);
        applicantPanel.SetActive(false);
    }

    private void ShowAllJobs()
    {
        jobPanel.SetActive(true);
        ClearContainer(jobListContainer);

        FirebaseDatabase.DefaultInstance.GetReference("jobapplications")
            .GetValueAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.Result == null)
                {
                    Debug.LogError("❌ Failed to fetch job applications.");
                    return;
                }

                DataSnapshot rootSnapshot = task.Result;

                if (!rootSnapshot.Exists)
                {
                    Debug.Log("⚠️ No job applications found.");
                    return;
                }

                foreach (var jobSnap in rootSnapshot.Children)
                {
                    string jobId = jobSnap.Key;

                    // 👇 Fetch whole job node so we can read assignmentDetails (and location if needed)
                    FirebaseDatabase.DefaultInstance.GetReference($"jobs/{jobId}")
                        .GetValueAsync().ContinueWithOnMainThread(jobTask =>
                        {
                            string assignmentDetails = jobId; // fallback if not found

                            if (jobTask.IsCompletedSuccessfully && jobTask.Result.Exists)
                            {
                                DataSnapshot jobData = jobTask.Result;

                                // 👇 Try to get assignmentDetails
                                if (jobData.Child("assignmentDetails").Exists)
                                    assignmentDetails = jobData.Child("assignmentDetails").Value?.ToString();

                                // (Optional) also get location if you want to combine:
                                // string location = jobData.Child("location").Value?.ToString() ?? "";
                                // assignmentDetails = $"{assignmentDetails} - {location}";
                            }

                            // 👇 Instantiate button and set text
                            GameObject btnObj = Instantiate(jobButtonPrefab, jobListContainer);
                            var textComponent = btnObj.GetComponentInChildren<TextMeshProUGUI>();
                            if (textComponent != null)
                                textComponent.text = assignmentDetails;

                            Debug.Log($"📌 JobID: {jobId}, Assignment: {assignmentDetails}");

                            btnObj.GetComponent<Button>().onClick.AddListener(() =>
                            {
                                ShowApplicantsForJob(jobId);
                            });
                        });
                }


            });
    }

    private void ShowApplicantsForJob(string jobId)
    {
        applicantPanel.SetActive(true);
        jobDetailsText.text = $"📦 Job ID: {jobId}\n";
        ClearContainer(applicantListContainer);

        // ✅ Fetch job details once
        FirebaseDatabase.DefaultInstance.GetReference($"jobs/{jobId}")
            .GetValueAsync().ContinueWithOnMainThread(jobTask =>
            {
                if (!jobTask.IsCompletedSuccessfully || !jobTask.Result.Exists)
                {
                    Debug.LogError("❌ Failed to fetch job details.");
                    return;
                }

                DataSnapshot jobSnap = jobTask.Result;

                // ✅ Set selectedJobData for AssignJobToGuard
                selectedJobData = jobSnap.Value as Dictionary<string, object>;

                // ✅ Fall back in case some fields are missing
                string assignmentDetails = jobSnap.Child("assignmentDetails").Value?.ToString() ?? "N/A";
                string eventLocation = jobSnap.Child("eventLocation").Value?.ToString() ?? "Unknown";
                string postcode = jobSnap.Child("postcode").Value?.ToString() ?? "Unknown";
                string timesRequired = jobSnap.Child("timesRequired").Value?.ToString() ?? "Not specified";

                FirebaseDatabase.DefaultInstance.GetReference($"jobapplications/{jobId}")
                .GetValueAsync().ContinueWithOnMainThread(task =>
                {
                    if (task.IsFaulted || task.Result == null)
                    {
                        Debug.LogError("❌ Failed to fetch applicants for job.");
                        return;
                    }

                    DataSnapshot jobSnapshot = task.Result;

                    foreach (var guardSnap in jobSnapshot.Children)
                    {
                        string guardId = guardSnap.Key;

                        // 👇 Fetch guard name
                        FirebaseDatabase.DefaultInstance.GetReference($"guardusers/{guardId}")
                        .GetValueAsync().ContinueWithOnMainThread(guardTask =>
                        {
                            string guardName = guardId; // fallback
                            if (guardTask.IsCompletedSuccessfully && guardTask.Result.Exists)
                            {
                                var guardData = guardTask.Result;
                                string forename = guardData.Child("forename").Value?.ToString() ?? "";
                                string surname = guardData.Child("surname").Value?.ToString() ?? "";
                                guardName = $"{forename} {surname}".Trim();
                            }

                            GameObject applicantBtn = Instantiate(jobButtonPrefab, applicantListContainer);
                            var txt = applicantBtn.GetComponentInChildren<TextMeshProUGUI>();
                            if (txt != null)
                                txt.text = $"{guardName}";

                            applicantBtn.GetComponent<Button>().onClick.AddListener(() =>
                            {
                                FirebaseDatabase.DefaultInstance
                                .GetReference($"guardusers/{guardId}")
                                .GetValueAsync().ContinueWithOnMainThread(profileTask =>
                                {
                                if (profileTask.IsFaulted || !profileTask.Result.Exists)
                                {
                                    jobDetailsText.text = "❌ Failed to load full guard profile.";
                                    applicantDetailPanel.SetActive(true);
                                    return;
                                }

                                DataSnapshot profileSnapshot = profileTask.Result;

                                // ✅ Load profile image
                                string profileUrl = profileSnapshot.Child("profilepic").Value?.ToString();
                                if (!string.IsNullOrEmpty(profileUrl))
                                {
                                    StartCoroutine(LoadProfileImage(profileUrl));
                                }

                                // ✅ Always show assign button
                                assignJobButton.gameObject.SetActive(true);
                                assignJobButton.interactable = false;
                                statusText.text = "⏳ Checking assignment...";

                                selectedJobId = jobId;
                                selectedGuardId = guardId;

                                // ✅ Set listener
                                assignJobButton.onClick.RemoveAllListeners();
                                assignJobButton.onClick.AddListener(AssignJobToGuard);

                                // ✅ Check guard status
                                string status = profileSnapshot.Child("status").Value?.ToString()?.ToLower() ?? "";

                                if (status == "active")
                                {
                                    FirebaseDatabase.DefaultInstance
                                    .GetReference($"activejobs/{guardId}/{jobId}/status")
                                    .GetValueAsync().ContinueWithOnMainThread(statusTask =>
                                    {
                                        if (statusTask.IsCompletedSuccessfully && statusTask.Result.Exists)
                                        {
                                            string jobStatus = statusTask.Result.Value?.ToString()?.ToLower() ?? "";
                                            if (jobStatus == "assigned")
                                            {
                                                assignJobButton.interactable = false;
                                                statusText.text = "✅ Job already assigned";

                                                // Fetch assignedBy info
                                                dbRef.Child("activejobs").Child(selectedGuardId).Child(selectedJobId).Child("assignedBy")
                                                    .GetValueAsync().ContinueWithOnMainThread(task =>
                                                    {
                                                        if (task.IsCompleted && task.Result.Exists)
                                                        {
                                                            string adminName = task.Result.Child("name").Value?.ToString() ?? "Unknown";
                                                            string adminEmail = task.Result.Child("email").Value?.ToString() ?? "Unknown";

                                                            if (assignedByText != null)
                                                            {
                                                                assignedByText.text = $"Last assigned by:\nAdmin Name: {adminName}\nAdmin Email: {adminEmail}";
                                                            }
                                                        }
                                                        else
                                                        {
                                                            if (assignedByText != null)
                                                                assignedByText.text = "⚠️ Assigned by: Unknown";
                                                        }
                                                    });
                                            }

                                            else
                                            {
                                                assignJobButton.interactable = true;
                                                statusText.text = "✅ Ready to assign job";
                                            }
                                        }
                                        else
                                        {
                                            assignJobButton.interactable = true;
                                            statusText.text = "✅ Ready to assign job";
                                        }
                                    });
                                }
                                else
                                {
                                    assignJobButton.interactable = false;
                                    statusText.text = "❌ Guard is not active";
                                }

                                // ✅ Format detail text
                                string detailText = "";

                                List<string> excludeKeys = new List<string> { "jobid", "guardid", "status" };

                                foreach (var field in profileSnapshot.Children)
                                {
                                    if (excludeKeys.Contains(field.Key.ToLower()))
                                        continue;

                                    if (!field.HasChildren)
                                    {
                                        detailText += $"<b><size=115%>{FormatKey(field.Key)}:</size></b>\n";
                                        detailText += $"<color=#444>{field.Value}</color>\n\n";
                                    }
                                    else
                                    {
                                        detailText += $"\n<b><size=115%>🔹 {FormatKey(field.Key)}:</size></b>\n";

                                        int index = 1;
                                        foreach (var sub in field.Children)
                                        {
                                            if (!sub.HasChildren)
                                            {
                                                detailText += $"<b><size=105%>• {FormatKey(sub.Key)}:</size></b>\n";
                                                detailText += $"<color=#444>{sub.Value}</color>\n\n";
                                            }
                                            else
                                            {
                                                detailText += $"<b><size=105%>▶ Entry {index++} ({FormatKey(sub.Key)}):</size></b>\n";
                                                foreach (var inner in sub.Children)
                                                {
                                                    detailText += $"  <b><size=100%>• {FormatKey(inner.Key)}:</size></b> ";
                                                    detailText += $"<color=#444>{inner.Value}</color>\n";
                                                }
                                                detailText += "\n";
                                            }
                                        }
                                    }
                                }

                                // ✅ Add job data at bottom
                                detailText += "\n<b><size=115%>📌 Job Info:</size></b>\n";
                                detailText += $"<b>• Assignment Details:</b> <color=#444>{assignmentDetails}</color>\n";
                                detailText += $"<b>• Location:</b> <color=#444>{eventLocation}</color>\n";
                                detailText += $"<b>• Postcode:</b> <color=#444>{postcode}</color>\n";
                                detailText += $"<b>• Time Required:</b> <color=#444>{timesRequired}</color>\n";

                                jobDetailsText.text = detailText;
                                applicantDetailPanel.SetActive(true);
                               });
                                ShowGuardBasicProfile(guardId);
                            });
                        });
                    }
                });
            });
    }


    private void AssignJobToGuard()
    {
        string jobId = selectedJobId;
        string guardId = selectedGuardId;
        string adminId = FirebaseAuth.DefaultInstance.CurrentUser.UserId;
        string adminEmail = FirebaseAuth.DefaultInstance.CurrentUser.Email;

        // UI reference
        if (assignedByText != null)
            assignedByText.text = "⏳ Assigning job...";

        // Fetch admin name
        dbRef.Child("adminprofiles").Child(adminId).GetValueAsync().ContinueWithOnMainThread(profileTask =>
        {
            if (profileTask.IsCompleted && profileTask.Result.Exists)
            {
                string adminName = profileTask.Result.Child("name").Value?.ToString() ?? "Unknown";

                string assignmentDetails = selectedJobData.ContainsKey("assignmentDetails") ? selectedJobData["assignmentDetails"].ToString() : "";
                string eventLocation = selectedJobData.ContainsKey("eventLocation") ? selectedJobData["eventLocation"].ToString() : "";
                string postcode = selectedJobData.ContainsKey("postcode") ? selectedJobData["postcode"].ToString() : "";
                string timesRequired = selectedJobData.ContainsKey("timesRequired") ? selectedJobData["timesRequired"].ToString() : "";

                // Save job assignment data
                DatabaseReference guardJobRef = FirebaseDatabase.DefaultInstance
                    .GetReference($"activejobs/{guardId}/{jobId}");

                Dictionary<string, object> jobData = new Dictionary<string, object>
            {
                { "status", "assigned" },
                { "assignedAt", ServerValue.Timestamp },
                { "assignmentDetails", assignmentDetails },
                { "eventLocation", eventLocation },
                { "postcode", postcode },
                { "timesRequired", timesRequired },
                { "assignedBy", new Dictionary<string, object> {
                    { "name", adminName },
                    { "email", adminEmail }
                }}
            };

                guardJobRef.UpdateChildrenAsync(jobData).ContinueWithOnMainThread(task =>
                {
                    if (task.IsCompleted)
                    {
                        statusText.text = "✅ Job assigned to guard.";
                        assignJobButton.interactable = false;

                        if (assignedByText != null)
                            assignedByText.text = $"Last assigned by:\nAdmin Name: {adminName}\nAdmin Email: {adminEmail}";

                        // Push notification trigger data
                        var notifyRef = FirebaseDatabase.DefaultInstance
                            .GetReference("notifications").Push();

                        Dictionary<string, object> notification = new Dictionary<string, object>
                    {
                        { "toGuardId", guardId },
                        { "title", "New Job Assigned" },
                        { "message", "You have been assigned a new job." },
                        { "timestamp", ServerValue.Timestamp },
                        { "jobId", jobId }
                    };

                        notifyRef.SetValueAsync(notification).ContinueWithOnMainThread(notifyTask =>
                        {
                            if (notifyTask.IsCompleted)
                                Debug.Log("📨 Notification trigger saved.");
                            else
                                Debug.LogWarning("⚠️ Failed to trigger notification.");
                        });
                    }
                    else
                    {
                        Debug.LogError("❌ Failed to assign job.");
                        statusText.text = "❌ Error assigning job.";
                    }
                });
            }
            else
            {
                Debug.LogError("❌ Failed to fetch admin profile.");
                if (assignedByText != null)
                    assignedByText.text = "⚠️ Failed to fetch admin details.";
            }
        });
    }




    string FormatKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return "";
        return char.ToUpper(key[0]) + key.Substring(1).Replace("_", " ");
    }

    private IEnumerator LoadProfileImage(string imageUrl)
    {
        if (string.IsNullOrEmpty(imageUrl))
        {
            Debug.LogWarning("⚠️ No profile image URL provided.");
            yield break;
        }

        UnityWebRequest request = UnityWebRequestTexture.GetTexture(imageUrl);
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError($"❌ Failed to load profile image: {request.error}");
        }
        else
        {
            Texture2D texture = DownloadHandlerTexture.GetContent(request);
            profilePicImage.texture = texture;
        }
    }


    private void ClearContainer(Transform container)
    {
        foreach (Transform child in container)
        {
            Destroy(child.gameObject);
        }
    }
    public void ShowGuardBasicProfile(string selectedGuardId)
    {
        Debug.Log("aaaa" + selectedGuardId);
        if (string.IsNullOrEmpty(selectedGuardId))
        {
            Debug.LogWarning("⚠️ No guard selected.");
            return;
        }
        Debug.Log("sss"+ selectedGuardId);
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
    private Button FindButton(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name)
                return child.GetComponent<Button>();
        }
        return null;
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

}

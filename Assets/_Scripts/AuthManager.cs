using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using System;
using System.IO;
using System.Collections;

public class AuthManager : MonoBehaviour
{
    [Header("UI")]
    public TMP_InputField emailInput;
    public TMP_InputField passwordInput;
    public TMP_InputField resetEmailInput;
    public TextMeshProUGUI statusText;
    public TMP_InputField signupemailInput;
    public TMP_InputField signuppasswordInput;
    public TMP_InputField signupnameInput;
    public TMP_InputField signupphoneInput;
    private FirebaseAuth auth;
    private DatabaseReference dbReference;
    public GameObject AdminDashboard; // Assign this in the Unity Editor
    private string logFilePath;
    private bool firebaseInitialized = false;
    void Awake()
    {
        logFilePath = Application.persistentDataPath + "/log.txt";
        Application.logMessageReceived += HandleLog;
    }
    void Start()
    {
        Firebase.FirebaseApp.LogLevel = LogLevel.Debug;
        StartCoroutine(RetryInitializeFirebase());
    }
    IEnumerator RetryInitializeFirebase()
    {
        while (!firebaseInitialized)
        {
            //ShowStatusMessage("Initializing Firebase...");
            Debug.Log("⏳ Attempting Firebase Initialization...");
            var checkTask = FirebaseApp.CheckAndFixDependenciesAsync();
            yield return new WaitUntil(() => checkTask.IsCompleted);

            if (checkTask.IsFaulted)
            {
                //statusText.text = "Dependency check failed ❌ Retrying...";
                Debug.LogError("❌ Firebase CheckAndFixDependenciesAsync() failed: " + checkTask.Exception);
                yield return new WaitForSeconds(3f);
                continue;
            }

            var dependencyStatus = checkTask.Result;
            Debug.Log("Dependency Status: " + dependencyStatus);

            if (dependencyStatus != DependencyStatus.Available)
            {
                //statusText.text = $"Firebase init failed: {dependencyStatus} ❌ Retrying...";
                Debug.LogError("Firebase dependencies not available: " + dependencyStatus);
                yield return new WaitForSeconds(3f);
                continue;
            }

            // ✅ Firebase dependencies are ready
            FirebaseApp app = FirebaseApp.DefaultInstance;

            //Debug.Log("DatabaseUrl before: " + app.Options.DatabaseUrl);
            if (string.IsNullOrEmpty(app.Options.DatabaseUrl?.ToString()))
            {
                app.Options.DatabaseUrl = new Uri("https://guard-app-24dca-default-rtdb.firebaseio.com/");
            }
            //Debug.Log("DatabaseUrl after: " + app.Options.DatabaseUrl);

            auth = FirebaseAuth.DefaultInstance;
            dbReference = FirebaseDatabase.DefaultInstance.RootReference;

            firebaseInitialized = true;
            //statusText.text = "Firebase Initialized ✔️";

            FirebaseUser user = auth.CurrentUser;

            if (user != null)
            {
                var reloadTask = user.ReloadAsync();
                yield return new WaitUntil(() => reloadTask.IsCompleted);

                if (reloadTask.IsFaulted)
                {
                    //statusText.text = "Failed to refresh user session ❌";
                    Debug.LogError("User reload failed: " + reloadTask.Exception);
                    yield break;
                }

                string uid = user.UserId;
                Debug.Log("👤 Current User UID: " + uid);

                // 🔍 Check if user exists in adminprofiles
                var adminTask = dbReference.Child("adminprofiles").Child(uid).GetValueAsync();
                yield return new WaitUntil(() => adminTask.IsCompleted);

                if (adminTask.IsFaulted)
                {
                    ShowStatusMessage("Admin profile fetch failed");
                    //statusText.text = "Admin profile fetch failed";
                    Debug.LogError("Failed to get admin profile: " + adminTask.Exception);
                    yield break;
                }

                if (adminTask.Result.Exists)
                {
                    // ✅ Bypass email verification for specific admin
                    if (user.Email != "admin@admin.com" && !user.IsEmailVerified)
                    {
                        ShowStatusMessage($"Auto Sign-In Blocked: {user.Email} (Unverified ❌)");
                        //statusText.text = $"Auto Sign-In Blocked: {user.Email} (Unverified ❌)";
                        Debug.Log("User is signed in but not verified.");
                        yield break;
                    }
                    ShowStatusMessage($"Auto Sign-In {user.Email}");
                    //statusText.text = $"Auto Sign-In: {user.Email}";
                    AdminDashboard.SetActive(true);
                    FindObjectOfType<AdminSOSPanel>()?.showSosPopup();
                }
                else
                {
                    //statusText.text = "Admin profile not found";
                    ShowStatusMessage("Admin profile not found");
                    Debug.LogWarning($"No entry in /adminprofiles/{uid}");
                }
            }
            else
            {
                Debug.Log("No user is currently signed in.");
            }
        }
    }

    void HandleLog(string logString, string stackTrace, LogType type)
    {
        File.AppendAllText(logFilePath, $"[{type}] {logString}\n{stackTrace}\n");
    }


    public void OnQuitClicked()
    {
        Debug.Log("🚪 Quit button pressed. Exiting app...");
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }





    public void OnSignUpClicked()
    {
        string email = signupemailInput.text.Trim();
        string password = signuppasswordInput.text.Trim();
        string name = signupnameInput.text.Trim();
        string phoneNumber = signupphoneInput.text.Trim();
        auth.CreateUserWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                ShowStatusMessage("Sign Up Failed");
                //statusText.text = "Sign Up Failed" /*+ task.Exception?.Message*/;
                Debug.LogWarning("Sign Up Failed: " + task.Exception);
                return;
            }

            FirebaseUser newUser = task.Result.User;
            ShowStatusMessage("Sign Up Success");
            //statusText.text = "Sign Up Success ✅: " + newUser.Email;

            SendEmailVerification();
            SaveUserToDatabase(newUser, name, phoneNumber);

            StartCoroutine(CheckEmailVerificationRoutine());
        });
    }

    IEnumerator CheckEmailVerificationRoutine()
    {
        FirebaseUser user = auth.CurrentUser;

        while (user != null && !user.IsEmailVerified)
        {
            yield return new WaitForSeconds(3f);

            var reloadTask = user.ReloadAsync();
            yield return new WaitUntil(() => reloadTask.IsCompleted);

            if (reloadTask.IsFaulted || reloadTask.IsCanceled)
            {
                Debug.LogWarning("Error while checking email verification: " + reloadTask.Exception);
                //statusText.text = "Error checking verification";
                ShowStatusMessage("Error checking verification");
            }
            else
            {
                if (user.IsEmailVerified)
                {
                    ShowStatusMessage($"Email Verified {user.Email}\nAuto sign-in complete!");
                    //statusText.text = $"Email Verified {user.Email}\nAuto sign-in complete!";
                    Debug.Log("admin email verified.");
                    AdminDashboard.SetActive(true); // ✅ Enable dashboard
                    FindObjectOfType<AdminSOSPanel>()?.showSosPopup();
                    // 🔒 Optional: proceed to next scene or unlock content
                    // SceneManager.LoadScene("MainScene");
                    yield break;
                }
                else
                {
                    ShowStatusMessage($"Waiting for email verification ({user.Email})");
                    //statusText.text = $"Waiting for email verification ({user.Email})";
                }
            }
        }
    }


    private void SaveUserToDatabase(FirebaseUser user, string name, string phoneNumber)
    {
        string userId = user.UserId;

        AdminProfileData userData = new AdminProfileData
        {
            email = user.Email,
            name = name,
            phoneNumber = phoneNumber,
            role = "Admin"
        };

        string json = JsonUtility.ToJson(userData);

        dbReference.Child("adminprofiles").Child(userId).SetRawJsonValueAsync(json).ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted)
            {
                ShowStatusMessage("Admin profile saved to database");
                //statusText.text += "Admin profile saved to database";
            }
            else
            {
                ShowStatusMessage("Failed to save admin profile");
                //statusText.text += "Failed to save admin profile";
                Debug.LogError("Failed to save admin profile: " + task.Exception);
            }
        });
    }



    public void OnSignInClicked()
    {
        string email = emailInput.text;
        string password = passwordInput.text;


        auth.SignInWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                ShowStatusMessage("Sign In Failed");
                //statusText.text = "Sign In Failed" /*+ task.Exception?.Message*/;
                Debug.LogWarning("Sign In Failed: " + task.Exception);
                return;
            }

            FirebaseUser signedInUser = task.Result.User;

            signedInUser.ReloadAsync().ContinueWithOnMainThread(reloadTask =>
            {
                if (!reloadTask.IsCompleted)
                {
                    ShowStatusMessage("User reload failed");
                    //statusText.text = "User reload failed";
                    Debug.LogError("User reload failed: " + reloadTask.Exception);
                    return;
                }

                string uid = signedInUser.UserId;

                if (signedInUser.Email == "admin@admin.com")
                {
                    // ✅ Admin override – skip email verification
                    Debug.Log("Admin logged in (override email verification)");
                    ShowStatusMessage("Admin Login Success");
                    //statusText.text = "Admin Login Success";
                    AdminDashboard.SetActive(true); // or load Admin scene
                    FindObjectOfType<AdminSOSPanel>()?.showSosPopup();
                }
                else if (signedInUser.IsEmailVerified)
                {
                    // ✅ Normal user – check role
                    dbReference.Child("users").Child(uid).Child("role").GetValueAsync().ContinueWithOnMainThread(roleTask =>
                    {
                        if (roleTask.IsCompleted && roleTask.Result.Exists)
                        {
                            string role = roleTask.Result.Value.ToString();
                            Debug.Log("User Role: " + role);

                            if (role == "admin")
                            {
                                ShowStatusMessage($"Sign In Success {signedInUser.Email}");
                                //statusText.text = $"Sign In Success {signedInUser.Email}";
                                AdminDashboard.SetActive(true); // or load Admin scene
                                FindObjectOfType<AdminSOSPanel>()?.showSosPopup();
                            }
                            else if (role == "client")
                            {
                                ShowStatusMessage($"Sign In Success {signedInUser.Email}");
                                AdminDashboard.SetActive(true); // or load User scene
                                FindObjectOfType<AdminSOSPanel>()?.showSosPopup();
                            }
                            else
                            {
                                Debug.LogWarning("Unrecognized role for user: " + role);
                            }
                        }
                        else
                        {
                            Debug.LogWarning("Role not found for user in database.");
                        }
                    });
                }
                else
                {
                    ShowStatusMessage("Please verify your email address before signing in.");
                    Debug.Log("User email is not verified after reload.");
                }
            });
        });
    }
    public void OnSignOutClicked()
    {
        if (auth.CurrentUser != null)
        {
            string userEmail = auth.CurrentUser.Email;
            auth.SignOut();
            ShowStatusMessage($"Signed out: {userEmail}");
            //statusText.text = $"Signed out: {userEmail}";
            AdminDashboard.SetActive(false);
            FindObjectOfType<AdminSOSPanel>()?.OnLogout();
        }
        else
        {
            ShowStatusMessage("No user is currently signed in");
            //////statusText.text = "No user is currently signed in.";
        }
    }
    private void ShowStatusMessage(string message)
    {
        if (statusText == null) return;

        // Set text
        statusText.text = message;

        // Enable parent object
        if (statusText.transform.parent != null)
        {
            statusText.transform.parent.gameObject.SetActive(true);
        }

        // Auto-hide after 3 seconds
        CancelInvoke(nameof(HideStatusParent)); // in case multiple calls overlap
        Invoke(nameof(HideStatusParent), 2f);
    }

    private void HideStatusParent()
    {
        if (statusText != null && statusText.transform.parent != null)
        {
            statusText.transform.parent.gameObject.SetActive(false);
        }
    }

    public void SendEmailVerification()
    {
        StartCoroutine(SendEmailForVerificationAsync());
    }

    IEnumerator SendEmailForVerificationAsync()
    {
        FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;
        if (user != null)
        {
            var sendEmailTask = user.SendEmailVerificationAsync();
            yield return new WaitUntil(() => sendEmailTask.IsCompleted);

            if (sendEmailTask.Exception != null)
            {
                FirebaseException firebaseException = sendEmailTask.Exception.GetBaseException() as FirebaseException;
                AuthError error = (AuthError)firebaseException.ErrorCode;

                switch (error)
                {
                    case AuthError.None:
                        break;
                    case AuthError.Unimplemented:
                        break;
                    case AuthError.Failure:
                        break;
                    case AuthError.InvalidCustomToken:
                        break;
                    case AuthError.CustomTokenMismatch:
                        break;
                    case AuthError.InvalidCredential:
                        break;
                    case AuthError.UserDisabled:
                        break;
                    case AuthError.AccountExistsWithDifferentCredentials:
                        break;
                    case AuthError.OperationNotAllowed:
                        break;
                    case AuthError.EmailAlreadyInUse:
                        break;
                    case AuthError.RequiresRecentLogin:
                        break;
                    case AuthError.CredentialAlreadyInUse:
                        break;
                    case AuthError.InvalidEmail:
                        break;
                    case AuthError.WrongPassword:
                        break;
                    case AuthError.TooManyRequests:
                        break;
                    case AuthError.UserNotFound:
                        break;
                    case AuthError.ProviderAlreadyLinked:
                        break;
                    case AuthError.NoSuchProvider:
                        break;
                    case AuthError.InvalidUserToken:
                        break;
                    case AuthError.UserTokenExpired:
                        break;
                    case AuthError.NetworkRequestFailed:
                        break;
                    case AuthError.InvalidApiKey:
                        break;
                    case AuthError.AppNotAuthorized:
                        break;
                    case AuthError.UserMismatch:
                        break;
                    case AuthError.WeakPassword:
                        break;
                    case AuthError.NoSignedInUser:
                        break;
                    case AuthError.ApiNotAvailable:
                        break;
                    case AuthError.ExpiredActionCode:
                        break;
                    case AuthError.InvalidActionCode:
                        break;
                    case AuthError.InvalidMessagePayload:
                        break;
                    case AuthError.InvalidPhoneNumber:
                        break;
                    case AuthError.MissingPhoneNumber:
                        break;
                    case AuthError.InvalidRecipientEmail:
                        break;
                    case AuthError.InvalidSender:
                        break;
                    case AuthError.InvalidVerificationCode:
                        break;
                    case AuthError.InvalidVerificationId:
                        break;
                    case AuthError.MissingVerificationCode:
                        break;
                    case AuthError.MissingVerificationId:
                        break;
                    case AuthError.MissingEmail:
                        break;
                    case AuthError.MissingPassword:
                        break;
                    case AuthError.QuotaExceeded:
                        break;
                    case AuthError.RetryPhoneAuth:
                        break;
                    case AuthError.SessionExpired:
                        break;
                    case AuthError.AppNotVerified:
                        break;
                    case AuthError.AppVerificationFailed:
                        break;
                    case AuthError.CaptchaCheckFailed:
                        break;
                    case AuthError.InvalidAppCredential:
                        break;
                    case AuthError.MissingAppCredential:
                        break;
                    case AuthError.InvalidClientId:
                        break;
                    case AuthError.InvalidContinueUri:
                        break;
                    case AuthError.MissingContinueUri:
                        break;
                    case AuthError.KeychainError:
                        break;
                    case AuthError.MissingAppToken:
                        break;
                    case AuthError.MissingIosBundleId:
                        break;
                    case AuthError.NotificationNotForwarded:
                        break;
                    case AuthError.UnauthorizedDomain:
                        break;
                    case AuthError.WebContextAlreadyPresented:
                        break;
                    case AuthError.WebContextCancelled:
                        break;
                    case AuthError.DynamicLinkNotActivated:
                        break;
                    case AuthError.Cancelled:
                        break;
                    case AuthError.InvalidProviderId:
                        break;
                    case AuthError.WebInternalError:
                        break;
                    case AuthError.WebStorateUnsupported:
                        break;
                    case AuthError.TenantIdMismatch:
                        break;
                    case AuthError.UnsupportedTenantOperation:
                        break;
                    case AuthError.InvalidLinkDomain:
                        break;
                    case AuthError.RejectedCredential:
                        break;
                    case AuthError.PhoneNumberNotFound:
                        break;
                    case AuthError.InvalidTenantId:
                        break;
                    case AuthError.MissingClientIdentifier:
                        break;
                    case AuthError.MissingMultiFactorSession:
                        break;
                    case AuthError.MissingMultiFactorInfo:
                        break;
                    case AuthError.InvalidMultiFactorSession:
                        break;
                    case AuthError.MultiFactorInfoNotFound:
                        break;
                    case AuthError.AdminRestrictedOperation:
                        break;
                    case AuthError.UnverifiedEmail:
                        break;
                    case AuthError.SecondFactorAlreadyEnrolled:
                        break;
                    case AuthError.MaximumSecondFactorCountExceeded:
                        break;
                    case AuthError.UnsupportedFirstFactor:
                        break;
                    case AuthError.EmailChangeNeedsVerification:
                        break;
                    default:
                        break;
                }
            }
            else
            {
                statusText.text += "Verification email sent. Please check your inbox or spam folder.";
            }
        }
    }

    public void OnResetPasswordClicked()
    {
        string resetEmail = resetEmailInput.text.Trim();

        if (string.IsNullOrEmpty(resetEmail))
        {
            ShowStatusMessage("Enter your email to reset password");
            //statusText.text = "Enter your email to reset password.";
            return;
        }

        auth.SendPasswordResetEmailAsync(resetEmail).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                ShowStatusMessage("Reset Failed");
                //statusText.text = "Reset Failed";
                Debug.LogWarning("Password reset failed: " + task.Exception);
                return;
            }
            ShowStatusMessage("Reset Email Sent. Please check your inbox");
            //statusText.text = "Reset Email Sent. Please check your inbox.";
            Debug.Log("Password reset email sent successfully.");
        });
    }

}

[System.Serializable]
public class AdminProfileData
{
    public string email;
    public string name;
    public string phoneNumber;
    public string role;
}



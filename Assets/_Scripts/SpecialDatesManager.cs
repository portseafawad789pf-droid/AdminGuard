using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Firebase;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections.Generic;

public class SpecialDatesManager : MonoBehaviour
{
    [Header("UI References")]
    public TMP_InputField dateInputField;   // Input field for typing date (shared)
    public Button addButton;                // Add button (shared)
    public Button confirmButton;            // Confirm button (save to Firebase)
    public Transform prefabContainer;       // Vertical Layout Group container
    public GameObject datePrefab;           // Prefab (with TMP_Text + RemoveButton)

    private DatabaseReference dbRef;
    private HashSet<string> addedDates = new HashSet<string>();   // dates currently shown in UI
    private HashSet<string> removedDates = new HashSet<string>(); // dates user removed this session

    private void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        addButton.onClick.AddListener(OnAddClicked);
        confirmButton.onClick.AddListener(OnConfirmClicked);
    }

    // ---------------- Load existing ----------------
    public void LoadExistingDatesFromDb()
    {
        // Clear any UI / state (safety)
        ClearAllPrefabs();
        addedDates.Clear();
        removedDates.Clear();

        dbRef.Child("specialdates").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError("Failed to load specialdates: " + task.Exception);
                return;
            }

            DataSnapshot snap = task.Result;
            if (snap != null && snap.Exists)
            {
                foreach (DataSnapshot child in snap.Children)
                {
                    string dateKey = child.Key; // key is the date string e.g. "2025-10-01"
                    // instantiate prefab for this date and mark as added
                    CreateDatePrefab(dateKey, fromDb: true);
                }
            }
            else
            {
                // No existing specialdates — start with empty UI (optional: instantiate none)
                Debug.Log("No specialdates found in DB.");
            }
        });
    }

    // ---------------- Add (from input field) ----------------
    private void OnAddClicked()
    {
        string dateValue = dateInputField.text.Trim();
        if (string.IsNullOrEmpty(dateValue))
        {
            Debug.LogWarning("Date field is empty!");
            return;
        }

        // sanitize or validate date format if you want (recommended)
        // e.g. ensure format YYYY-MM-DD here

        if (addedDates.Contains(dateValue))
        {
            Debug.LogWarning("Date already added in UI.");
            dateInputField.text = "";
            return;
        }

        // If user had previously removed this date this session, undo the removal
        if (removedDates.Contains(dateValue))
            removedDates.Remove(dateValue);

        CreateDatePrefab(dateValue, fromDb: false);
        dateInputField.text = "";
    }

    // ---------------- Create prefab helper ----------------
    private void CreateDatePrefab(string dateValue, bool fromDb)
    {
        // Avoid duplicate UI prefabs
        if (addedDates.Contains(dateValue))
            return;

        GameObject newPrefab = Instantiate(datePrefab, prefabContainer);

        // set TMP_Text
        TMP_Text dateText = newPrefab.GetComponentInChildren<TMP_Text>(true);
        if (dateText != null) dateText.text = dateValue;

        // find Remove button (assumes only one button child in prefab)
        Button removeBtn = newPrefab.GetComponentInChildren<Button>(true);
        if (removeBtn != null)
        {
            // capture local copies for closure safety
            string capturedDate = dateValue;
            GameObject capturedPrefab = newPrefab;

            removeBtn.onClick.AddListener(() =>
            {
                // remove from UI state and track as removed for DB update
                bool wasInAdded = addedDates.Remove(capturedDate);
                // if the date was loaded from DB or was previously saved, we add to removedDates
                // Mark for deletion regardless; Update will safely ignore keys that don't exist.
                removedDates.Add(capturedDate);

                Destroy(capturedPrefab);
            });
        }

        // track in addedDates
        addedDates.Add(dateValue);

        // If this was loaded from DB, ensure it's not in removedDates (safety)
        if (fromDb && removedDates.Contains(dateValue))
            removedDates.Remove(dateValue);
    }

    // ---------------- Confirm & Save ----------------
    private void OnConfirmClicked()
    {
        // Nothing to do
        if (addedDates.Count == 0 && removedDates.Count == 0)
        {
            Debug.LogWarning("No changes to save.");
            return;
        }

        // Build single updates dictionary:
        // - set each addedDate => true
        // - set each removedDate => null  (deletes key)
        Dictionary<string, object> updates = new Dictionary<string, object>();

        foreach (string d in addedDates)
        {
            // if the date was also in removedDates (rare), we'll overwrite later when processing removedDates.
            updates[d] = true;
        }

        foreach (string d in removedDates)
        {
            updates[d] = null; // mark for deletion
        }

        dbRef.Child("specialdates").UpdateChildrenAsync(updates).ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted)
            {
                Debug.Log("✅ specialdates updated: adds/updates and deletions applied.");

                // After successful save, it's a good idea to refresh local state from DB
                // so UI + local sets accurately reflect DB (optional but recommended)
                LoadExistingDatesFromDb();
            }
            else
            {
                Debug.LogError("❌ Failed to update specialdates: " + task.Exception);
            }
        });
    }

    // ---------------- Helpers ----------------
    private void ClearAllPrefabs()
    {
        for (int i = prefabContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(prefabContainer.GetChild(i).gameObject);
        }
    }
}

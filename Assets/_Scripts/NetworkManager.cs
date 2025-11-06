using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections;
using System.Collections.Generic;
using Photon.Voice.Unity;

public class NetworkManagerTMP : MonoBehaviourPunCallbacks
{
    [Header("UI")]
    public TMP_Dropdown guardDropdown;
    public Button callButton;
    public Button endCallButton;

    [Header("Prefabs")]
    public GameObject PrefabPlayer;

    [Header("Voice")]
    public VoiceConnection voiceConnection; // attach PhotonVoiceNetwork or VoiceConnection

    private DatabaseReference dbRef;
    private Dictionary<string, string> guardIdMap = new();
    private string selectedGuardId = "";
    private bool isGuardSelected = false;
    private bool isCalling = false;
    private Coroutine callStatusCheckRoutine;

    void Start()
    {
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;
        callButton.interactable = false;
        endCallButton.interactable = false;

        LoadGuardsFromFirebase();

        callButton.onClick.AddListener(OnCallButtonClicked);
        endCallButton.onClick.AddListener(EndCall);
    }

    private void LoadGuardsFromFirebase()
    {
        Debug.Log("Fetching guard list...");
        dbRef.Child("guardusers").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || !task.Result.Exists)
            {
                Debug.LogError("❌ Failed to fetch guards or none exist!");
                return;
            }

            guardIdMap.Clear();
            guardDropdown.ClearOptions();
            List<string> guardNames = new() { "Select Guard" };

            foreach (var guardSnap in task.Result.Children)
            {
                string guardId = guardSnap.Key;
                string guardName = guardSnap.Child("name").Value?.ToString() ?? guardId;
                guardIdMap[guardName] = guardId;
                guardNames.Add(guardName);
            }

            guardDropdown.AddOptions(guardNames);
            callButton.interactable = true;

            guardDropdown.onValueChanged.AddListener(index =>
            {
                if (index == 0)
                {
                    isGuardSelected = false;
                    selectedGuardId = "";
                    return;
                }

                string guardName = guardDropdown.options[index].text;
                selectedGuardId = guardIdMap[guardName];
                isGuardSelected = true;
                Debug.Log($"✅ Selected Guard: {guardName} ({selectedGuardId})");
            });

            guardDropdown.value = 0;
        });
    }

    private void OnCallButtonClicked()
    {
        if (!isGuardSelected || string.IsNullOrEmpty(selectedGuardId))
        {
            Debug.LogWarning("⚠️ Please select a guard first!");
            return;
        }

        if (isCalling)
        {
            Debug.LogWarning("⚠️ Already calling someone!");
            return;
        }

        isCalling = true;
        endCallButton.interactable = true;
        Debug.Log($"📞 Calling guard: {selectedGuardId}");

        var guardRef = dbRef.Child("guardusers").Child(selectedGuardId);
        guardRef.Child("call_status").SetValueAsync("calling");
        guardRef.Child("incoming_call").SetValueAsync(true);

        // Start checking every 5 sec
        if (callStatusCheckRoutine != null)
            StopCoroutine(callStatusCheckRoutine);
        callStatusCheckRoutine = StartCoroutine(CheckCallStatusRoutine());
    }

    private IEnumerator CheckCallStatusRoutine()
    {
        while (isCalling)
        {
            yield return new WaitForSeconds(5f);
            CheckCallStatus();
        }
    }

    private void CheckCallStatus()
    {
        dbRef.Child("guardusers").Child(selectedGuardId).Child("call_status").GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || !task.Result.Exists) return;

            string status = task.Result.Value?.ToString() ?? "";

            switch (status)
            {
                case "accepted":
                    Debug.Log("✅ Guard accepted the call! Connecting to Photon...");
                    // stop polling before connecting
                    if (callStatusCheckRoutine != null)
                    {
                        StopCoroutine(callStatusCheckRoutine);
                        callStatusCheckRoutine = null;
                    }
                    PhotonNetwork.ConnectUsingSettings();
                    break;
                case "rejected":
                    Debug.Log("❌ Guard rejected the call.");
                    isCalling = false;
                    if (callStatusCheckRoutine != null)
                    {
                        StopCoroutine(callStatusCheckRoutine);
                        callStatusCheckRoutine = null;
                    }
                    break;
                case "ended":
                    Debug.Log("🏁 Guard ended the call.");
                    // End local call state as well
                    EndCall();
                    break;
            }
        });
    }

    public override void OnConnectedToMaster()
    {
        Debug.Log("🔗 Connected to Photon Master Server");
        PhotonNetwork.JoinLobby();
    }

    public override void OnJoinedLobby()
    {
        Debug.Log($"🧩 Joined Lobby, joining/creating room for guard ID: {selectedGuardId}");
        RoomOptions opts = new() { MaxPlayers = 10 };
        PhotonNetwork.JoinOrCreateRoom(selectedGuardId, opts, TypedLobby.Default);
    }

    public override void OnJoinedRoom()
    {
        Debug.Log($"🎯 Joined Room: {PhotonNetwork.CurrentRoom.Name}");
        PhotonNetwork.Instantiate(PrefabPlayer.name, Vector3.zero, Quaternion.identity);

        // ✅ Connect voice
        if (voiceConnection != null && !voiceConnection.Client.IsConnected)
        {
            Debug.Log("🎙️ Connecting Photon Voice...");
            voiceConnection.ConnectUsingSettings();
        }
        else
        {
            Debug.LogWarning("⚠️ VoiceConnection is null or/or already connected.");
        }

        CheckRoomStatus();
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log($"👥 Player joined: {newPlayer.NickName} (Actor:{newPlayer.ActorNumber})");
        CheckRoomStatus();
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log($"🚪 Player left: {otherPlayer.NickName} (Actor:{otherPlayer.ActorNumber})");
        CheckRoomStatus();
    }

    // <---- ADDED: CheckRoomStatus implementation ---->
    private void CheckRoomStatus()
    {
        if (PhotonNetwork.CurrentRoom == null)
        {
            Debug.Log("⚠️ No current Photon room.");
            return;
        }

        int count = PhotonNetwork.CurrentRoom.PlayerCount;
        Debug.Log($"👥 Total players in room '{PhotonNetwork.CurrentRoom.Name}': {count}");

        foreach (var p in PhotonNetwork.PlayerList)
        {
            // Log NickName (may be empty) and ActorNumber (unique per client in room)
            Debug.Log($"- Player: NickName='{p.NickName}' | ActorNumber={p.ActorNumber} | UserId='{p.UserId}'");
        }

        // Extra check: if there are 2 players, chances are admin+guard are both present
        if (count >= 2)
        {
            Debug.Log("✅ Both participants likely in the same room (>=2 players).");
        }
        else
        {
            Debug.Log("⚠️ Waiting for other participant to join.");
        }
    }
    // <---- end CheckRoomStatus ---->

    public void EndCall()
    {
        if (!isCalling)
        {
            Debug.Log("No active call to end.");
            return;
        }

        Debug.Log("📞 Ending call...");

        if (callStatusCheckRoutine != null)
        {
            StopCoroutine(callStatusCheckRoutine);
            callStatusCheckRoutine = null;
        }

        if (PhotonNetwork.InRoom)
        {
            PhotonNetwork.LeaveRoom();
            Debug.Log("🔚 Left Photon room.");
        }

        if (PhotonNetwork.IsConnected)
        {
            PhotonNetwork.Disconnect();
            Debug.Log("🛑 Disconnected from Photon server.");
        }

        if (voiceConnection != null && voiceConnection.Client.IsConnected)
        {
            voiceConnection.Client.Disconnect();
            Debug.Log("🎙️ Disconnected from Photon Voice.");
        }

        if (!string.IsNullOrEmpty(selectedGuardId))
        {
            dbRef.Child("guardusers").Child(selectedGuardId).Child("call_status").SetValueAsync("ended");
            dbRef.Child("guardusers").Child(selectedGuardId).Child("incoming_call").SetValueAsync(false);
        }

        isCalling = false;
        endCallButton.interactable = false;
        Debug.Log("✅ Call fully ended.");
    }
}

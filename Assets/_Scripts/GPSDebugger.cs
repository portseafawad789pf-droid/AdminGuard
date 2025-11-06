using UnityEngine;
using System.Collections;
using UnityEngine.UI;

#if UNITY_ANDROID
using UnityEngine.Android;
#endif

public class GPSDebugger : MonoBehaviour
{
    public Text gpsDebugText;                // 👈 Assign in Inspector
    public Button openInMapsButton;          // 👈 Assign your UI Button here
    public float updateInterval = 10f;

    private float currentLatitude;
    private float currentLongitude;

    void Start()
    {
        if (openInMapsButton != null)
            openInMapsButton.onClick.AddListener(OpenLocationInMaps);

        StartCoroutine(StartLocationService());
    }

    IEnumerator StartLocationService()
    {
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
        {
            Permission.RequestUserPermission(Permission.FineLocation);
            yield return new WaitForSeconds(2f);
        }
#endif

        if (!Input.location.isEnabledByUser)
        {
            LogToText("GPS not enabled by user.");
            yield break;
        }

        Input.location.Start();

        int maxWait = 20;
        while (Input.location.status == LocationServiceStatus.Initializing && maxWait > 0)
        {
            yield return new WaitForSeconds(1);
            maxWait--;
        }

        if (maxWait <= 0)
        {
            LogToText("GPS initialization timed out.");
            yield break;
        }

        if (Input.location.status == LocationServiceStatus.Failed)
        {
            LogToText("Unable to determine device location.");
            yield break;
        }
        else
        {
            LogToText("📍 GPS Started Successfully.");
            StartCoroutine(DebugLocationLoop());
        }
    }

    IEnumerator DebugLocationLoop()
    {
        while (true)
        {
            var data = Input.location.lastData;
            currentLatitude = data.latitude;
            currentLongitude = data.longitude;

            string log = $"📍\nLat: {currentLatitude}\nLng: {currentLongitude}\nAccuracy: {data.horizontalAccuracy}\nTime: {data.timestamp}";
            LogToText(log);

            yield return new WaitForSeconds(updateInterval);
        }
    }

    void LogToText(string message)
    {
        if (gpsDebugText != null)
            gpsDebugText.text = message;

        Debug.Log(message);
    }

    public void OpenLocationInMaps()
    {
        string url = $"https://www.google.com/maps?q={currentLatitude},{currentLongitude}";
        Application.OpenURL(url);
    }
}

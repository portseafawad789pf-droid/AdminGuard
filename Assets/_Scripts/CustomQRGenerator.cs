using UnityEngine;
using Firebase.Auth;
using Firebase.Database;
using ZXing;
using ZXing.QrCode;
using UnityEngine.UI;
using System.Threading.Tasks;
using System.IO;
using ZXing.Unity;

public class QRCodeGenerator : MonoBehaviour
{
    public string websiteURL = "https://portseagames.com/tracksc/?userID="; // Modified to store userID
    private FirebaseAuth auth;
    public RawImage qrCodeImage; // UI Image to display QR Code

    public void LoginStart()
    {
        auth = FirebaseAuth.DefaultInstance;
        GenerateQRCodeWithUserID();
    }

    void GenerateQRCodeWithUserID()
    {
        if (auth.CurrentUser == null)
        {
            Debug.LogError("User is not logged in!");
            return;
        }

        string userId = auth.CurrentUser.UserId; // Fetch only userID
        string fullURL = websiteURL + userId; // Append userID to URL
        Debug.Log("Generated QR Code URL: " + fullURL);

        GenerateQRCode(fullURL);
    }

    void GenerateQRCode(string qrText)
    {
        var qrWriter = new BarcodeWriter
        {
            Format = BarcodeFormat.QR_CODE,
            Options = new QrCodeEncodingOptions
            {
                Width = 256,
                Height = 256
            }
        };

        Texture2D qrTexture = new Texture2D(256, 256);
        var colorImage = qrWriter.Write(qrText);
        qrTexture.SetPixels32(colorImage.Pixels);
        qrTexture.Apply();

        qrCodeImage.texture = qrTexture;
        qrCodeImage.gameObject.SetActive(true); // Display the QR Code in UI
        Debug.Log("QR Code displayed successfully.");
    }
    // ✅ Show the QR code in the UI
    public void ShowQRCode()
    {

    }
}

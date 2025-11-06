using System.IO;
using UnityEngine;

public class ExportTxt : MonoBehaviour
{
    public void SaveAsTxt()
    {
        string textContent = "Hello, this is my exported text from Unity!";

        string path = Path.Combine(Application.persistentDataPath, "exported_text.txt");

        File.WriteAllText(path, textContent);
        Debug.Log($"✅ TXT file saved at: {path}");
    }
}

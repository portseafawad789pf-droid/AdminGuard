using UnityEngine;
using iTextSharp.text;
using iTextSharp.text.pdf;
using System.IO;
using TMPro;

public class PDFTest : MonoBehaviour
{
    [Header("UI Reference")]
    public TextMeshProUGUI debugText; // Assign in Inspector

    void Start()
    {
        // ✅ Save to Desktop (easily accessible on Windows)
        string desktopPath = System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop);
        string path = Path.Combine(desktopPath, "test_output.pdf");

        // ✅ Create PDF
        Document doc = new Document();
        PdfWriter.GetInstance(doc, new FileStream(path, FileMode.Create));
        doc.Open();
        doc.Add(new Paragraph("Hello, this is a test PDF from Unity!"));
        doc.Close();

        // ✅ Debug path in Console
        Debug.Log("✅ PDF created at: " + path);

        // ✅ Show path in TextMeshPro UI
        if (debugText != null)
            debugText.text = "📄 PDF created at:\n" + path;
    }
}

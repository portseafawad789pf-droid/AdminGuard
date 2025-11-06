using UnityEngine;
using TMPro;

public class SubcontractorRowUI : MonoBehaviour
{
    [Header("Text References (UI)")]
    public TextMeshProUGUI assignmentText;
    public TextMeshProUGUI guardText;
    public TextMeshProUGUI dateText;
    public TextMeshProUGUI weekdayText; // 🆕 New column
    public TextMeshProUGUI checkInText;
    public TextMeshProUGUI checkOutText;
    public TextMeshProUGUI workedText;
    public TextMeshProUGUI breakText;
    public TextMeshProUGUI rateText;
    public TextMeshProUGUI travelText;
    public TextMeshProUGUI totalText;

    public void Setup(
        string assignment,
        string guardName,
        string date,
        string weekday, // 🆕
        string checkIn,
        string checkOut,
        string workedHours,
        double breakTime,
        double payableRate,
        double travelAllowance,
        double totalPay,
        bool isHeader = false
    )
    {
        if (isHeader)
        {
            assignmentText.text = "<b>Assignment</b>";
            guardText.text = "<b>Guard</b>";
            dateText.text = "<b>Date</b>";
            weekdayText.text = "<b>Day</b>"; // 🆕
            checkInText.text = "<b>In</b>";
            checkOutText.text = "<b>Out</b>";
            workedText.text = "<b>Worked</b>";
            breakText.text = "<b>Break</b>";
            rateText.text = "<b>Rate</b>";
            travelText.text = "<b>Travel</b>";
            totalText.text = "<b>Total Pay</b>";
            return;
        }

        assignmentText.text = assignment;
        guardText.text = guardName;
        dateText.text = date;
        weekdayText.text = weekday; // 🆕
        checkInText.text = checkIn;
        checkOutText.text = checkOut;
        workedText.text = workedHours;
        breakText.text = $"{breakTime:F2}";
        rateText.text = $"£{payableRate:F2}";
        travelText.text = $"£{travelAllowance:F2}";
        totalText.text = $"£{totalPay:F2}";
    }
}

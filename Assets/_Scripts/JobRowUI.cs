using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

public class JobRowUI : MonoBehaviour
{
    [Header("Job Info")]
    public TextMeshProUGUI assignmentText;
    public TextMeshProUGUI rateText;
    //public TextMeshProUGUI breakTimeText;
    public TextMeshProUGUI travelAllowanceText; // 👈 NEW

    [Header("Attendance Info")]
    public TextMeshProUGUI guardNameText;
    public TextMeshProUGUI attendanceDateText;
    public TextMeshProUGUI dayText;
    public TextMeshProUGUI checkInText;
    public TextMeshProUGUI checkOutText;
    public TextMeshProUGUI workedHoursText;

    [Header("Payment Info")]
    public TextMeshProUGUI dailyPaymentText;

    public void Setup(
        string assignment,
        string guardName,
        string day,
        string attendanceDate,
        string checkIn,
        string checkOut,
        string workedHours,
        double rate,
        double travelAllowance,
        //string breakTime,
        double dailyPayment
    )
    {
        // --- Job Info ---
        assignmentText.text = assignment;
        rateText.text = $"£{rate}";
        //breakTimeText.text = breakTime;
        travelAllowanceText.text = $"£{travelAllowance}"; // 👈 display TA

        // --- Attendance Info ---
        guardNameText.text = guardName;
        dayText.text = day;
        attendanceDateText.text = attendanceDate;
        checkInText.text = checkIn;
        checkOutText.text = checkOut;
        workedHoursText.text = workedHours;

        // --- Payment Info ---
        dailyPaymentText.text = $"£{dailyPayment:F2}";

        // --- Debug Log ---
        Debug.Log($"📝 Attendance → Guard: {guardName}, Day: {day}, Date: {attendanceDate}, " +
                  $"CheckIn: {checkIn}, CheckOut: {checkOut}, " +
                  $"WorkedHours: {workedHours}, Rate: £{rate}, " +
                  $"Daily Payment: £{dailyPayment:F2}, TravelAllowance: £{travelAllowance}");
    }

    public static double ParseWorkedHours(string workedHours)
    {
        if (string.IsNullOrWhiteSpace(workedHours))
            return 0;

        // --- Case 1: direct numeric ("1.5", "2", "0.87") ---
        if (double.TryParse(workedHours, out double numericHours))
            return numericHours;

        double totalHours = 0;

        // --- Case 2: formatted text like "2h 30m", "52m", "3h" ---
        Match hMatch = Regex.Match(workedHours, @"(\d+)\s*h");
        if (hMatch.Success)
            totalHours += int.Parse(hMatch.Groups[1].Value);

        Match mMatch = Regex.Match(workedHours, @"(\d+)\s*m");
        if (mMatch.Success)
            totalHours += int.Parse(mMatch.Groups[1].Value) / 60.0;

        return totalHours;
    }
}

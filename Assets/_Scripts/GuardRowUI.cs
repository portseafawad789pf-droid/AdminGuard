using TMPro;
using UnityEngine;

public class GuardRowUI : MonoBehaviour
{
    [Header("Column References")]
    public TextMeshProUGUI assignmentText;
    public TextMeshProUGUI weekdayText;
    public TextMeshProUGUI attendanceDateText;
    public TextMeshProUGUI checkInText;
    public TextMeshProUGUI checkOutText;
    public TextMeshProUGUI breakTimeText;
    public TextMeshProUGUI workedHoursText;
    public TextMeshProUGUI rateText;
    public TextMeshProUGUI travelAllowanceText;
    public TextMeshProUGUI paymentText; // 🆕 Payment column

    /// <summary>
    /// Setup row
    /// </summary>
    public void Setup(
        string assignment,
        string weekday,
        string attendanceDate,
        string checkIn,
        string checkOut,
        double breakPerDay,
        string workedHours,
        double guardRate,
        double travelAllowance,
        bool isSpecialDate // 🆕 NEW
    )
    {
        assignmentText.text = assignment;
        weekdayText.text = weekday;
        attendanceDateText.text = attendanceDate;
        checkInText.text = checkIn;
        checkOutText.text = checkOut;
        workedHoursText.text = workedHours;

        if (assignment == "Assignment")
        {
            breakTimeText.text = "Break";
            rateText.text = "Rate";
            travelAllowanceText.text = "Travel";
            paymentText.text = "Payment";
        }
        else
        {
            breakTimeText.text = $"{breakPerDay:F2}";
            rateText.text = "£" + guardRate.ToString("F2");
            travelAllowanceText.text = $"£{travelAllowance:F2}";

            double workedHoursVal = ParseWorkedHours(workedHours);

            // 🧮 Payment formula
            double baseWorkedPay = guardRate * workedHoursVal;

            // 🆕 Apply 1.5 multiplier ONLY to worked hours pay if special date
            if (isSpecialDate)
                baseWorkedPay *= 1.5;

            double dailyPayment = baseWorkedPay + travelAllowance - breakPerDay;

            if (dailyPayment < 0) dailyPayment = 0;

            paymentText.text = isSpecialDate
                ? $"£{dailyPayment:F2}"
                : $"£{dailyPayment:F2}";

        }
    }


    /// <summary>
    /// Parses worked hours string (supports "1h 30m" and "1.5" formats)
    /// </summary>
    public static double ParseWorkedHours(string input)
    {
        if (string.IsNullOrEmpty(input))
            return 0;

        // Case 1: "1h 30m"
        if (input.Contains("h") || input.Contains("m"))
        {
            int hours = 0;
            int minutes = 0;

            string[] parts = input.Split(' ');
            foreach (var part in parts)
            {
                if (part.Contains("h"))
                    int.TryParse(part.Replace("h", ""), out hours);
                else if (part.Contains("m"))
                    int.TryParse(part.Replace("m", ""), out minutes);
            }

            return hours + (minutes / 60.0);
        }

        // Case 2: "1.4" → parse as double
        if (double.TryParse(input, out double decimalHours))
            return decimalHours;

        return 0;
    }
    public bool HasData()
    {
        return !(assignmentText.text == "Assignment" || string.IsNullOrEmpty(attendanceDateText.text));
    }

    public double GetWorkedHours()
    {
        return ParseWorkedHours(workedHoursText.text);
    }

    public double GetWorkedAfterBreak()
    {
        double worked = GetWorkedHours();
        if (double.TryParse(breakTimeText.text, out double breakVal))
            return Mathf.Max(0f, (float)(worked - breakVal));
        return worked;
    }

    public double GetRawPay()
    {
        if (double.TryParse(rateText.text.Replace("£", ""), out double rate))
            return GetWorkedHours() * rate;
        return 0;
    }

    public double GetFinalPay()
    {
        if (double.TryParse(rateText.text.Replace("£", ""), out double rate))
            return GetWorkedAfterBreak() * rate;
        return 0;
    }

    public double GetDailyPayment()
    {
        double payment = 0;
        double rate = 0;
        double travel = 0;
        double breakTime = 0;

        double.TryParse(rateText.text.Replace("£", ""), out rate);
        double.TryParse(travelAllowanceText.text.Replace("£", ""), out travel);
        double.TryParse(breakTimeText.text, out breakTime);

        double worked = GetWorkedHours();
        payment = (rate * worked) + travel - breakTime;

        if (payment < 0) payment = 0;
        return payment;
    }

}

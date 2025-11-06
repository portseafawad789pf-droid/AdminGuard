using TMPro;
using UnityEngine;

public class GuardTotalsUI : MonoBehaviour
{
    public TextMeshProUGUI totalDaysText;
    public TextMeshProUGUI totalHoursBeforeBreakText;
    public TextMeshProUGUI totalRawPayText;
    public TextMeshProUGUI totalHoursAfterBreakText;
    public TextMeshProUGUI totalFinalPayText;
    public TextMeshProUGUI breakTimeText;
    public TextMeshProUGUI totalPaymentText; // 🆕 NEW COLUMN

    public void Setup(
        int totalDays,
        double totalWorkedHours,
        double totalWorkedAfterBreak,
        double totalRawPay,
        double totalFinalPay,
        double breakTime,
        double totalPayment // 🆕 add parameter
    )
    {
        totalDaysText.text = $"Total Hours: {totalWorkedHours}";
        totalDaysText.text = $"Total Days: {totalDays}";
        totalHoursBeforeBreakText.text = $"Hours (Before Break): {totalWorkedHours + (breakTime * totalDays):F2}h";
        totalRawPayText.text = $"Raw Salary: £{totalRawPay:F2}";
        totalHoursAfterBreakText.text = $"Hours (After Break): {totalWorkedAfterBreak:F2}h";
        totalFinalPayText.text = $"Final Salary: £{totalFinalPay:F2}";
        breakTimeText.text = $"Break Time: {breakTime:F2}h × {totalDays} = {breakTime * totalDays:F2}h";
        totalPaymentText.text = $"Total Payment: £{totalPayment:F2}"; // 🆕 NEW
    }
}

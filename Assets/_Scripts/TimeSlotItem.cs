using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class TimeSlotItem : MonoBehaviour
{
    public TMP_Dropdown startHour;
    public TMP_Dropdown startPeriod;
    public TMP_Dropdown endHour;
    public TMP_Dropdown endPeriod;

    void Awake()
    {
        SetupDropdowns();
    }

    public void SetupDropdowns()
    {
        List<string> hours = new List<string>();
        for (int i = 1; i <= 12; i++)
            hours.Add(i.ToString());

        List<string> periods = new List<string> { "AM", "PM" };

        startHour.ClearOptions();
        startHour.AddOptions(hours);

        endHour.ClearOptions();
        endHour.AddOptions(hours);

        startPeriod.ClearOptions();
        startPeriod.AddOptions(periods);

        endPeriod.ClearOptions();
        endPeriod.AddOptions(periods);
    }
}

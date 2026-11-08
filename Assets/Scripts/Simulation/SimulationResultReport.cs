using System;
using System.Collections.Generic;
using UnityEngine;

namespace Simulation
{
    [Serializable]
    public sealed class SimulationMenuResult
    {
        public string menuName;
        public int orderCount;
        public int completedCount;
        public int failedCount;
        public float totalCookSeconds;
        public bool cookTimeInMinutes;
        public int expectedRevenue;
        public int revenue;
    }

    [Serializable]
    public sealed class SimulationResultReport
    {
        public string restaurantName;
        public string location;
        public int totalOrders;
        public int completedOrders;
        public int failedOrders;
        public int expectedRevenue;
        public int actualRevenue;
        public int plannedGuestCount;
        public int plannedTeamCount;
        public int arrivedTeamCount;
        public int arrivedGuestCount;
        public int lostTeamCount;
        public int lostGuestCount;
        public bool endedByTimeLimit;
        public string timeSlotLabel;
        public float playSeconds;
        public int resolvedComplaints;
        public int failedComplaints;
        public List<string> failureMessages = new List<string>();
        public List<SimulationMenuResult> menus = new List<SimulationMenuResult>();
    }

    public static class SimulationResultStore
    {
        public const string PlayerPrefsKey = "SimulationResultReport";

        public static void Save(SimulationResultReport report)
        {
            PlayerPrefs.SetString(PlayerPrefsKey, JsonUtility.ToJson(report));
            PlayerPrefs.Save();
        }

        public static bool TryLoad(out SimulationResultReport report)
        {
            string json = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
            report = string.IsNullOrWhiteSpace(json)
                ? null
                : JsonUtility.FromJson<SimulationResultReport>(json);
            return report != null;
        }
    }
}

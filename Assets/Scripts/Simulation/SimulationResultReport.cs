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
        // 예상 매출을 셈한 손님 수(플레이 시간 기준 예정 손님 수)
        public int expectedGuestCount;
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

        // 응대 체험: 자리 안내(빈자리 창에서 테이블 고르기) 결과
        public int seatingTeamCount;        // 자리 안내를 해야 했던 팀 수
        public int seatingCorrectCount;     // 인원에 알맞은 테이블로 한 번에 안내한 팀 수
        public int seatingTooSmallCount;    // 인원보다 작은 테이블을 고른 횟수(거절됨)
        public int seatingOversizedCount;   // 더 알맞은 빈 테이블이 있는데 큰 테이블로 안내한 횟수
        public int seatingMissedCount;      // 맞이하지 않았거나 자리를 고르지 않아 손님이 알아서 앉은 팀 수
        public List<string> seatingMistakes = new List<string>();

        // 기본 서비스 점수(결과 보고서 마지막 '기본 서비스' 페이지)
        public int waterOnTimeCount;        // 제한시간 안에 물·기본 세팅을 놓은 테이블 수
        public int waterLateCount;          // 늦게 놓았거나 못 놓은 테이블 수
        public int spillCount;              // 쟁반을 기울여 음식을 쏟은 횟수
        public int checkoutCount;           // 계산을 받아야 했던 테이블 수
        public int checkoutPromptCount;     // 손님을 기다리게 하지 않고 바로 계산한 테이블 수
        public int clearingCount;           // 치워야 했던 테이블 수
        public int clearingOnTimeCount;     // 제한시간 안에 치우고 닦은 테이블 수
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

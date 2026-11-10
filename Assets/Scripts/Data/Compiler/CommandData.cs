using System;
using UnityEngine;

namespace Simulation.Compiler
{
    public static class SimulationFoodMenus
    {
        // 카탈로그(Resources/FoodMenuCatalog)가 없을 때만 쓰는 기존 고정 메뉴입니다.
        private static readonly string[] LegacyNames =
        {
            "햄버거", "소고기 요리", "치킨 요리",
            "대구 생선 요리", "문어 요리", "기본 치킨"
        };

        private static readonly float[] LegacyCookTimes =
        {
            12f, 15f, 20f, 10f, 75f, 15f
        };

        /// <summary>등록된 메뉴 이름입니다. 카탈로그가 있으면 카탈로그, 없으면 기존 6개입니다.</summary>
        public static string[] Names =>
            Simulation.FoodMenuRegistry.HasCatalog ? Simulation.FoodMenuRegistry.Names() : LegacyNames;

        public static float[] RecommendedCookTimes =>
            Simulation.FoodMenuRegistry.HasCatalog ? Simulation.FoodMenuRegistry.CookSeconds() : LegacyCookTimes;

        public static string Normalize(string menu)
        {
            if (Simulation.FoodMenuRegistry.HasCatalog)
            {
                string catalogName = Simulation.FoodMenuRegistry.Normalize(menu);
                if (catalogName != null) return catalogName;

                // 카탈로그에 없는 이름(예전에 저장된 메뉴 등)은 입력한 그대로 둡니다.
                return string.IsNullOrWhiteSpace(menu) ? Names[0] : menu.Trim();
            }

            if (string.IsNullOrWhiteSpace(menu)) return "기본 치킨";
            string value = menu.Trim();
            string lower = value.ToLowerInvariant();

            if (value.Contains("기본 치킨") || lower.Contains("chickenprefab"))
                return "기본 치킨";
            if (value.Contains("햄버거") || value == "버거" || lower.Contains("burger"))
                return "햄버거";
            if (value.Contains("소고기") || value.Contains("비프") ||
                value.Contains("스테이크") || lower.Contains("beef") || lower.Contains("steak"))
                return "소고기 요리";
            if (value.Contains("치킨") || lower.Contains("chicken"))
                return "치킨 요리";
            if (value.Contains("대구") || value.Contains("생선") ||
                lower.Contains("cod") || lower.Contains("fish"))
                return "대구 생선 요리";
            if (value.Contains("문어") || lower.Contains("octopus"))
                return "문어 요리";

            return value;
        }
    }

    /// <summary>
    /// 블록 그래프에서 생성된 명령 하나의 직렬화 데이터를 저장합니다.
    /// 기존 명령 필드와 음식 불만 블록 필드를 포함한 전체 코드입니다.
    /// </summary>
    [Serializable]
    public class CommandData
    {
        [Header("기본 명령 정보")]
        public string type;
        public int count;
        public int tableId;
        public string textParam;

        [Header("성별 손님 수")]
        public int maleCount;
        public int femaleCount;

        [Header("PopulationGuest 블록 정보")]
        public int totalPopulation;
        public float guestPercent;
        public float malePercent;
        public int totalGuestCount;
        public float spawnInterval;

        [Header("GuestArrival 블록 값")]
        public int teamCount;
        /// <summary>0보다 크면 인원 대신 이 팀 수만큼 입장시킵니다. 매출기반 모드에서 씁니다.</summary>
        public int totalTeamCount;
        /// <summary>0보다 크면 이 시간 동안 시간대 비율로 입장시킵니다. 시간대별 자동일 때만 씁니다.</summary>
        public float arrivalDurationSeconds;
        /// <summary>0보다 크면 이 시간이 다 지나야 시뮬레이션이 끝납니다. 매출기반 모드의 운영시간입니다.</summary>
        public float simulationTimeLimitSeconds;
        /// <summary>0보다 크면 줄에 선 손님이 이 시간(초) 안에 자리를 못 받을 때 돌아갑니다. 위저드 2단계 손님 대기시간입니다.</summary>
        public float guestMaxWaitSeconds;
        /// <summary>입장 시간을 같은 길이로 나눈 칸별 비중입니다. 비어 있으면 고르게 나눕니다.</summary>
        public float[] arrivalWeights;
        public int minTeamSize;
        public int maxTeamSize;
        public float teamInterval;
        public float maxTeamInterval;
        public int[] allowedTeamSizes;

        [Header("메뉴 및 테이블별 조리 값")]
        public string[] menuOptions;
        public float[] menuCookTimes;
        public float[] menuCookReportSeconds;
        public float[] menuEatTimes;
        public float minCookTime;
        public float maxCookTime;

        [Header("FoodComplaint 블록 정보")]
        public int complaintRuleId;
        public string complaintTarget;
        public string complaintType;
        public float occurrenceChance;
        public float complaintTimeLimit;
        // 위저드: 불만 뒤 기다려 주는 시간을 그 주문 조리시간 × 배율로 정한다.
        // 0이면 쓰지 않고 위의 complaintTimeLimit(초)를 쓴다(노드 블록 방식).
        public float complaintTimeLimitCookRatio;
        // 켜면 불만마다 complaintTimeLimitRandomMin~Max 배율 중 하나를 뽑는다.
        public bool complaintTimeLimitRandom;
        public float complaintTimeLimitRandomMin;
        public float complaintTimeLimitRandomMax;
        public string complaintMessage;
        public int maxConcurrentComplaints;

        /// <summary>
        /// 명령 종류와 공통 파라미터를 초기화하고 블록별 안전한 기본값을 지정합니다.
        /// </summary>
        public CommandData(
            string type,
            int count = 1,
            int tableId = 0,
            string textParam = ""
        )
        {
            this.type = type;
            this.count = count;
            this.tableId = tableId;
            this.textParam = textParam;

            maleCount = 0;
            femaleCount = 0;

            totalPopulation = 0;
            guestPercent = 0f;
            malePercent = 0f;
            totalGuestCount = 0;
            spawnInterval = 5f;

            teamCount = 1;
            totalTeamCount = 0;
            minTeamSize = 3;
            maxTeamSize = 4;
            teamInterval = 2f;
            maxTeamInterval = 5f;
            allowedTeamSizes = new int[] { 3, 4 };
            menuOptions = (string[])SimulationFoodMenus.Names.Clone();
            menuCookTimes = (float[])SimulationFoodMenus.RecommendedCookTimes.Clone();
            menuCookReportSeconds = null;
            menuEatTimes = null;
            minCookTime = 5f;
            maxCookTime = 10f;

            complaintRuleId = 0;
            complaintTarget = "현재 손님";
            complaintType = "음식 지연";
            occurrenceChance = 20f;
            complaintTimeLimit = 30f;
            complaintTimeLimitCookRatio = 0f;
            complaintTimeLimitRandom = false;
            complaintTimeLimitRandomMin = 0.25f;
            complaintTimeLimitRandomMax = 1f;
            complaintMessage =
                "음식이 아직 안 나왔어요!";
            maxConcurrentComplaints = 1;
        }
    }

    /// <summary>
    /// JsonUtility가 명령 배열을 직렬화할 수 있도록 감싸는 최상위 데이터입니다.
    /// </summary>
    [Serializable]
    public class CommandDataList
    {
        public CommandData[] commands;

        /// <summary>
        /// 컴파일된 명령 배열을 저장합니다.
        /// </summary>
        public CommandDataList(
            CommandData[] commands
        )
        {
            this.commands = commands;
        }
    }
}


using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 테이블 주문 중 손님 한 명이 받을 요리 하나를 나타냅니다.
    /// </summary>
    [Serializable]
    public class FoodOrderUnit
    {
        public string menuName;
        // 위저드에서 사용자가 정한 원래 메뉴 이름(가격 찾기용). menuName 은 음식 모델 카탈로그 이름으로 바뀌어 들어옵니다.
        [NonSerialized] public string sourceMenuName;
        public float cookDuration;
        [NonSerialized] public float reportCookSeconds;
        [NonSerialized] public bool reportCookInMinutes;
        public float eatDuration;
        public float cookElapsed;
        public bool isCooking;
        public bool isReady;
        public bool isServed;
        [NonSerialized] public int guestSeatIndex = -1;
        [NonSerialized] public int acceptedPrice;
        [NonSerialized] public int readyKitchenSlotIndex = -1;
        [NonSerialized] public GameObject foodObject;
        [NonSerialized] public GameObject servedFoodObject;

        public float Progress =>
            cookDuration <= 0f ? 1f : Mathf.Clamp01(cookElapsed / cookDuration);
    }

    /// <summary>
    /// 테이블 하나가 받은 주문 전체입니다. 손님 수만큼의 개별 요리(units)로 구성됩니다.
    /// </summary>
    [Serializable]
    public class TableOrderData
    {
        public int tableId;
        public List<FoodOrderUnit> units = new List<FoodOrderUnit>();
        public bool isEating;
        public bool isFinished;
        [NonSerialized] public float cookingStartedAt = -1f;
        [NonSerialized] public bool incidentSelectionMade;
        [NonSerialized] public bool willIncidentOccur;
        [NonSerialized] public bool incidentTriggered;
        [NonSerialized] public bool incidentSucceeded;
        [NonSerialized] public bool incidentFailed;
        [NonSerialized] public bool resultRecorded;
        [NonSerialized] public bool acceptedRecorded;
        [NonSerialized] public bool delayDialogueShown;
        // 이 주문에서 불만 뒤 기다려 주는 시간(초). 처음 필요할 때 한 번 정한다(랜덤 배율이 바뀌지 않게). -1이면 아직 안 정함.
        [NonSerialized] public float complaintLimitSeconds = -1f;

        public bool isCooking =>
            units.Exists(unit => unit != null && unit.isCooking);

        public bool isReady =>
            units.Count > 0 && units.TrueForAll(unit => unit == null || unit.isReady);

        public bool isServed =>
            units.Count > 0 && units.TrueForAll(unit => unit == null || unit.isServed);

        /// <summary>돌발상황 지연 판정 등에 사용하는 가장 오래 걸리는 요리의 조리시간입니다.</summary>
        public float cookDuration =>
            units.Count == 0 ? 0f : units.Max(unit => unit?.cookDuration ?? 0f);

        public float Progress =>
            units.Count == 0 ? 1f : units.Average(unit => unit?.Progress ?? 1f);

        /// <summary>
        /// 주문 요약 문자열을 만듭니다.
        /// 대화용(기본값): "문어 요리 2개랑 소고기 요리 1개"
        /// 상태창용(compact): "문어 요리 x2, 소고기 요리 x1"
        /// </summary>
        public string BuildSummary(bool compact = false)
        {
            List<(string menu, int count)> counts = new List<(string menu, int count)>();
            foreach (FoodOrderUnit unit in units)
            {
                if (unit == null || string.IsNullOrWhiteSpace(unit.menuName)) continue;
                int index = counts.FindIndex(entry => entry.menu == unit.menuName);
                if (index >= 0)
                    counts[index] = (counts[index].menu, counts[index].count + 1);
                else
                    counts.Add((unit.menuName, 1));
            }

            if (counts.Count == 0) return "메뉴";

            return compact
                ? string.Join(", ", counts.Select(entry => $"{entry.menu} {entry.count}개"))
                : string.Join("랑 ", counts.Select(entry => $"{entry.menu} {entry.count}개"));
        }
    }
}

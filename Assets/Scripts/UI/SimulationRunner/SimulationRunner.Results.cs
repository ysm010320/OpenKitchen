using System;
using System.Collections.Generic;
using UnityEngine;

namespace Simulation
{
    public partial class SimulationRunner
    {
        [Serializable]
        private sealed class ResultMenuCatalog
        {
            public List<ResultMenuEntry> items = new List<ResultMenuEntry>();
        }

        [Serializable]
        private sealed class ResultMenuEntry
        {
            public string name;
            public int price;
        }

        private readonly Dictionary<string, SimulationMenuResult> resultMenus =
            new Dictionary<string, SimulationMenuResult>(StringComparer.OrdinalIgnoreCase);
        private int resultTotalOrders;
        private int resultCompletedOrders;
        private int resultFailedOrders;
        // 손님이 실제로 먹었는지와 상관없이 "주문이 들어온 시점"의 메뉴 가격을 그대로
        // 더한 값입니다 - 전부 완료됐다면 벌었을 매출(원래 벌어야 할 매출).
        private int resultExpectedRevenue;
        // menu.revenue의 합계와 같지만, 결과 보고서 저장 시 매번 다시 더하지
        // 않도록 완료 시점에 같이 누적해 둡니다 - 실제로 손님이 먹고 나간
        // 주문만 반영된 실제 매출.
        private int resultActualRevenue;
        // 시뮬레이션이 실제로 시작된 Time.time 값. 결과 저장 시점과의 차이로
        // 플레이 시간을 계산합니다.
        private float simulationStartTime = -1f;

        private void ResetSimulationResultTracking()
        {
            resultMenus.Clear();
            resultTotalOrders = 0;
            resultCompletedOrders = 0;
            resultFailedOrders = 0;
            resultExpectedRevenue = 0;
            resultActualRevenue = 0;
            resolvedComplaintCount = 0;
            failedComplaintCount = 0;
            servingFailureCount = 0;
            missionFailureMessages.Clear();
            simulationStartTime = Time.time;
            SimulationResultStore.Save(new SimulationResultReport());
        }

        /// <summary>
        /// 위자드 "시간대" 선택(아침/점심/저녁/심야/종일)을 결과 보고서용 라벨로
        /// 읽어옵니다. BlockEditorWizardPanel.FormatTimeSlotLabel()과 같은
        /// PlayerPrefs 키·규칙을 그대로 따릅니다.
        /// </summary>
        private static string ReadSelectedTimeSlotLabel()
        {
            string raw = PlayerPrefs.GetString("WizardGuestCorrectionFlags", string.Empty);
            HashSet<string> flags = new HashSet<string>();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                foreach (string part in raw.Split(','))
                {
                    string flag = part.Trim();
                    if (!string.IsNullOrEmpty(flag)) flags.Add(flag);
                }
            }

            if (flags.Count == 0 || flags.Contains(PopulationGuestCorrections.TimeAllFlag))
                return "종일";

            List<string> labels = new List<string>();
            foreach (string flag in PopulationGuestCorrections.TimePartialFlags)
            {
                if (flags.Contains(flag))
                    labels.Add(PopulationGuestCorrections.GetTimeSlotLabel(flag));
            }

            return labels.Count > 0 ? string.Join(", ", labels) : "종일";
        }

        private void RecordOrderResult(TableOrderData order, bool succeeded)
        {
            if (order == null || order.resultRecorded) return;
            order.resultRecorded = true;

            // 테이블 주문은 손님 수만큼의 개별 요리로 구성되므로 요리 단위로 집계합니다.
            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null) continue;

                string menuName = string.IsNullOrWhiteSpace(unit.menuName)
                    ? "메뉴"
                    : unit.menuName.Trim();
                if (!resultMenus.TryGetValue(menuName, out SimulationMenuResult menu))
                {
                    menu = new SimulationMenuResult { menuName = menuName };
                    resultMenus.Add(menuName, menu);
                }

                int price = GetSavedMenuPrice(menuName);
                // "원래 벌었어야 할 매출"은 먹었는지와 무관하게 항상 누적합니다.
                resultExpectedRevenue += price;

                resultTotalOrders++;
                menu.orderCount++;
                menu.totalCookSeconds += Mathf.Max(0f, unit.cookElapsed);
                if (succeeded)
                {
                    // 손님이 실제로 먹고 나갔을 때만 매출로 인정합니다. 음식이
                    // 나가지 못했거나(돌발상황 실패, 일반 지연 퇴장) 손님이
                    // 먹지 않고 나가면 여기 들어오지 않아 매출에 안 잡힙니다.
                    resultCompletedOrders++;
                    menu.completedCount++;
                    menu.revenue += price;
                    resultActualRevenue += price;
                    liveRevenueTotal += price;
                }
                else
                {
                    resultFailedOrders++;
                    menu.failedCount++;
                }
            }
        }

        private static int GetSavedMenuPrice(string menuName)
        {
            string json = PlayerPrefs.GetString(
                BlockEditorRestaurantProfile.MenuCatalogKey, string.Empty);
            if (string.IsNullOrWhiteSpace(json)) return 0;
            ResultMenuCatalog catalog = JsonUtility.FromJson<ResultMenuCatalog>(json);
            if (catalog?.items == null) return 0;
            ResultMenuEntry entry = catalog.items.Find(item =>
                item != null && string.Equals(item.name?.Trim(), menuName,
                    StringComparison.OrdinalIgnoreCase));
            return Mathf.Max(0, entry?.price ?? 0);
        }

        private void SaveSimulationResultReport()
        {
            SimulationResultReport report = new SimulationResultReport
            {
                restaurantName = PlayerPrefs.GetString(
                    BlockEditorRestaurantProfile.RestaurantNameKey, "식당"),
                location = string.Join(" ", new[]
                {
                    PlayerPrefs.GetString(BlockEditorRestaurantProfile.LocationSidoKey, ""),
                    PlayerPrefs.GetString(BlockEditorRestaurantProfile.LocationSigunguKey, ""),
                    PlayerPrefs.GetString(BlockEditorRestaurantProfile.LocationDetailKey, "")
                }).Trim(),
                totalOrders = resultTotalOrders,
                completedOrders = resultCompletedOrders,
                failedOrders = resultFailedOrders,
                expectedRevenue = resultExpectedRevenue,
                actualRevenue = resultActualRevenue,
                timeSlotLabel = ReadSelectedTimeSlotLabel(),
                playSeconds = simulationStartTime >= 0f
                    ? Mathf.Max(0f, Time.time - simulationStartTime)
                    : 0f,
                resolvedComplaints = resolvedComplaintCount,
                failedComplaints = failedComplaintCount,
                failureMessages = new List<string>(missionFailureMessages),
                menus = new List<SimulationMenuResult>(resultMenus.Values)
            };
            report.menus.Sort((a, b) => b.orderCount.CompareTo(a.orderCount));
            SimulationResultStore.Save(report);
        }
    }
}

using System;
using System.Collections.Generic;
using Simulation.Compiler;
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
        // 주문을 받은 시점에 확정한 메뉴 가격의 합계입니다.
        private int resultExpectedRevenue;
        // 식사가 끝난 요리의 가격만 합산합니다.
        private int resultActualRevenue;
        private int resultPlannedGuestCount;
        // 시뮬레이션이 실제로 시작된 Time.time 값. 결과 저장 시점과의 차이로
        // 플레이 시간을 계산합니다.
        private float simulationStartTime = -1f;

        private void ResetSimulationResultTracking(CommandData[] commands)
        {
            resultMenus.Clear();
            resultTotalOrders = 0;
            resultCompletedOrders = 0;
            resultFailedOrders = 0;
            resultExpectedRevenue = 0;
            resultActualRevenue = 0;
            resultPlannedGuestCount = 0;
            foreach (CommandData command in commands)
            {
                if (command == null) continue;
                switch (command.type)
                {
                    case "GuestArrival":
                        resultPlannedGuestCount += Mathf.Max(0, command.totalGuestCount);
                        break;
                    case "PopulationGuest":
                        resultPlannedGuestCount += Mathf.Max(0,
                            command.totalGuestCount > 0
                                ? command.totalGuestCount : command.count);
                        break;
                    case "SpawnGuest":
                        int genderCount = Mathf.Max(0, command.femaleCount) +
                            Mathf.Max(0, command.maleCount);
                        resultPlannedGuestCount += genderCount > 0
                            ? genderCount : Mathf.Max(0, command.count);
                        break;
                }
            }
            liveRevenueTotal = 0f;
            liveOrderedDishCount = 0;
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

        private void RecordAcceptedOrder(TableOrderData order)
        {
            if (order == null || order.acceptedRecorded) return;
            order.acceptedRecorded = true;

            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null) continue;
                string menuName = string.IsNullOrWhiteSpace(unit.menuName)
                    ? "메뉴"
                    : unit.menuName.Trim();
                if (!resultMenus.TryGetValue(menuName, out SimulationMenuResult menu))
                {
                    menu = new SimulationMenuResult
                    {
                        menuName = menuName,
                        cookTimeInMinutes = unit.reportCookInMinutes
                    };
                    resultMenus.Add(menuName, menu);
                }
                else if (!unit.reportCookInMinutes)
                {
                    // 같은 메뉴에 분/초 설정이 섞이면 초 단위로 정확히 표시합니다.
                    menu.cookTimeInMinutes = false;
                }

                unit.acceptedPrice = GetSavedMenuPrice(menuName);
                resultExpectedRevenue += unit.acceptedPrice;
                menu.expectedRevenue += unit.acceptedPrice;
                resultTotalOrders++;
                menu.orderCount++;
                menu.totalCookSeconds += Mathf.Max(0f, unit.reportCookSeconds > 0f
                    ? unit.reportCookSeconds : unit.cookDuration);
            }
        }

        private void RecordOrderResult(TableOrderData order, bool succeeded)
        {
            if (order == null || order.resultRecorded) return;
            RecordAcceptedOrder(order);
            order.resultRecorded = true;

            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null) continue;
                string menuName = string.IsNullOrWhiteSpace(unit.menuName)
                    ? "메뉴"
                    : unit.menuName.Trim();
                SimulationMenuResult menu = resultMenus[menuName];
                if (succeeded)
                {
                    resultCompletedOrders++;
                    menu.completedCount++;
                    menu.revenue += unit.acceptedPrice;
                    resultActualRevenue += unit.acceptedPrice;
                    liveRevenueTotal += unit.acceptedPrice;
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
            // 종료 시점에 아직 조리·서빙·식사 중인 주문도 예상 매출에 남깁니다.
            // 식사를 끝내지 못한 주문은 실제 매출에 포함하지 않습니다.
            foreach (TableOrderData order in tableOrders.Values)
                RecordOrderResult(order, false);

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
                plannedGuestCount = resultPlannedGuestCount,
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

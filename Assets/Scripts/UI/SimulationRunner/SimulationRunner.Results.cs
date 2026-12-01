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
        // 운영시간(초). 0이면 제한 없음. 예상 손님 수를 실제 플레이한 시간만큼 나눌 때 씁니다.
        private float resultOperatingSeconds;
        // 주문에 쓰인 메뉴 목록(손님은 이 중 하나를 무작위로 고름)
        private string[] resultMenuOptions;
        private int resultPlannedTeamCount;
        private int resultArrivedTeamCount;
        private int resultArrivedGuestCount;
        // 문 앞 줄에서 오래 기다리다 입장하지 못하고 돌아간 손님입니다.
        private int resultLostTeamCount;
        private int resultLostGuestCount;
        private bool resultEndedByTimeLimit;
        private bool simulationResultFinishing;
        // 운영시간 제한이 있으면 손님이 다 나가도 끝내지 않고 시간이 끝날 때 끝냅니다.
        private bool simulationTimeLimitActive;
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
            resultOperatingSeconds = 0f;
            resultMenuOptions = null;
            resultPlannedTeamCount = 0;
            resultArrivedTeamCount = 0;
            resultArrivedGuestCount = 0;
            resultLostTeamCount = 0;
            resultLostGuestCount = 0;
            resultEndedByTimeLimit = false;
            simulationResultFinishing = false;
            simulationTimeLimitActive = false;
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
            return BlockEditorWizardPanel.FormatTimeSlotLabel();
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

                // 위저드 원래 메뉴 이름으로 먼저 찾고, 없으면 주문 메뉴 이름으로 찾습니다.
                unit.acceptedPrice = !string.IsNullOrWhiteSpace(unit.sourceMenuName)
                    ? GetSavedMenuPrice(unit.sourceMenuName.Trim())
                    : 0;
                if (unit.acceptedPrice <= 0) unit.acceptedPrice = GetSavedMenuPrice(menuName);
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

            // 주문 메뉴 이름은 음식 모델 카탈로그 이름으로 바뀌어 들어옵니다(예: 위저드 "선화한우소국밥" → 주문 "국밥").
            // 이름이 그대로 맞지 않으면 위저드 메뉴 이름도 같은 방식으로 바꿔서 비교합니다(2026-11-23, 매출 0원 문제).
            if (entry == null)
            {
                entry = catalog.items.Find(item =>
                    item != null && !string.IsNullOrWhiteSpace(item.name) &&
                    string.Equals(SimulationFoodMenus.Normalize(item.name), menuName,
                        StringComparison.OrdinalIgnoreCase));
            }

            return Mathf.Max(0, entry?.price ?? 0);
        }

        /// <summary>
        /// 예상 매출(2026-12-01): 플레이 시간 동안 올 것으로 산정된 손님 수 × 손님 1명당 평균 메뉴 가격.
        /// - 손님 수는 위자드의 시간대·인구 계산으로 정한 예정 손님 수입니다. 운영시간을 다 채우기 전에 끝냈으면
        ///   실제 플레이한 시간 비율만큼만 셉니다.
        /// - 손님은 한 명당 메뉴 하나를 무작위로 고르므로, 주문에 쓰인 메뉴 가격의 평균을 씁니다.
        /// 예정 손님 수나 가격을 알 수 없으면 예전처럼 받은 주문 가격의 합을 씁니다.
        /// </summary>
        private int ComputeExpectedRevenueFromPlayTime(float playSeconds, out int expectedGuests)
        {
            expectedGuests = resultPlannedGuestCount;
            if (resultOperatingSeconds > 0f && !resultEndedByTimeLimit && playSeconds < resultOperatingSeconds)
            {
                expectedGuests = Mathf.RoundToInt(resultPlannedGuestCount * Mathf.Clamp01(playSeconds / resultOperatingSeconds));
            }

            float averagePrice = 0f;
            int priced = 0;
            if (resultMenuOptions != null)
            {
                foreach (string option in resultMenuOptions)
                {
                    if (string.IsNullOrWhiteSpace(option)) continue;
                    int price = GetSavedMenuPrice(option.Trim());
                    if (price <= 0) price = GetSavedMenuPrice(SimulationFoodMenus.Normalize(option));
                    if (price <= 0) continue;
                    averagePrice += price;
                    priced++;
                }
            }
            // 주문 블록이 아직 안 돌았으면(주문 전에 끝남) 받은 주문의 평균 가격, 그것도 없으면 메뉴판 전체 평균을 씁니다.
            if (priced > 0) averagePrice /= priced;
            else if (resultTotalOrders > 0) averagePrice = resultExpectedRevenue / (float)resultTotalOrders;
            else averagePrice = GetSavedMenuAveragePrice();

            if (expectedGuests <= 0 || averagePrice <= 0f) return resultExpectedRevenue;
            // 받은 주문이 예상보다 많았다면(손님이 더 옴) 받은 주문 합계보다 작게 잡지 않습니다.
            return Mathf.Max(Mathf.RoundToInt(expectedGuests * averagePrice), resultExpectedRevenue);
        }

        private static float GetSavedMenuAveragePrice()
        {
            string json = PlayerPrefs.GetString(BlockEditorRestaurantProfile.MenuCatalogKey, string.Empty);
            if (string.IsNullOrWhiteSpace(json)) return 0f;
            ResultMenuCatalog catalog = JsonUtility.FromJson<ResultMenuCatalog>(json);
            if (catalog?.items == null) return 0f;
            float sum = 0f;
            int count = 0;
            foreach (ResultMenuEntry entry in catalog.items)
            {
                if (entry == null || entry.price <= 0) continue;
                sum += entry.price;
                count++;
            }
            return count > 0 ? sum / count : 0f;
        }

        private void SaveSimulationResultReport()
        {
            // 종료 시점에 아직 조리·서빙·식사 중인 주문도 예상 매출에 남깁니다.
            // 식사를 끝내지 못한 주문은 실제 매출에 포함하지 않습니다.
            foreach (TableOrderData order in tableOrders.Values)
                RecordOrderResult(order, false);

            CountWaitingQueuedGuests(out int waitingTeams, out int waitingGuests);

            float playSeconds = simulationStartTime >= 0f ? Mathf.Max(0f, Time.time - simulationStartTime) : 0f;
            int expectedRevenue = ComputeExpectedRevenueFromPlayTime(playSeconds, out int expectedGuests);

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
                expectedRevenue = expectedRevenue,
                expectedGuestCount = expectedGuests,
                actualRevenue = resultActualRevenue,
                plannedGuestCount = resultPlannedGuestCount,
                plannedTeamCount = resultPlannedTeamCount,
                arrivedTeamCount = resultArrivedTeamCount,
                arrivedGuestCount = resultArrivedGuestCount,
                // 시뮬레이션이 끝날 때까지 줄에 남아 있던 손님도 입장하지 못한 손님입니다.
                lostTeamCount = resultLostTeamCount + waitingTeams,
                lostGuestCount = resultLostGuestCount + waitingGuests,
                endedByTimeLimit = resultEndedByTimeLimit,
                timeSlotLabel = ReadSelectedTimeSlotLabel(),
                playSeconds = playSeconds,
                resolvedComplaints = resolvedComplaintCount,
                failedComplaints = failedComplaintCount,
                failureMessages = new List<string>(missionFailureMessages),
                menus = new List<SimulationMenuResult>(resultMenus.Values)
            };
            report.menus.Sort((a, b) => b.orderCount.CompareTo(a.orderCount));
            // 응대 체험: 자리 안내 결과(잘못 고른 기록 포함)
            FillSeatingReport(report);
            SimulationResultStore.Save(report);
        }
    }
}

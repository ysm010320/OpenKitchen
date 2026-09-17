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

        private void ResetSimulationResultTracking()
        {
            resultMenus.Clear();
            resultTotalOrders = 0;
            resultCompletedOrders = 0;
            resultFailedOrders = 0;
            resolvedComplaintCount = 0;
            failedComplaintCount = 0;
            servingFailureCount = 0;
            missionFailureMessages.Clear();
            SimulationResultStore.Save(new SimulationResultReport());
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

                resultTotalOrders++;
                menu.orderCount++;
                menu.totalCookSeconds += Mathf.Max(0f, unit.cookElapsed);
                if (succeeded)
                {
                    resultCompletedOrders++;
                    menu.completedCount++;
                    menu.revenue += GetSavedMenuPrice(menuName);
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

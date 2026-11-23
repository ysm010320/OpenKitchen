using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Unity.XR.CoreUtils;

namespace Simulation
{
    /// <summary>
    /// 위저드의 주문 방식이 "키오스크"일 때의 주문 흐름입니다.
    /// 손님이 앉고 잠시 뒤 테이블 키오스크에서 자동으로 주문하며, 직원 대화 없이
    /// 주문 현황 UI(테이블, 음식, 가격)만 표시합니다. "직접 받기"일 때는 아무것도 바꾸지 않습니다.
    /// </summary>
    public partial class SimulationRunner
    {
        private const string OrderModePrefKey = "RestaurantWizard_S1_R0_Value";
        private const string KioskOrderModeValue = "키오스크";

        [Header("키오스크 주문")]
        [SerializeField, Tooltip("손님이 앉은 뒤 키오스크로 주문하기까지 걸리는 최소 시간(초)입니다.")]
        private float kioskOrderDelayMin = 5f;

        [SerializeField, Tooltip("손님이 앉은 뒤 키오스크로 주문하기까지 걸리는 최대 시간(초)입니다.")]
        private float kioskOrderDelayMax = 8f;

        private readonly List<StatusWindows.KioskRow> kioskStatusRows = new List<StatusWindows.KioskRow>();
        private bool kioskSetupDone;

        // "직접 조리만"은 시작부터 끝까지 전체 패스스루라 주문 말풍선을 볼 수도 누를 수도 없습니다.
        // 그래서 주문 방식 설정과 상관없이 자동 주문으로 처리합니다.
        private bool IsKioskOrderMode =>
            PlayerPrefs.GetString(OrderModePrefKey, string.Empty) == KioskOrderModeValue ||
            ReadCookMode() == KitchenCookMode.CookOnly;

        /// <summary>키오스크 모드면 모든 테이블에 키오스크를 놓고 주문 현황 UI를 시작합니다.</summary>
        private void SetupKiosks()
        {
            if (kioskSetupDone || !IsKioskOrderMode) return;
            kioskSetupDone = true;

            foreach (RestaurantTable table in restaurantTables.Values)
            {
                if (table != null) table.ShowKiosk();
            }

            UpdateKioskBoard();
            StartCoroutine(KioskBoardLoop());
        }

        /// <summary>착석한 테이블의 주문을 시작합니다. 키오스크면 자동 주문, 아니면 주문 말풍선을 띄웁니다.</summary>
        private void RequestTableOrder(RestaurantTable table)
        {
            if (table == null) return;

            if (IsKioskOrderMode)
            {
                SetupKiosks();
                StartCoroutine(KioskAutoOrder(table));
                return;
            }

            table.ShowOrderButton();
        }

        private IEnumerator KioskAutoOrder(RestaurantTable table)
        {
            float min = Mathf.Max(0f, kioskOrderDelayMin);
            float max = Mathf.Max(min, kioskOrderDelayMax);
            yield return new WaitForSeconds(Random.Range(min, max));

            if (table != null) table.AutoRequestOrder();
        }

        private IEnumerator KioskBoardLoop()
        {
            while (true)
            {
                UpdateKioskBoard();
                yield return new WaitForSeconds(0.25f);
            }
        }

        private void UpdateKioskBoard()
        {
            EnsureStatusWindows();

            List<int> tableIds = new List<int>(tableOrders.Keys);
            tableIds.Sort();

            kioskStatusRows.Clear();
            foreach (int tableId in tableIds)
            {
                TableOrderData order = tableOrders[tableId];
                if (order == null || order.isFinished) continue;

                int total = 0;
                foreach (FoodOrderUnit unit in order.units)
                {
                    if (unit != null) total += unit.acceptedPrice;
                }

                kioskStatusRows.Add(new StatusWindows.KioskRow
                {
                    tableId = order.tableId,
                    summary = order.BuildSummary(true),
                    price = total
                });
            }

            statusWindows.SetKiosk(kioskStatusRows);
            UpdateKioskScreens();
        }

        /// <summary>
        /// 테이블 키오스크 화면을 주문 상태에 맞춥니다(2026-11-23). 0.25초마다 불리고,
        /// 화면 쪽은 값이 바뀐 테이블만 다시 그립니다.
        /// - 빈 테이블: 대기 / 손님이 앉았는데 주문 전: 주문 중 / 주문 뒤: 주문 내역·합계·조리 상태
        /// </summary>
        private void UpdateKioskScreens()
        {
            foreach (KeyValuePair<int, RestaurantTable> pair in restaurantTables)
            {
                RestaurantTable table = pair.Value;
                if (table == null) continue;

                if (tableOrders.TryGetValue(pair.Key, out TableOrderData order) && order != null && !order.isFinished)
                {
                    int total = 0;
                    foreach (FoodOrderUnit unit in order.units)
                    {
                        if (unit != null) total += unit.acceptedPrice;
                    }

                    table.SetKioskScreen(RestaurantTable.KioskScreenState.Ordered, order.BuildSummary(true), total,
                        GetOrderStateIndex(order));
                    continue;
                }

                bool seated = tableOccupancies.TryGetValue(pair.Key, out int occupants) && occupants > 0;
                table.SetKioskScreen(seated ? RestaurantTable.KioskScreenState.Ordering : RestaurantTable.KioskScreenState.Idle,
                    null, 0, -1);
            }
        }

        /// <summary>0 조리 대기, 1 조리 중, 2 서빙 대기, 3 식사 중, 4 완료</summary>
        private static int GetOrderStateIndex(TableOrderData order)
        {
            if (order.isFinished) return 4;
            if (order.isReady) return order.isServed ? 3 : 2;
            return order.isCooking ? 1 : 0;
        }
    }
}

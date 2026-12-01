using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// SimulationRunner의 쟁반 서빙 기능을 담당합니다.
    ///
    /// useServingTray 를 끄면 이 파일의 동작이 모두 멈추고 기존 한 손 서빙 방식으로 돌아갑니다.
    ///
    /// 흐름
    /// - 첫 주문이 접수되면 주방 완성 접시 옆에 쟁반을 놓습니다.
    /// - 완성 음식을 집으면(PickupTableOrder) 손 대신 쟁반에 담깁니다(최대 2개).
    /// - 쟁반을 두 손으로 들어 테이블에 내려놓으면 맞는 주문의 음식이 손님 자리에 놓입니다.
    /// - 쏟은 음식은 감점되고 해당 요리를 처음부터 다시 조리합니다.
    /// </summary>
    public partial class SimulationRunner
    {
        [Header("쟁반 서빙")]
        // 2026-12-01: 음식 쟁반은 쓰지 않습니다. 여러 개를 한 번에 나를 때는 바퀴 달린 서빙 카트(SimulationRunner.ServingCart.cs)를 씁니다.
        [Tooltip("(사용 안 함) 음식 쟁반 서빙. 여러 개를 한 번에 나를 때는 서빙 카트를 씁니다.")]
        public bool useServingTray = false;

        [Tooltip("비워 두면 주방 완성 접시 옆에 자동으로 놓습니다. 위치를 직접 지정하려면 연결하세요.")]
        public Transform trayStationOverride;

        [Tooltip("자동 배치 시 완성 접시 줄에서 플레이어 쪽으로 떨어뜨리는 거리(m)입니다.")]
        public float trayStationOffset = 0.6f;

        [Tooltip("테이블에 내려놓은 쟁반의 상판 위 높이(m)입니다. 접시와 겹치지 않게 조절합니다.")]
        public float trayRestHeightOnTable = 0.05f;

        [Tooltip("쟁반이 테이블 가장자리에서 이 거리(m) 안이면 그 테이블에 내려놓은 것으로 봅니다.")]
        public float trayTableMargin = 0.35f;

        private ServingTray servingTray;
        private float nextTrayCreateAttempt;
        private float lastTrayHintTime = -10f;

        private void UpdateServingTray()
        {
            if (!useServingTray)
            {
                if (servingTray != null && servingTray.gameObject.activeSelf)
                {
                    servingTray.gameObject.SetActive(false);
                }
                return;
            }

            if (servingTray == null)
            {
                if (tableOrders.Count == 0) return;
                TryCreateServingTray();
            }
            else if (!servingTray.gameObject.activeSelf)
            {
                servingTray.gameObject.SetActive(true);
            }

        }

        private bool TryCreateServingTray()
        {
            if (Time.time < nextTrayCreateAttempt) return false;
            nextTrayCreateAttempt = Time.time + 5f;

            Vector3 position;
            Quaternion rotation;

            if (trayStationOverride != null)
            {
                position = trayStationOverride.position;
                rotation = trayStationOverride.rotation;
            }
            else
            {
                EnsureKitchenReadyPlateSlots();
                if (kitchenReadyPlateSlots.Count == 0) return false;

                Vector3 center = Vector3.zero;
                foreach (Transform plate in kitchenReadyPlateSlots)
                {
                    center += plate.position;
                }
                center /= kitchenReadyPlateSlots.Count;

                Vector3 line = kitchenReadyPlateSlots[kitchenReadyPlateSlots.Count - 1].position -
                               kitchenReadyPlateSlots[0].position;
                line.y = 0f;
                if (line.sqrMagnitude < 0.0001f) line = Vector3.right;
                line.Normalize();

                // 접시 줄과 직각 방향 중 플레이어가 있는 쪽에 놓습니다.
                Vector3 side = Vector3.Cross(line, Vector3.up);
                if (Camera.main != null &&
                    Vector3.Dot(Camera.main.transform.position - center, side) < 0f)
                {
                    side = -side;
                }

                position = center + side * trayStationOffset;
                position.y = center.y + 0.012f;
                rotation = Quaternion.LookRotation(Vector3.Cross(line, Vector3.up), Vector3.up);
            }

            ServiceEvaluator.Reset();
            servingTray = ServingTray.Create(this, position, rotation);
            Debug.Log($"[Tray] 서빙 쟁반을 {position} 에 배치했습니다.");
            return true;
        }

        /// <summary>
        /// 완성 음식을 집으려 할 때 호출됩니다. 쟁반 모드에서 처리했으면 true,
        /// 쟁반을 쓸 수 없는 상태면 false를 반환해 기존 한 손 방식으로 넘어가게 합니다.
        /// </summary>
        private bool TryLoadFoodOnTray(int tableId, FoodOrderUnit unit)
        {
            if (!useServingTray || servingTray == null || !servingTray.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (servingTray.Contains(unit))
            {
                return true;
            }

            if (servingTray.IsCarried)
            {
                ShowTrayHint("쟁반을 내려놓고 음식을 담아 주세요.");
                return true;
            }

            if (servingTray.Items.Count >= ServingTray.Capacity)
            {
                ShowTrayHint($"쟁반이 가득 찼습니다. (한 번에 {ServingTray.Capacity}개)");
                return true;
            }

            GameObject food = unit.foodObject;
            if (food == null) return true;

            if (Vector3.Distance(servingTray.transform.position, food.transform.position) > 2.5f)
            {
                ShowTrayHint("쟁반을 주방 카운터에 두고 음식을 담아 주세요.");
                return true;
            }

            Transform pickupButton = food.transform.Find("FoodPickupButton");
            if (pickupButton != null)
            {
                Destroy(pickupButton.gameObject);
            }

            if (!servingTray.TryAddItem(tableId, unit, food))
            {
                return true;
            }

            unit.readyKitchenSlotIndex = -1;
            FillNextWaitingReadyFood();
            XRControllerInputBootstrap.SendHaptic(true, 0.2f, 0.05f);
            XRControllerInputBootstrap.SendHaptic(false, 0.2f, 0.05f);
            ShowTrayHint($"{unit.menuName}: {tableId}번 테이블 주문입니다.");
            return true;
        }

        /// <summary>쟁반을 놓은 위치가 테이블 위인지, 주방 거치 위치인지 판정합니다.</summary>
        public bool ResolveTrayDrop(
            ServingTray tray,
            out Vector3 position,
            out Quaternion rotation,
            out int tableId)
        {
            Vector3 current = tray.transform.position;
            Quaternion flat = Quaternion.Euler(0f, tray.transform.eulerAngles.y, 0f);
            position = current;
            rotation = flat;
            tableId = -1;

            float bestDistance = float.MaxValue;
            foreach (KeyValuePair<int, RestaurantTable> pair in restaurantTables)
            {
                RestaurantTable table = pair.Value;
                if (table == null || !TryGetTableTopBounds(table, out Bounds bounds)) continue;

                bool insideX = Mathf.Abs(current.x - bounds.center.x) <=
                               bounds.extents.x + trayTableMargin;
                bool insideZ = Mathf.Abs(current.z - bounds.center.z) <=
                               bounds.extents.z + trayTableMargin;
                bool heightOk = current.y > bounds.max.y - 0.15f &&
                                current.y < bounds.max.y + 0.5f;
                if (!insideX || !insideZ || !heightOk) continue;

                Vector3 offset = current - bounds.center;
                offset.y = 0f;
                if (offset.magnitude < bestDistance)
                {
                    bestDistance = offset.magnitude;
                    tableId = pair.Key;
                    position = new Vector3(
                        current.x, bounds.max.y + trayRestHeightOnTable, current.z);
                }
            }

            if (tableId >= 0) return true;

            Vector3 station = tray.StationPosition;
            Vector3 toStation = current - station;
            toStation.y = 0f;
            if (toStation.magnitude < 0.8f && Mathf.Abs(current.y - station.y) < 0.5f)
            {
                position = station;
                rotation = tray.StationRotation;
                return true;
            }

            return false;
        }

        /// <summary>의자를 제외한 테이블 상판 쪽 렌더러의 영역입니다.</summary>
        private static bool TryGetTableTopBounds(RestaurantTable table, out Bounds bounds)
        {
            bool found = false;
            bounds = new Bounds(table.transform.position, Vector3.zero);

            foreach (Renderer renderer in table.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer.GetComponentInParent<Canvas>() != null ||
                    IsUnderChair(renderer.transform, table.transform))
                {
                    continue;
                }

                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return found;
        }

        private static bool IsUnderChair(Transform target, Transform tableRoot)
        {
            Transform current = target;
            while (current != null && current != tableRoot)
            {
                if (current.name.Contains("Chair")) return true;
                current = current.parent;
            }
            return false;
        }

        /// <summary>테이블에 내려놓은 쟁반의 음식 중 이 테이블 주문을 손님 자리에 놓습니다.</summary>
        public void TrayServeAtTable(ServingTray tray, int tableId)
        {
            bool servedAny = false;
            bool wrongLeft = false;

            foreach (ServingTray.TrayItem item in new List<ServingTray.TrayItem>(tray.Items))
            {
                if (item.food == null || item.unit == null) continue;

                if (item.tableId != tableId)
                {
                    wrongLeft = true;
                    continue;
                }

                // 기존 서빙 로직(접시 생성, 식사 시작 판정)을 그대로 재사용합니다.
                HeldFoodSlot slot = new HeldFoodSlot
                {
                    orderTableId = tableId,
                    unit = item.unit,
                    foodObj = item.food,
                    isHolding = true,
                    isServed = false
                };

                ServeHeldFood(slot, tableId);

                // 서빙이 거부되면(isHolding 유지) 음식은 쟁반에 그대로 둡니다.
                if (!slot.isHolding)
                {
                    tray.RemoveItem(item);
                    servedAny = true;
                }
            }

            if (servedAny)
            {
                XRControllerInputBootstrap.SendHaptic(true, 0.4f, 0.06f);
                XRControllerInputBootstrap.SendHaptic(false, 0.4f, 0.06f);
            }

            if (wrongLeft)
            {
                ServiceEvaluator.AddPenalty(
                    "WrongTable", 3, $"{tableId}번 테이블에 다른 테이블 음식이 남았습니다.");
                ShowTrayHint($"{tableId}번 테이블 주문이 아닌 음식이 쟁반에 남아 있습니다.");
            }
        }

        /// <summary>쏟은 음식은 감점하고 해당 요리를 처음부터 다시 조리합니다.</summary>
        public void OnTrayItemSpilled(ServingTray.TrayItem item)
        {
            if (item == null || item.unit == null) return;

            FoodOrderUnit unit = item.unit;
            ServiceEvaluator.AddPenalty("Spill", 5, $"{item.tableId}번 테이블 {unit.menuName}을(를) 쏟았습니다.");
            hospitalitySpillCount++;
            ShowTrayHint($"{unit.menuName}을(를) 쏟았습니다!\n다시 조리합니다.");

            if (!tableOrders.TryGetValue(item.tableId, out TableOrderData order))
            {
                return;
            }

            unit.foodObject = null;
            unit.readyKitchenSlotIndex = -1;
            unit.isReady = false;
            unit.isCooking = false;
            unit.isServed = false;
            StartCoroutine(CookSingleUnit(order, unit));
        }

        private void ShowTrayHint(string message)
        {
            if (message == null) return;

            // 같은 안내가 연달아 들어오면(손이 음식에 계속 닿는 경우) 한 번만 보여 줍니다.
            if (subtitleText != null && subtitleText.text == message &&
                Time.time - lastTrayHintTime < 1.5f)
            {
                return;
            }

            lastTrayHintTime = Time.time;
            ShowSubtitle(message);
            StartCoroutine(HideTrayHintLater(message, PickupHintSeconds));
        }

        private IEnumerator HideTrayHintLater(string message, float delay)
        {
            yield return new WaitForSeconds(delay);

            // 그 사이 다른 대화가 자막을 쓰고 있으면 건드리지 않습니다.
            if (subtitleText != null && subtitleText.text == message)
            {
                HideSubtitle();
            }
        }
    }
}

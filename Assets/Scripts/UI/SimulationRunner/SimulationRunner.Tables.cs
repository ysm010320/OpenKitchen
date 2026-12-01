using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// SimulationRunner의 테이블 생성과 음식 서빙 기능을 담당
    ///
    /// 주요 기능
    /// - 환경에 배치된 테이블 등록
    /// - 테이블 터치 트리거 생성
    /// - 들고 있는 음식을 테이블 위에 배치
    /// - 카메라 중심 입력을 이용한 서빙 처리
    /// </summary>
    public partial class SimulationRunner
    {
        private static readonly string[] SceneTableNames =
        {
            "Table_0", "Table_1", "Table_2", "Table_3", "Table_4",
            "Table_5", "Table_6", "SM_Long_Dining_Table_URP",
            "SM_Long_Dining_Table_URP (3)", "SM_CS_table_02_URP (11)"
        };

        /// <summary>
        /// 음식을 들고 있는 상태에서 지정한 테이블을 터치하면
        /// 음식을 해당 테이블 위에 배치
        /// </summary>
        public void OnTableTouched(int tableId)
        {
            // 응대 체험: 손에 든 물·기본찬/카드를 내려놓거나 닦기 진행을 셉니다(SimulationRunner.Hospitality.cs).
            HandleHospitalityTableTouch(tableId);

            // 서빙 카트를 가까이 두고 테이블을 터치하면 카트에 실린 그 테이블 음식·물이 한 번에 놓입니다(SimulationRunner.ServingCart.cs).
            TryServeCartAtTable(tableId, false);

            // 주문에 연결된 요리를 들고 있는 손부터 확인합니다.
            // 양손에 서로 다른 테이블 주문이 있을 수 있으므로 맞는 손만 서빙합니다.
            bool matched = false;
            HeldFoodSlot mismatchSlot = null;

            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                if (!slot.isHolding || slot.orderTableId < 0) continue;

                if (slot.orderTableId == tableId)
                {
                    ServeHeldFood(slot, tableId);
                    matched = true;
                }
                else if (mismatchSlot == null)
                {
                    mismatchSlot = slot;
                }
            }

            if (matched)
            {
                return;
            }

            if (mismatchSlot != null)
            {
                ShowSubtitle(
                    $"잘못된 테이블입니다. {mismatchSlot.unit?.menuName}은 " +
                    $"{mismatchSlot.orderTableId}번 테이블 주문입니다."
                );
                return;
            }

            // 주문에 연결되지 않은 단일 음식(구형 MakeFood/WaitFood 흐름)을 나르는 손을 찾습니다.
            HeldFoodSlot legacySlot =
                rightHandFood.isHolding && rightHandFood.orderTableId < 0 ? rightHandFood :
                leftHandFood.isHolding && leftHandFood.orderTableId < 0 ? leftHandFood :
                null;

            if (
                legacySlot != null &&
                !legacySlot.isServed &&
                legacySlot.foodObj != null &&
                tables.ContainsKey(tableId)
            )
            {
                legacySlot.isServed = true;

                legacySlot.foodObj.transform.SetParent(
                    null,
                    true
                );

                Vector3 tablePos =
                    tables[tableId]
                        .transform.position;

                legacySlot.foodObj.transform.position =
                    new Vector3(
                        tablePos.x,
                        tablePos.y + 1f,
                        tablePos.z
                    );

                SphereCollider sc =
                    legacySlot.foodObj
                        .GetComponent<SphereCollider>();

                if (sc != null)
                {
                    sc.enabled = false;
                }

                legacySlot.isHolding = false;

                Debug.Log(
                    $"[Serving] 음식이 테이블 " +
                    $"{tableId}에 놓였습니다."
                );
            }
        }

        /// <summary>
        /// 환경에 미리 배치된 테이블을 찾아 등록하고,
        /// 필요한 경우 터치 트리거를 자동 생성
        /// </summary>
        private void CreatePreplacedTable(int tableId)
        {
            if (tableId < 0 || tableId >= SceneTableNames.Length)
            {
                Debug.LogError($"등록되지 않은 테이블 ID: {tableId}");
                return;
            }

            string tableName = SceneTableNames[tableId];

            Transform tableTrans =
                FindInEnvironment(tableName);

            if (tableTrans == null)
            {
                Debug.LogError(
                    $"{tableName}이 없습니다. " +
                    $"새 환경 프리팹 안에 {tableName} " +
                    "오브젝트를 만들어주세요."
                );

                return;
            }

            GameObject tableObj =
                tableTrans.gameObject;

            Transform trigObj =
                tableObj.transform.Find(
                    "TableTouchTrigger"
                );

            if (trigObj == null)
            {
                GameObject newTrig =
                    new GameObject(
                        "TableTouchTrigger"
                    );

                newTrig.transform.SetParent(
                    tableObj.transform,
                    false
                );

                BoxCollider trigCol =
                    newTrig.AddComponent<BoxCollider>();

                trigCol.isTrigger = true;
                trigCol.size =
                    new Vector3(1.2f, 1.5f, 1.2f);

                TouchTableTrigger ttt =
                    newTrig.AddComponent<TouchTableTrigger>();

                ttt.runner = this;
                ttt.tableId = tableId;
            }

            tables[tableId] = tableObj;
            tableOccupancies[tableId] = 0;

            RestaurantTable restaurantTable =
                tableObj.GetComponent<RestaurantTable>();

            if (restaurantTable == null)
            {
                restaurantTable =
                    tableObj.AddComponent<RestaurantTable>();
            }

            int capacity = tableId <= 3 ? 4 : 6;
            restaurantTable.Initialize(tableId, capacity);
            restaurantTable.ApplyPlacementSettings(
                guestPlacement ?? GuestPlacementSettings.Default
            );
            restaurantTables[tableId] = restaurantTable;
        }

        private RestaurantTable FindBestAvailableTable(int teamSize)
        {
            RestaurantTable best = null;

            foreach (RestaurantTable table in restaurantTables.Values)
            {
                if (table == null || !table.CanFit(teamSize))
                {
                    continue;
                }

                if (best == null || table.capacity < best.capacity)
                {
                    best = table;
                }
                else if (
                    table.capacity == best.capacity &&
                    Random.value < 0.5f
                )
                {
                    best = table;
                }
            }

            return best;
        }

        private IEnumerator MoveTeamToTable(
            List<TestGuest> team,
            RestaurantTable table
        )
        {
            table.Reserve();
            List<TestGuest> assignedGuests = new List<TestGuest>();
            int pendingMoves = 0;

            for (int i = 0; i < team.Count; i++)
            {
                TestGuest guest = team[i];
                Transform seat = table.GetSeat(i);

                if (guest == null || seat == null)
                {
                    continue;
                }

                assignedGuests.Add(guest);
                pendingMoves++;
                guest.MoveToSeat(
                    table.tableId,
                    i,
                    seat,
                    () => guest.Sit(() => pendingMoves--));
            }

            tableOccupancies[table.tableId] = assignedGuests.Count;

            while (pendingMoves > 0)
            {
                yield return null;
            }
        }

        /// <summary>
        /// 음식을 들고 있는 동안 마우스 또는 E키 입력을 확인하여
        /// 카메라 중심의 테이블에 음식을 서빙
        /// </summary>
        private void UpdateFoodServingInput()
        {
            bool anyHandHoldingUnserved =
                (rightHandFood.isHolding && !rightHandFood.isServed) ||
                (leftHandFood.isHolding && !leftHandFood.isServed);

            if (
                !anyHandHoldingUnserved ||
                Camera.main == null
            )
            {
                return;
            }

            bool clickedServe = false;
            bool mouseClicked = false;
            Ray controllerRay = default;
            bool hasControllerRay =
                XRControllerInputBootstrap.TryGetTriggerRayThisFrame(
                    out controllerRay);
            clickedServe |= hasControllerRay;

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(0))
            {
                clickedServe = true;
                mouseClicked = true;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                clickedServe = true;
            }
#endif

#if ENABLE_INPUT_SYSTEM
            if (
                UnityEngine.InputSystem.Mouse.current != null &&
                UnityEngine.InputSystem.Mouse.current
                    .leftButton.wasPressedThisFrame
            )
            {
                clickedServe = true;
                mouseClicked = true;
            }

            if (
                UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current
                    .eKey.wasPressedThisFrame
            )
            {
                clickedServe = true;
            }
#endif

            if (!clickedServe)
            {
                return;
            }

            // 컨트롤러 레이 → 마우스 클릭이면 커서 위치 → E 키면 화면 가운데
            Ray ray = hasControllerRay
                ? controllerRay
                : mouseClicked
                    ? GetMouseScreenRay()
                    : Camera.main.ScreenPointToRay(
                        new Vector3(
                            Screen.width / 2f,
                            Screen.height / 2f,
                            0
                        ));

            RaycastHit[] hits = Physics.RaycastAll(
                ray,
                10f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
            System.Array.Sort(hits,
                (left, right) => left.distance.CompareTo(right.distance));

            bool tableFound = false;
            foreach (RaycastHit hit in hits)
            {
                if (
                    (rightHandFood.foodObj != null &&
                        hit.transform.IsChildOf(rightHandFood.foodObj.transform)) ||
                    (leftHandFood.foodObj != null &&
                        hit.transform.IsChildOf(leftHandFood.foodObj.transform))
                )
                {
                    continue;
                }

                foreach (
                    KeyValuePair<int, GameObject> kv
                    in tables
                )
                {
                    if (
                        hit.transform ==
                            kv.Value.transform ||
                        hit.transform.IsChildOf(
                            kv.Value.transform
                        )
                    )
                    {
                        OnTableTouched(kv.Key);
                        tableFound = true;
                        break;
                    }
                }

                if (tableFound)
                {
                    break;
                }
            }

            if (!tableFound && !hasControllerRay)
            {
                foreach (
                    KeyValuePair<int, GameObject> kv
                    in tables
                )
                {
                    float dist =
                        Vector3.Distance(
                            Camera.main.transform.position,
                            kv.Value.transform.position
                        );

                    if (dist < 3f)
                    {
                        OnTableTouched(kv.Key);
                        break;
                    }
                }
            }


            // VR 레이가 접시, 의자 또는 테이블 장식에 먼저 막혀도
            // 레이 가까이에 있는 주문 대상 테이블로 음식을 놓습니다.
            if (!tableFound && hasControllerRay)
            {
                foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
                {
                    if (!slot.isHolding) continue;

                    int targetTableId = slot.orderTableId;
                    if (targetTableId < 0 || !tables.ContainsKey(targetTableId))
                    {
                        continue;
                    }

                    GameObject target = tables[targetTableId];
                    Vector3 toTable = target.transform.position - ray.origin;
                    float forwardDistance = Vector3.Dot(toTable, ray.direction);
                    Vector3 closestPoint = ray.origin +
                        ray.direction * Mathf.Max(0f, forwardDistance);
                    float rayDistance = Vector3.Distance(
                        closestPoint,
                        target.transform.position);

                    if (forwardDistance >= 0f && forwardDistance <= 10f &&
                        rayDistance <= 1.6f)
                    {
                        OnTableTouched(targetTableId);
                    }
                }
            }
        }
    }
}

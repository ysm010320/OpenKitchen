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
        /// <summary>
        /// 음식을 들고 있는 상태에서 지정한 테이블을 터치하면
        /// 음식을 해당 테이블 위에 배치
        /// </summary>
        public void OnTableTouched(int tableId)
        {
            if (heldTableOrderId >= 0)
            {
                ServeTableOrder(tableId);
                return;
            }

            if (isHoldingFood && !isFoodServed)
            {
                if (
                    heldFoodObj != null &&
                    tables.ContainsKey(tableId)
                )
                {
                    isFoodServed = true;

                    heldFoodObj.transform.SetParent(
                        null,
                        true
                    );

                    Vector3 tablePos =
                        tables[tableId]
                            .transform.position;

                    heldFoodObj.transform.position =
                        new Vector3(
                            tablePos.x,
                            tablePos.y + 1f,
                            tablePos.z
                        );

                    SphereCollider sc =
                        heldFoodObj
                            .GetComponent<SphereCollider>();

                    if (sc != null)
                    {
                        sc.enabled = false;
                    }

                    isHoldingFood = false;

                    Debug.Log(
                        $"[Serving] 음식이 테이블 " +
                        $"{tableId}에 놓였습니다."
                    );
                }
            }
        }

        /// <summary>
        /// 환경에 미리 배치된 테이블을 찾아 등록하고,
        /// 필요한 경우 터치 트리거를 자동 생성
        /// </summary>
        private void CreatePreplacedTable(int tableId)
        {
            string tableName =
                $"Table_{tableId}";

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
            tableOccupancies[table.tableId] = team.Count;

            int pending = 0;

            for (int i = 0; i < team.Count; i++)
            {
                TestGuest guest = team[i];
                Transform seat = table.GetSeat(i);

                if (guest == null || seat == null)
                {
                    continue;
                }

                pending++;
                guest.MoveToSeat(table.tableId, i, seat, () => pending--);
            }

            while (pending > 0)
            {
                yield return null;
            }

            foreach (TestGuest guest in team)
            {
                if (guest == null)
                {
                    continue;
                }

                pending++;
                guest.Sit(() => pending--);
            }

            while (pending > 0)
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
            if (
                !isHoldingFood ||
                isFoodServed ||
                Camera.main == null
            )
            {
                return;
            }

            bool clickedServe = false;

#if ENABLE_LEGACY_INPUT_MANAGER
            if (
                Input.GetMouseButtonDown(0) ||
                Input.GetKeyDown(KeyCode.E)
            )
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

            Ray ray =
                Camera.main.ScreenPointToRay(
                    new Vector3(
                        Screen.width / 2f,
                        Screen.height / 2f,
                        0
                    )
                );

            if (
                Physics.Raycast(
                    ray,
                    out RaycastHit hit,
                    5f
                )
            )
            {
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
                        break;
                    }
                }
            }
            else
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
        }
    }
}

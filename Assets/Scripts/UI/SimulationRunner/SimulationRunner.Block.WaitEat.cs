using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// 대기 및 식사 완료 블록 실행 기능입니다.
    ///
    /// 담당 블록
    /// - WaitNextGuest
    /// - EatFood
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 다음 손님 진행 전 지정된 시간만큼 대기합니다.
        /// </summary>
        private IEnumerator ExecuteWaitNextGuestBlock(
            CommandData cmd
        )
        {
            Debug.Log(
                $"다음 손님 {cmd.count}초 대기"
            );

            yield return new WaitForSeconds(
                cmd.count
            );
        }

        /// <summary>
        /// 식사 시간을 대기하고 종료 대화를 표시한 뒤,
        /// 현재 손님과 테이블 점유 정보를 초기화합니다.
        /// </summary>
        private IEnumerator ExecuteEatFoodBlock(
            CommandData cmd
        )
        {
            ShowGuestSubtitle(
                "손님: 맛있게 먹겠습니다."
            );

            yield return new WaitForSeconds(
                Mathf.Max(1, cmd.count)
            );

            foreach (TableOrderData order in tableOrders.Values)
                RecordOrderResult(order, !order.incidentFailed);

            ShowGuestSubtitle(
                "손님: 감사합니다! 잘 먹었습니다."
            );

            yield return StartCoroutine(
                WaitDialogueAdvance(true)
            );

            HideGuestSubtitle();

            Vector3 exitPosition = guestSpawnPoint != null
                ? guestSpawnPoint.position
                : transform.position;

            // 다른 퇴장 경로와 같이 정문을 지나 처음 스폰점까지 걸어간 뒤 사라집니다.
            foreach (TestGuest guest in activeGuests)
            {
                if (guest == null)
                {
                    continue;
                }

                TestGuest leavingGuest = guest;
                leavingGuest.SetState(GuestState.Leaving);
                leavingGuest.LeaveRestaurant(exitPosition, () =>
                {
                    if (leavingGuest != null)
                    {
                        Destroy(leavingGuest.gameObject);
                    }
                });
            }

            activeGuests.Clear();
            currentTeamGuests.Clear();
            guestTeams.Clear();

            foreach (
                int tableId
                in new List<int>(
                    tableOccupancies.Keys
                )
            )
            {
                tableOccupancies[tableId] = 0;
            }

            foreach (RestaurantTable table in restaurantTables.Values)
            {
                if (table != null)
                {
                    table.Release();
                }
            }

            // 구형 식사 블록으로 손님을 모두 내보낼 때도 테이블별 창과 주문 기록을 비웠음.
            foreach (int tableId in new List<int>(tableOrders.Keys))
            {
                tableOrders.TryGetValue(tableId, out TableOrderData order);
                ClearTableOrderVisuals(tableId);
                DestroyOrderFoodObjects(order);
            }

            if (guestCanvasObj != null)
            {
                Destroy(guestCanvasObj);
                guestCanvasObj = null;
            }
        }
    }
}

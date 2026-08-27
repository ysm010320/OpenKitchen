using System.Collections;
using UnityEngine;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// 테이블 이동 및 착석 블록 실행 기능입니다.
    ///
    /// 담당 블록
    /// - MoveToTable
    /// - Sit
    /// </summary>
    public partial class SimulationRunner
    {
        /// <summary>
        /// 아직 테이블이 정해지지 않은 손님을
        /// 지정한 테이블의 빈 좌석으로 이동시킵니다.
        /// </summary>
        private IEnumerator ExecuteMoveToTableBlock(
            CommandData cmd
        )
        {
            if (!tables.ContainsKey(cmd.tableId))
            {
                CreatePreplacedTable(cmd.tableId);
            }

            if (!restaurantTables.TryGetValue(cmd.tableId, out RestaurantTable restaurantTable))
            {
                yield break;
            }

            int pendingMoves = 0;

            foreach (TestGuest guest in activeGuests)
            {
                if (guest.currentTableId != -1)
                {
                    continue;
                }

                if (
                    tableOccupancies[cmd.tableId] >= restaurantTable.capacity
                )
                {
                    Debug.Log(
                        $"Guest {guest.name}는 테이블 " +
                        $"{cmd.tableId} 정원 초과로 대기합니다."
                    );

                    continue;
                }

                int assignedSeat =
                    tableOccupancies[cmd.tableId];

                Transform seatTransform = restaurantTable.GetSeat(assignedSeat);
                if (seatTransform == null)
                {
                    Debug.LogWarning(
                        $"Guest {guest.name}의 좌석 {assignedSeat}을 찾지 못했습니다."
                    );
                    continue;
                }

                tableOccupancies[cmd.tableId]++;
                pendingMoves++;

                guest.MoveToSeat(
                    cmd.tableId,
                    assignedSeat,
                    seatTransform,
                    () =>
                    {
                        guest.Sit(() => pendingMoves--);
                    }
                );
            }

            while (pendingMoves > 0)
            {
                yield return null;
            }
        }

        /// <summary>
        /// 테이블에 도착한 모든 손님에게
        /// 착석 동작을 실행합니다.
        /// </summary>
        private IEnumerator ExecuteSitBlock(
            CommandData cmd
        )
        {
            int pendingSits = 0;

            foreach (TestGuest guest in activeGuests)
            {
                if (guest.currentTableId == -1)
                {
                    continue;
                }

                pendingSits++;

                guest.Sit(
                    () =>
                    {
                        pendingSits--;
                    }
                );
            }

            while (pendingSits > 0)
            {
                yield return null;
            }
        }
    }
}

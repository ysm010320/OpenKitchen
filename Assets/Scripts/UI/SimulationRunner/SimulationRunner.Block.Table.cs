using System.Collections;
using System.Collections.Generic;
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

            // 손님은 같이 입장한 세트(팀) 단위로 한 테이블에 함께 앉아야
            // 하므로, 개별 손님이 아니라 아직 자리를 못 받은 세트 단위로
            // 처리합니다.
            List<List<TestGuest>> pendingTeams = CollectUnassignedGuestTeams();
            List<List<TestGuest>> overflowTeams = new List<List<TestGuest>>();
            int[] pendingMoves = { 0 };

            foreach (List<TestGuest> team in pendingTeams)
            {
                int availableSeats =
                    restaurantTable.capacity - tableOccupancies[cmd.tableId];

                if (team.Count > availableSeats)
                {
                    Debug.Log(
                        $"{team.Count}명 세트는 테이블 " +
                        $"{cmd.tableId} 정원 초과로 대기합니다."
                    );

                    // 세트가 흩어지지 않도록, 자리가 없다고 일부만 앉히지
                    // 않고 세트 전체를 대기 목록에 남겨둡니다.
                    overflowTeams.Add(team);
                    continue;
                }

                SeatTeamAtTable(team, cmd.tableId, restaurantTable, pendingMoves);
            }

            while (pendingMoves[0] > 0)
            {
                yield return null;
            }

            // 정원 초과로 못 앉은 세트는 이후 블록(착석, 주문 등)의 진행을
            // 막지 않도록 별도 코루틴으로 분리해 테이블이 빌 때마다 앉힙니다.
            if (overflowTeams.Count > 0)
            {
                StartCoroutine(
                    SeatOverflowTeamsWhenAvailable(
                        cmd.tableId,
                        restaurantTable,
                        overflowTeams
                    )
                );
            }
        }

        /// <summary>
        /// 아직 어느 테이블에도 배정되지 않은 손님을 세트(팀) 단위로
        /// 모읍니다. 세트로 기록되지 않은 손님은 혼자만의 세트로
        /// 취급해 누락 없이 처리합니다.
        /// </summary>
        private List<List<TestGuest>> CollectUnassignedGuestTeams()
        {
            List<List<TestGuest>> result = new List<List<TestGuest>>();
            HashSet<TestGuest> covered = new HashSet<TestGuest>();

            foreach (List<TestGuest> team in guestTeams)
            {
                if (team == null || team.Count == 0) continue;
                if (!team.TrueForAll(
                    guest => guest != null && guest.currentTableId == -1)) continue;

                result.Add(team);
                foreach (TestGuest guest in team) covered.Add(guest);
            }

            foreach (TestGuest guest in activeGuests)
            {
                if (guest == null || guest.currentTableId != -1) continue;
                if (covered.Contains(guest)) continue;
                result.Add(new List<TestGuest> { guest });
            }

            return result;
        }

        /// <summary>
        /// 세트 전체를 한 테이블의 연속된 좌석에 함께 앉힙니다.
        /// </summary>
        private void SeatTeamAtTable(
            List<TestGuest> team,
            int tableId,
            RestaurantTable restaurantTable,
            int[] pendingMoves
        )
        {
            foreach (TestGuest guest in team)
            {
                int assignedSeat = tableOccupancies[tableId];
                Transform seatTransform = restaurantTable.GetSeat(assignedSeat);
                if (seatTransform == null)
                {
                    Debug.LogWarning(
                        $"Guest {guest.name}의 좌석 {assignedSeat}을 찾지 못했습니다."
                    );
                    continue;
                }

                tableOccupancies[tableId]++;
                pendingMoves[0]++;

                guest.MoveToSeat(
                    tableId,
                    assignedSeat,
                    seatTransform,
                    () =>
                    {
                        guest.Sit(() => pendingMoves[0]--);
                    }
                );
            }
        }

        /// <summary>
        /// 정원 초과로 대기 중인 손님 세트를 지정된 테이블에 세트 전체가
        /// 함께 앉을 수 있는 빈 자리가 생길 때마다 앉힙니다. 시뮬레이션의
        /// 다른 진행을 막지 않도록 MoveToTable과 분리된 코루틴으로
        /// 실행됩니다.
        /// </summary>
        private IEnumerator SeatOverflowTeamsWhenAvailable(
            int tableId,
            RestaurantTable restaurantTable,
            List<List<TestGuest>> waitingTeams
        )
        {
            while (waitingTeams.Count > 0)
            {
                for (int i = waitingTeams.Count - 1; i >= 0; i--)
                {
                    List<TestGuest> team = waitingTeams[i];
                    team.RemoveAll(guest => guest == null);

                    if (
                        team.Count == 0 ||
                        !team.TrueForAll(guest => guest.currentTableId == -1)
                    )
                    {
                        waitingTeams.RemoveAt(i);
                        continue;
                    }

                    int availableSeats =
                        restaurantTable.capacity - tableOccupancies[tableId];

                    if (team.Count > availableSeats)
                    {
                        continue;
                    }

                    waitingTeams.RemoveAt(i);

                    Debug.Log(
                        $"{team.Count}명 세트가 테이블 {tableId}의 빈 자리로 " +
                        "함께 입장합니다."
                    );

                    foreach (TestGuest guest in team)
                    {
                        int assignedSeat = tableOccupancies[tableId];
                        Transform seatTransform = restaurantTable.GetSeat(assignedSeat);
                        if (seatTransform == null) continue;

                        tableOccupancies[tableId]++;

                        TestGuest seatedGuest = guest;
                        seatedGuest.MoveToSeat(
                            tableId,
                            assignedSeat,
                            seatTransform,
                            () => seatedGuest.Sit(null)
                        );
                    }
                }

                if (waitingTeams.Count > 0)
                {
                    yield return new WaitForSeconds(0.5f);
                }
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

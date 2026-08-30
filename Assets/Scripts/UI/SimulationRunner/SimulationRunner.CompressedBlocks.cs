using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Text;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// 축약된 블록을 기존 세부 실행 기능과 팀/자동 착석 시스템에 연결합니다.
    /// </summary>
    public partial class SimulationRunner
    {
        private IEnumerator ExecuteGuestArrivalBlock(CommandData cmd)
        {
            int minSize = Mathf.Clamp(cmd.minTeamSize, 1, 6);
            int maxSize = Mathf.Clamp(cmd.maxTeamSize, minSize, 6);
            int legacyTeamCount = Mathf.Clamp(cmd.teamCount, 1, 20);
            int targetGuestCount = Mathf.Max(0, cmd.totalGuestCount);
            bool percentMode = targetGuestCount > 0;

            List<int> allowedSizes = new List<int>();
            if (cmd.allowedTeamSizes != null)
            {
                foreach (int size in cmd.allowedTeamSizes)
                {
                    if (size >= 1 && size <= 6 && !allowedSizes.Contains(size))
                    {
                        allowedSizes.Add(size);
                    }
                }
            }

            if (allowedSizes.Count == 0)
            {
                for (int size = minSize; size <= maxSize; size++)
                {
                    allowedSizes.Add(size);
                }
            }

            expectedTableOrderCount = 0;
            initialConfiguredGuestCount = percentMode
                ? targetGuestCount
                : 0;
            arrivalSequenceCompleted = false;
            int spawnedGuestCount = 0;
            int createdTeamCount = 0;

            while (
                percentMode
                    ? spawnedGuestCount < targetGuestCount
                    : createdTeamCount < legacyTeamCount
            )
            {
                currentTeamGuests.Clear();
                int remaining = percentMode
                    ? targetGuestCount - spawnedGuestCount
                    : 6;

                List<int> candidates = allowedSizes.FindAll(
                    size => size <= remaining
                );

                int teamSize = candidates.Count > 0
                    ? candidates[Random.Range(0, candidates.Count)]
                    : Mathf.Clamp(remaining, 1, 6);

                // 빈 좌석이 생기기 전에 손님부터 생성하면 입구에 계속 쌓이거나
                // 좌석 수보다 큰 팀이 영원히 대기합니다. 입장 전에 맞는 테이블을 확보합니다.
                int maximumCapacity = 0;
                foreach (RestaurantTable candidateTable in restaurantTables.Values)
                {
                    if (candidateTable != null)
                        maximumCapacity = Mathf.Max(
                            maximumCapacity,
                            Mathf.Min(candidateTable.capacity, candidateTable.seats.Count));
                }
                if (maximumCapacity > 0)
                    teamSize = Mathf.Min(teamSize, maximumCapacity);

                RestaurantTable table = FindBestAvailableTable(teamSize);
                while (table == null)
                {
                    yield return new WaitForSeconds(0.5f);
                    table = FindBestAvailableTable(teamSize);
                }

                List<TestGuest> team = new List<TestGuest>(teamSize);

                for (int i = 0; i < teamSize; i++)
                {
                    TestGuest guest = CreatePopulationGuest(
                        Random.value < 0.5f,
                        activeGuests.Count
                    );
                    if (guest == null)
                    {
                        continue;
                    }

                    activeGuests.Add(guest);
                    currentTeamGuests.Add(guest);
                    team.Add(guest);
                }

                guestTeams.Add(team);
                Debug.Log($"[GuestArrival] {team.Count}명 팀이 입장했습니다.");

                yield return StartCoroutine(MoveTeamToTable(team, table));
                table.ShowOrderButton(GetKoreanUIFont());
                expectedTableOrderCount++;
                spawnedGuestCount += team.Count;
                createdTeamCount++;

                Debug.Log(
                    $"[GuestArrival] {team.Count}명 팀이 Table_{table.tableId}에 착석했습니다."
                );

                bool hasMoreTeams = percentMode
                    ? spawnedGuestCount < targetGuestCount
                    : createdTeamCount < legacyTeamCount;

                if (hasMoreTeams)
                {
                    float nextArrivalDelay = Random.Range(
                        Mathf.Max(0f, cmd.teamInterval),
                        Mathf.Max(cmd.teamInterval, cmd.maxTeamInterval)
                    );

                    yield return new WaitForSeconds(
                        nextArrivalDelay
                    );
                }
            }

            initialConfiguredGuestCount = spawnedGuestCount;
            arrivalSequenceCompleted = true;
        }

        private IEnumerator ExecuteAutoSeatBlock(CommandData cmd)
        {
            foreach (List<TestGuest> team in guestTeams)
            {
                if (team.Count == 0 || team[0] == null || team[0].currentTableId >= 0)
                {
                    continue;
                }

                RestaurantTable table = FindBestAvailableTable(team.Count);
                if (table == null)
                {
                    Debug.LogWarning(
                        $"[AutoSeat] {team.Count}명 팀이 앉을 빈 테이블이 없어 대기합니다."
                    );
                    continue;
                }

                yield return StartCoroutine(MoveTeamToTable(team, table));
                Debug.Log($"[AutoSeat] {team.Count}명 팀을 Table_{table.tableId}에 배정했습니다.");
            }
        }

        private IEnumerator ExecuteGuestOrderBlock(CommandData cmd)
        {
            int handledTableCount = 0;

            while (
                !arrivalSequenceCompleted ||
                handledTableCount < expectedTableOrderCount
            )
            {
                RestaurantTable requestedTable = null;

                foreach (RestaurantTable table in restaurantTables.Values)
                {
                    if (
                        table != null &&
                        table.OrderRequested &&
                        !table.HasTakenOrder
                    )
                    {
                        requestedTable = table;
                        break;
                    }
                }

                if (requestedTable == null)
                {
                    yield return null;
                    continue;
                }

                requestedTable.ConsumeOrderRequest();
                requestedTable.HasTakenOrder = true;
                currentTeamGuests.Clear();

                foreach (TestGuest guest in activeGuests)
                {
                    if (
                        guest != null &&
                        guest.currentTableId == requestedTable.tableId
                    )
                    {
                        currentTeamGuests.Add(guest);
                    }
                }

                if (currentTeamGuests.Count > 0)
                {
                    CreateGuestSubtitleUI(currentTeamGuests[0].transform);
                }

                ShowSubtitle(
                    "직원: 주문하시겠어요?\n" +
                    "<size=30>(클릭 또는 컨트롤러 버튼을 누르세요.)</size>"
                );

                yield return StartCoroutine(WaitDialogueAdvance(true));
                HideSubtitle();

                string[] menus =
                    cmd.menuOptions != null && cmd.menuOptions.Length > 0
                        ? cmd.menuOptions
                        : new string[] { "치킨" };

                // 대화 시점의 activeGuests 조회가 한 프레임 늦거나 일부 손님만
                // 반환하더라도, 착석 완료 때 기록한 테이블 점유 인원수를 기준으로
                // 손님 한 명당 메뉴 하나를 반드시 생성합니다.
                int seatedGuestCount = currentTeamGuests.Count;
                seatedGuestCount = Mathf.Max(
                    seatedGuestCount, requestedTable.OccupiedGuestCount);
                if (tableOccupancies.TryGetValue(
                    requestedTable.tableId, out int recordedOccupancy))
                {
                    seatedGuestCount = Mathf.Max(
                        seatedGuestCount, recordedOccupancy);
                }
                seatedGuestCount = Mathf.Clamp(
                    seatedGuestCount, 1, requestedTable.capacity);

                List<string> orderedMenus = new List<string>(seatedGuestCount);
                float selectedCookTime = 1f;
                for (int guestIndex = 0; guestIndex < seatedGuestCount; guestIndex++)
                {
                    int menuIndex = Random.Range(0, menus.Length);
                    orderedMenus.Add(menus[menuIndex]);
                    float cookTime = cmd.menuCookTimes != null &&
                        menuIndex < cmd.menuCookTimes.Length
                            ? cmd.menuCookTimes[menuIndex]
                            : 10f;
                    selectedCookTime = Mathf.Max(selectedCookTime, cookTime);
                }

                string orderSummary = BuildMenuOrderSummary(orderedMenus);
                string guestOrderDialogue =
                    $"손님: 저희 {seatedGuestCount}명이에요. " +
                    $"{orderSummary} 주세요.";

                Debug.Log(
                    $"[MultiGuestOrder] Table_{requestedTable.tableId} | " +
                    $"인원={seatedGuestCount} | 주문={orderSummary} | " +
                    $"대화={guestOrderDialogue}");

                TableOrderData newOrder = new TableOrderData
                {
                    tableId = requestedTable.tableId,
                    menuName = orderSummary,
                    menuNames = orderedMenus,
                    cookDuration = Mathf.Max(1f, selectedCookTime)
                };

                tableOrders[requestedTable.tableId] = newOrder;
                foreach (TestGuest guest in currentTeamGuests)
                {
                    if (guest != null)
                    {
                        guest.BeginWaitingForFood();
                    }
                }
                StartCoroutine(CookSingleTableOrder(newOrder));

                ShowGuestSubtitle(guestOrderDialogue);
                yield return StartCoroutine(WaitDialogueAdvance(true));
                HideGuestSubtitle();

                ShowSubtitle(
                    $"직원: 네, {orderSummary} 준비해 드리겠습니다."
                );
                yield return StartCoroutine(WaitDialogueAdvance(true));
                HideSubtitle();
                handledTableCount++;
            }
        }

        private static string BuildMenuOrderSummary(List<string> orderedMenus)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            List<string> order = new List<string>();
            foreach (string menu in orderedMenus)
            {
                if (!counts.ContainsKey(menu))
                {
                    counts[menu] = 0;
                    order.Add(menu);
                }
                counts[menu]++;
            }

            List<string> parts = new List<string>();
            foreach (string menu in order)
            {
                parts.Add($"{menu} {counts[menu]}개");
            }
            return string.Join("랑 ", parts);
        }

        private IEnumerator ExecuteCookFoodBlock(CommandData cmd)
        {
            if (tableOrders.Count == 0)
            {
                Debug.LogWarning("[CookFood] 접수된 테이블 주문이 없습니다.");
                yield break;
            }

            bool allReady = false;

            while (!allReady)
            {
                allReady = true;
                StringBuilder status = new StringBuilder("주방 주문 현황\n");

                foreach (TableOrderData order in tableOrders.Values)
                {
                    allReady &= order.isReady;
                    int percent = Mathf.RoundToInt(
                        Mathf.Clamp01(order.Progress) * 100f
                    );

                    status.AppendLine(
                        $"Table_{order.tableId} | {order.menuName} | " +
                        (order.isReady ? "완료" : $"{percent}%")
                    );
                }

                ShowSubtitle(status.ToString());
                yield return null;
            }

            yield return new WaitForSeconds(1f);
            HideSubtitle();
        }

        private IEnumerator ExecuteServeAndEatBlock(CommandData cmd)
        {
            tableEatingDuration = Mathf.Max(1f, cmd.count);
            ShowSubtitle(
                "완성된 음식을 조리대에서 선택해 주문한 테이블로 서빙하세요."
            );

            bool allFinished = false;
            while (!allFinished)
            {
                allFinished = tableOrders.Count > 0;

                foreach (TableOrderData order in tableOrders.Values)
                {
                    allFinished &= order.isFinished;
                }

                yield return null;
            }

            HideSubtitle();
        }
    }
}

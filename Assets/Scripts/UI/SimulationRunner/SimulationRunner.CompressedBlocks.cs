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

                // 테이블에 앉은 손님 한 명당 요리 하나를 무작위 메뉴로 배정합니다.
                // 등록된 메뉴가 여러 개면 같은 테이블 안에서도 서로 다른 요리가 섞여 나올 수 있습니다.
                int guestCount = Mathf.Max(1, currentTeamGuests.Count);
                List<FoodOrderUnit> units = new List<FoodOrderUnit>(guestCount);
                for (int i = 0; i < guestCount; i++)
                {
                    int selectedMenuIndex = Random.Range(0, menus.Length);
                    string selectedMenu = SimulationFoodMenus.Normalize(
                        menus[selectedMenuIndex]);

                    float selectedCookTime = 10f;
                    if (
                        cmd.menuCookTimes != null &&
                        selectedMenuIndex < cmd.menuCookTimes.Length
                    )
                    {
                        selectedCookTime = cmd.menuCookTimes[selectedMenuIndex];
                    }

                    float selectedEatTime = 0f;
                    if (
                        cmd.menuEatTimes != null &&
                        selectedMenuIndex < cmd.menuEatTimes.Length &&
                        cmd.menuEatTimes[selectedMenuIndex] > 0f
                    )
                    {
                        selectedEatTime = cmd.menuEatTimes[selectedMenuIndex];
                    }

                    TestGuest orderingGuest = i < currentTeamGuests.Count
                        ? currentTeamGuests[i]
                        : null;

                    bool hasOriginalCookMinutes = cmd.menuCookReportSeconds != null &&
                        selectedMenuIndex < cmd.menuCookReportSeconds.Length &&
                        cmd.menuCookReportSeconds[selectedMenuIndex] > 0f;
                    // 시간 압축 시 10분 설정은 실행 시간 10초가 됩니다.
                    // 원래 분 설정의 초 환산값과 실행 시간이 같을 때만 분으로 표시합니다.
                    bool reportCookInMinutes = hasOriginalCookMinutes &&
                        Mathf.Approximately(cmd.menuCookReportSeconds[selectedMenuIndex],
                            selectedCookTime);

                    units.Add(new FoodOrderUnit
                    {
                        menuName = selectedMenu,
                        cookDuration = Mathf.Max(1f, selectedCookTime),
                        reportCookSeconds = Mathf.Max(1f, selectedCookTime),
                        reportCookInMinutes = reportCookInMinutes,
                        eatDuration = selectedEatTime > 0f
                            ? Mathf.Max(1f, selectedEatTime)
                            : 0f,
                        guestSeatIndex = orderingGuest != null
                            ? orderingGuest.seatIndex
                            : i
                    });
                }

                TableOrderData newOrder = new TableOrderData
                {
                    tableId = requestedTable.tableId,
                    units = units
                };

                tableOrders[requestedTable.tableId] = newOrder;
                RecordAcceptedOrder(newOrder);
                AudioManager.Instance.PlayGuestOrder();
                CountOrderedDishes(newOrder);
                foreach (TestGuest guest in currentTeamGuests)
                {
                    if (guest != null)
                    {
                        guest.BeginWaitingForFood();
                    }
                }
                StartCookingOrder(newOrder);

                string orderSummary = newOrder.BuildSummary();
                ShowGuestSubtitle($"손님: {orderSummary} 주세요.");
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
                        $"{order.tableId}번 테이블 | {order.BuildSummary(true)} | " +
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

            // 손님이 식사를 마치고 나가기 시작하면 해당 테이블 주문은
            // tableOrders에서 즉시 제거됩니다(퇴장 애니메이션을 기다리지
            // 않음). 그래서 "주문이 하나라도 있어야 완료"로 판단하면
            // 마지막 주문이 제거된 순간 tableOrders.Count가 0이 되어
            // 영원히 끝나지 않는 조건이 됩니다. 대신 "끝나지 않은 주문이
            // 남아있는가"만 확인합니다.
            bool allFinished = false;
            while (!allFinished)
            {
                allFinished = true;

                foreach (TableOrderData order in tableOrders.Values)
                {
                    if (!order.isFinished)
                    {
                        allFinished = false;
                        break;
                    }
                }

                yield return null;
            }

            HideSubtitle();
        }
    }
}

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
        private const string RestaurantChatterObjectName = "BGM_RestaurantSound";
        private UnityEngine.Audio.AudioResource restaurantChatterResource;

        private IEnumerator ExecuteGuestArrivalBlock(CommandData cmd)
        {
            int minSize = Mathf.Clamp(cmd.minTeamSize, 1, 6);
            int maxSize = Mathf.Clamp(cmd.maxTeamSize, minSize, 6);
            int legacyTeamCount = Mathf.Clamp(cmd.teamCount, 1, 20);
            int targetGuestCount = Mathf.Max(0, cmd.totalGuestCount);
            int targetTeamCount = Mathf.Max(0, cmd.totalTeamCount);
            bool teamCountMode = targetTeamCount > 0;
            bool percentMode = !teamCountMode && targetGuestCount > 0;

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

            // 팀 수 모드는 고른 팀 크기를 그대로 지키고, 예정 인원을 알 수 있게 미리 뽑습니다.
            List<int> plannedTeamSizes = new List<int>(targetTeamCount);
            int plannedGuestCount = 0;
            for (int i = 0; i < targetTeamCount; i++)
            {
                int plannedSize = FitTeamSizeToTables(
                    allowedSizes[Random.Range(0, allowedSizes.Count)]);
                plannedTeamSizes.Add(plannedSize);
                plannedGuestCount += plannedSize;
            }
            if (teamCountMode)
                resultPlannedGuestCount += plannedGuestCount;

            // 시간대별 자동은 매출기반 전용이라 팀 수가 정해져 있습니다.
            bool scheduledArrival = teamCountMode && cmd.arrivalDurationSeconds > 0f;
            resultPlannedTeamCount = plannedTeamSizes.Count;
            float[] arrivalTimes = null;
            float arrivalStartTime = Time.time;
            if (scheduledArrival)
            {
                arrivalTimes = BuildArrivalTimes(
                    plannedTeamSizes.Count, cmd.arrivalDurationSeconds, cmd.arrivalWeights);
            }

            // 위저드에서 정한 손님 대기시간이 있으면 문 앞 줄의 최대 대기시간으로 씁니다.
            if (cmd.guestMaxWaitSeconds > 0f)
                guestQueueMaxWaitSeconds = cmd.guestMaxWaitSeconds;

            // 매출기반은 손님이 일찍 다 나가도 운영시간을 다 채운 뒤에 끝납니다.
            float timeLimit = cmd.simulationTimeLimitSeconds > 0f
                ? cmd.simulationTimeLimitSeconds
                : scheduledArrival ? cmd.arrivalDurationSeconds : 0f;
            resultOperatingSeconds = timeLimit;
            if (timeLimit > 0f)
            {
                simulationTimeLimitActive = true;
                StartCoroutine(EndSimulationAtTimeLimit(timeLimit));
            }

            expectedTableOrderCount = 0;
            initialConfiguredGuestCount = teamCountMode
                ? plannedGuestCount
                : percentMode ? targetGuestCount : 0;
            arrivalSequenceCompleted = false;
            int spawnedGuestCount = 0;
            int createdTeamCount = 0;

            bool HasMoreArrivals() =>
                teamCountMode
                    ? createdTeamCount < plannedTeamSizes.Count
                    : percentMode
                        ? spawnedGuestCount < targetGuestCount
                        : createdTeamCount < legacyTeamCount;

            while (HasMoreArrivals())
            {
                if (scheduledArrival)
                {
                    float untilArrival =
                        arrivalStartTime + arrivalTimes[createdTeamCount] - Time.time;
                    if (untilArrival > 0f)
                        yield return new WaitForSeconds(untilArrival);
                }

                currentTeamGuests.Clear();
                PickOutdoorSpawnForNewTeam();
                int teamSize;
                if (teamCountMode)
                {
                    teamSize = plannedTeamSizes[createdTeamCount];
                }
                else
                {
                    int remaining = percentMode
                        ? targetGuestCount - spawnedGuestCount
                        : 6;

                    List<int> candidates = allowedSizes.FindAll(
                        size => size <= remaining
                    );

                    // 빈 좌석이 생기기 전에 손님부터 생성하면 입구에 계속 쌓이거나
                    // 좌석 수보다 큰 팀이 영원히 대기합니다. 입장 전에 맞는 테이블을 확보합니다.
                    teamSize = FitTeamSizeToTables(candidates.Count > 0
                        ? candidates[Random.Range(0, candidates.Count)]
                        : Mathf.Clamp(remaining, 1, 6));
                }

                RestaurantTable table = FindTableForNewArrival(teamSize);

                if (HasOutdoorArrivalRoute)
                {
                    // 이 팀까지 서면 줄 정원을 넘을 때는 자리가 날 때까지 기다렸다가 스폰합니다.
                    while (table == null && !CanJoinGuestQueue(teamSize))
                    {
                        yield return new WaitForSeconds(guestQueueCheckInterval);
                        table = FindTableForNewArrival(teamSize);
                    }
                }
                else
                {
                    while (table == null)
                    {
                        yield return new WaitForSeconds(0.5f);
                        table = FindBestAvailableTable(teamSize);
                    }
                }

                if (table == null)
                {
                    List<TestGuest> queuedTeam = CreateQueuedGuestTeam(teamSize);
                    JoinGuestQueue(queuedTeam);
                    resultArrivedTeamCount++;
                    resultArrivedGuestCount += queuedTeam.Count;
                    spawnedGuestCount += teamSize;
                    createdTeamCount++;
                    Debug.Log($"[GuestQueue] {queuedTeam.Count}명 팀이 문 앞 줄에 섭니다.");

                    if (!scheduledArrival && HasMoreArrivals())
                    {
                        yield return new WaitForSeconds(Random.Range(
                            Mathf.Max(0f, cmd.teamInterval),
                            Mathf.Max(cmd.teamInterval, cmd.maxTeamInterval)));
                    }

                    continue;
                }

                // 걸어오는 동안 다른 팀이 같은 테이블을 고르지 못하게 바로 예약합니다.
                table.Reserve();

                List<TestGuest> team;
                QueuedGuestTeam doorEntry = null;

                if (HasOutdoorArrivalRoute)
                {
                    // 바로 입장하는 팀도 문 왼쪽에 줄을 선 뒤 앞사람부터 한 명씩 들어갑니다.
                    team = CreateQueuedGuestTeam(teamSize);
                    foreach (TestGuest guest in team)
                    {
                        activeGuests.Add(guest);
                        currentTeamGuests.Add(guest);
                    }

                    doorEntry = JoinGuestQueue(team);
                    BeginTeamDoorEntry(doorEntry);
                }
                else
                {
                    team = new List<TestGuest>(teamSize);

                    for (int i = 0; i < teamSize; i++)
                    {
                        TestGuest guest = CreatePopulationGuest(
                            Random.value < 0.5f,
                            activeGuests.Count,
                            i
                        );
                        if (guest == null)
                        {
                            continue;
                        }

                        activeGuests.Add(guest);
                        currentTeamGuests.Add(guest);
                        team.Add(guest);
                    }
                }

                guestTeams.Add(team);
                resultArrivedTeamCount++;
                resultArrivedGuestCount += team.Count;
                Debug.Log($"[GuestArrival] {team.Count}명 팀이 입장했습니다.");

                if (scheduledArrival)
                {
                    // 정해진 시각을 지키도록 앞 팀의 착석을 기다리지 않습니다.
                    expectedTableOrderCount++;
                    spawnedGuestCount += team.Count;
                    createdTeamCount++;
                    StartCoroutine(SeatScheduledTeam(team, table, doorEntry));
                    continue;
                }

                yield return StartCoroutine(SeatArrivingTeam(team, table, doorEntry));
                // 직원이 빈자리 창에서 다른 테이블을 골랐을 수 있습니다.
                if (doorEntry != null && doorEntry.AssignedTable != null) table = doorEntry.AssignedTable;
                EndFrontDoorTransit(team);
                // 응대 체험: 물·기본찬을 낸 뒤 주문을 시작합니다(기다리는 동안 다음 팀 입장은 계속됩니다).
                StartCoroutine(ServeWaterThenOrder(table, team));
                expectedTableOrderCount++;
                spawnedGuestCount += team.Count;
                createdTeamCount++;

                Debug.Log(
                    $"[GuestArrival] {team.Count}명 팀이 Table_{table.tableId}에 착석했습니다."
                );

                if (HasMoreArrivals())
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

            // 줄에 남은 팀이 입장하거나 돌아갈 때까지 주문 처리 흐름을 끝내지 않습니다.
            while (guestQueue.Count > 0)
            {
                yield return null;
            }

            initialConfiguredGuestCount = spawnedGuestCount;
            arrivalSequenceCompleted = true;
        }

        /// <summary>줄을 거치는 팀은 줄에서 자리로 곧장 가고, 그 외에는 대기 위치를 거쳐 앉습니다.</summary>
        private IEnumerator SeatArrivingTeam(
            List<TestGuest> team,
            RestaurantTable table,
            QueuedGuestTeam doorEntry)
        {
            if (doorEntry != null)
            {
                yield return StartCoroutine(EnterTeamToTable(doorEntry, table));
            }
            else
            {
                yield return StartCoroutine(WaitForTeamArrival(team));
                yield return StartCoroutine(MoveTeamToTable(team, table));
            }

            StartTableChatter(table, team);
        }

        /// <summary>
        /// 씬 전체에 깔리던 식당 소리를 끄고, 테이블별로 재생할 음원만 가져옵니다.
        /// </summary>
        private void SetupRestaurantChatter()
        {
            GameObject bgm = GameObject.Find(RestaurantChatterObjectName);
            if (bgm == null || !bgm.TryGetComponent(out AudioSource bgmSource) || bgmSource.resource == null)
            {
                Debug.LogWarning($"[TableChatter] {RestaurantChatterObjectName} 오브젝트나 음원을 찾지 못해 테이블 웅성거림이 나지 않습니다.");
                return;
            }

            restaurantChatterResource = bgmSource.resource;
            bgm.SetActive(false);
        }

        /// <summary>팀 전원이 앉기를 마친 테이블에서 웅성거리는 소리를 시작합니다.</summary>
        private void StartTableChatter(RestaurantTable table, List<TestGuest> team)
        {
            table.StartChatter(restaurantChatterResource, team);
        }

        private IEnumerator SeatScheduledTeam(
            List<TestGuest> team,
            RestaurantTable table,
            QueuedGuestTeam doorEntry)
        {
            yield return StartCoroutine(SeatArrivingTeam(team, table, doorEntry));
            // 직원이 빈자리 창에서 다른 테이블을 골랐을 수 있습니다.
            if (doorEntry != null && doorEntry.AssignedTable != null) table = doorEntry.AssignedTable;
            EndFrontDoorTransit(team);
            // 응대 체험: 물·기본찬을 낸 뒤 주문을 시작합니다.
            StartCoroutine(ServeWaterThenOrder(table, team));
            Debug.Log($"[GuestArrival] {team.Count}명 팀이 Table_{table.tableId}에 착석했습니다.");
        }

        /// <summary>
        /// 팀마다 입장 시각을 정합니다. 비중을 팀 수만큼 나눠 구간마다 한 팀을 랜덤 시각에 넣어서,
        /// 손님 많은 시간대에 더 몰리되 간격은 일정하지 않게 합니다.
        /// </summary>
        private static float[] BuildArrivalTimes(int teamCount, float duration, float[] weights)
        {
            float[] times = new float[teamCount];
            int slotCount = weights != null ? weights.Length : 0;
            float total = 0f;
            for (int i = 0; i < slotCount; i++)
                total += Mathf.Max(0f, weights[i]);

            for (int team = 0; team < teamCount; team++)
            {
                float share = (team + Random.value) / teamCount;
                if (total <= 0f)
                {
                    times[team] = share * duration;
                    continue;
                }

                float target = share * total;
                float passed = 0f;
                int slot = 0;
                while (slot < slotCount - 1 && passed + Mathf.Max(0f, weights[slot]) < target)
                {
                    passed += Mathf.Max(0f, weights[slot]);
                    slot++;
                }

                float weight = Mathf.Max(0f, weights[slot]);
                float inSlot = weight > 0f ? Mathf.Clamp01((target - passed) / weight) : 0f;
                times[team] = (slot + inSlot) / slotCount * duration;
            }
            return times;
        }

        /// <summary>시간이 끝나면 남은 손님을 기다리지 않고 결과 화면으로 넘어갑니다.</summary>
        private IEnumerator EndSimulationAtTimeLimit(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (simulationResultFinishing)
                yield break;

            simulationResultFinishing = true;
            resultEndedByTimeLimit = true;
            SaveSimulationResultReport();
            Debug.Log("[SimulationRunner] 운영시간 종료 - ResultScene 이동");
            LoadingScreen.LoadScene("ResultScene", LoadingScreen.Kind.Result);
        }

        /// <summary>팀 크기를 가장 큰 테이블의 좌석 수 이내로 맞춥니다.</summary>
        private int FitTeamSizeToTables(int teamSize)
        {
            int maximumCapacity = 0;
            foreach (RestaurantTable candidateTable in restaurantTables.Values)
            {
                if (candidateTable != null)
                    maximumCapacity = Mathf.Max(
                        maximumCapacity,
                        Mathf.Min(candidateTable.capacity, candidateTable.seats.Count));
            }
            return maximumCapacity > 0 ? Mathf.Min(teamSize, maximumCapacity) : teamSize;
        }

        private IEnumerator ExecuteAutoSeatBlock(CommandData cmd)
        {
            foreach (List<TestGuest> team in guestTeams)
            {
                if (team.Count == 0 || team[0] == null || team[0].currentTableId >= 0)
                {
                    continue;
                }

                // 줄을 거쳐 입장 중인 팀은 입장 흐름이 직접 자리까지 안내합니다.
                if (team == frontDoorTransitTeam)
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
                StartTableChatter(table, team);
                Debug.Log($"[AutoSeat] {team.Count}명 팀을 Table_{table.tableId}에 배정했습니다.");
            }
        }

        private IEnumerator ExecuteGuestOrderBlock(CommandData cmd)
        {
            SetupKiosks();
            bool kioskOrder = IsKioskOrderMode;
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

                // 이 테이블 손님만 따로 담는다. 공용 currentTeamGuests를 쓰면, 주문 대화를 기다리는 사이
                // 손님 입장 코드가 같은 목록을 비우고 새 팀으로 채워서 요리 수와 "음식 대기" 손님이 엉킨다.
                List<TestGuest> orderingGuests = new List<TestGuest>();
                foreach (TestGuest guest in activeGuests)
                {
                    if (
                        guest != null &&
                        guest.currentTableId == requestedTable.tableId
                    )
                    {
                        orderingGuests.Add(guest);
                    }
                }

                // 주문 버튼을 누르면(직접 받기) 키오스크 자동 주문처럼 대화를 넘기지 않고 바로 접수합니다(2026-11-23).
                // 예전에는 "직원: 주문하시겠어요?" → "손님: ○○ 주세요" → "직원: 네…" 를 하나씩 눌러 넘겨야 했습니다.

                string[] menus =
                    cmd.menuOptions != null && cmd.menuOptions.Length > 0
                        ? cmd.menuOptions
                        : new string[] { "치킨" };
                // 결과 보고서 예상 매출(손님 1명당 평균 메뉴 가격) 계산용
                resultMenuOptions = menus;

                // 테이블에 앉은 손님 한 명당 요리 하나를 무작위 메뉴로 배정합니다.
                // 등록된 메뉴가 여러 개면 같은 테이블 안에서도 서로 다른 요리가 섞여 나올 수 있습니다.
                int guestCount = Mathf.Max(1, orderingGuests.Count);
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

                    TestGuest orderingGuest = i < orderingGuests.Count
                        ? orderingGuests[i]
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
                        sourceMenuName = menus[selectedMenuIndex],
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
                AudioManager.Instance.PlayGuestOrder(requestedTable.transform.position);
                CountOrderedDishes(newOrder);
                foreach (TestGuest guest in orderingGuests)
                {
                    if (guest != null)
                    {
                        guest.BeginWaitingForFood();
                    }
                }
                StartCookingOrder(newOrder);

                if (!kioskOrder && orderingGuests.Count > 0 && orderingGuests[0] != null)
                {
                    // 주문 내용은 손님 말풍선으로 잠깐만 보여 주고(기다리지 않음) 다음 테이블 주문을 바로 받습니다.
                    StartCoroutine(ShowOrderLineBriefly(orderingGuests[0].transform, newOrder.BuildSummary()));
                }
                handledTableCount++;
            }
        }

        /// <summary>주문 버튼으로 받은 주문 내용을 손님 말풍선으로 2.5초 보여 줍니다(진행은 막지 않음).</summary>
        private IEnumerator ShowOrderLineBriefly(Transform guest, string orderSummary)
        {
            CreateGuestSubtitleUI(guest);
            ShowGuestSubtitle($"손님: {orderSummary} 주세요!");
            GameObject shownBubble = guestCanvasObj;
            yield return new WaitForSeconds(2.5f);

            // 그 사이 다른 대사가 말풍선을 가져갔으면 건드리지 않습니다.
            if (guestCanvasObj == shownBubble && guestSubtitleText != null &&
                guestSubtitleText.text.StartsWith(orderSummary))
            {
                HideGuestSubtitle();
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

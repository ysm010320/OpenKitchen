using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Simulation
{
    /// <summary>
    /// 손님 응대 체험(2026-11-28). 기본 손님 로직 사이에 플레이어가 직접 하는 단계를 끼워 넣습니다.
    ///
    /// 1. 맞이·좌석 안내: 줄 맨 앞 팀 머리 위 "맞이하기" 카드를 누르면 인사하고 테이블로 안내합니다.
    /// 2. 물·기본찬 제공: 착석하면 물·기본찬 세트가 준비대에 생깁니다. 집어서 그 테이블에 가져다 놓으면 주문을 시작합니다.
    /// 3. 계산 응대: 식사가 끝나면 손님이 카드를 테이블에 내놓습니다. 카드를 집으면 결제되고, 테이블에 돌려 놓으면 끝납니다.
    /// 4. 치우기·세팅: 손님이 나가면 그릇·컵을 하나씩 집어 퇴식구에 놓고, 손으로 테이블을 문질러 닦아야 테이블이 비워집니다.
    ///
    /// 손에 든 물건은 음식과 같은 손 슬롯(rightHandFood / leftHandFood)을 씁니다. 그래서 양손이 차 있으면 음식도 더 집을 수 없습니다.
    /// 슬롯에는 isServed = true, orderTableId = -1 로 넣어서 기존 음식 서빙 코드가 이 물건을 음식으로 착각하지 않게 했습니다.
    /// useHospitalitySteps 를 끄면 전부 건너뛰고 예전 흐름 그대로 동작합니다.
    /// </summary>
    public partial class SimulationRunner
    {
        [Header("응대 체험 (맞이·물·계산·치우기)")]
        [SerializeField, Tooltip("끄면 맞이·물·계산·치우기 단계를 모두 건너뛰고 예전 흐름으로 동작합니다.")]
        private bool useHospitalitySteps = true;

        [SerializeField, Tooltip("맞이하기를 기다리는 최대 시간(초). 넘기면 손님이 알아서 자리로 갑니다.")]
        private float greetingTimeout = 25f;

        [SerializeField, Tooltip("물·기본찬을 기다리는 최대 시간(초). 넘기면 주문은 시작하고, 물은 나중에라도 가져다 놓을 수 있습니다.")]
        private float waterServeTimeout = 30f;

        [SerializeField, Tooltip("계산을 기다리는 최대 시간(초). 넘기면 손님이 알아서 계산하고 나갑니다.")]
        private float checkoutTimeout = 30f;

        [SerializeField, Tooltip("치우기·세팅을 기다리는 최대 시간(초). 넘기면 자동으로 정리되고 테이블이 비워집니다.")]
        private float tableClearTimeout = 120f;

        [SerializeField, Tooltip("테이블 위에서 손을 움직여야 하는 거리(m). 이만큼 문지르면 닦기가 끝납니다.")]
        private float tableWipeDistance = 0.8f;

        [SerializeField, Tooltip("물·기본찬 세트가 놓이는 위치. 비우면 'WaterStationPoint' 이름의 오브젝트, 그것도 없으면 주방 완성 접시 줄 앞쪽 끝에 놓습니다.")]
        private Transform waterStationPoint;

        [SerializeField, Tooltip("치운 그릇을 내려놓는 퇴식구 위치. 비우면 'DishReturnPoint' 이름의 오브젝트, 그것도 없으면 주방 완성 접시 줄 뒤쪽 끝에 놓습니다.")]
        private Transform dishReturnPoint;

        private const float HospitalityHandReach = 0.45f;
        private const float DishReturnRadius = 0.45f;
        private const float WipeTouchProgress = 0.4f;
        private const float PaymentProcessSeconds = 1.2f;

        // 테이블별로 놓인 물컵·기본찬(치울 대상)
        private readonly Dictionary<int, List<GameObject>> tableSetItems = new Dictionary<int, List<GameObject>>();
        // 준비대에서 기다리는 물·기본찬 세트
        private readonly Dictionary<int, HospitalityItem> waitingWaterSets = new Dictionary<int, HospitalityItem>();
        private readonly HashSet<int> waterServedTables = new HashSet<int>();
        // 치우기 단계: 테이블별 남은 그릇, 닦기 진행 거리
        private readonly Dictionary<int, List<HospitalityItem>> dirtyDishes = new Dictionary<int, List<HospitalityItem>>();
        private readonly Dictionary<int, float> wipeProgress = new Dictionary<int, float>();
        // 행주별 직전 위치(움직인 거리로 닦은 정도를 셉니다)
        private readonly Dictionary<Transform, Vector3> lastWipeHandPositions = new Dictionary<Transform, Vector3>();

        private GameObject dishReturnMarker;
        private Vector3 resolvedDishReturnPosition;
        private bool dishReturnResolved;

        // 결과 확인용 집계
        private int hospitalityGreetedTeams;
        private int hospitalityMissedGreetings;
        private int hospitalityWaterOnTime;
        private int hospitalityWaterLate;
        private int hospitalityCheckoutsDone;
        private int hospitalityTablesCleared;
        // 기본 서비스 점수용 집계
        private int hospitalitySpillCount;
        private int hospitalityCheckoutTotal;
        private int hospitalityCheckoutPrompt;
        private int hospitalityClearingTotal;

        // "직접 조리만" 모드는 홀이 안 보이는 전체 패스스루라 응대 단계를 할 수 없습니다.
        private bool HospitalityActive =>
            useHospitalitySteps && ReadCookMode() != KitchenCookMode.CookOnly;

        // ───────────────────────── 1. 대기 손님 입장 안내 ─────────────────────────
        //
        // 빈 테이블이 있으면 손님은 들어와서 자동으로 앉습니다.
        // 가게가 꽉 차서 문 앞에 줄을 선 팀만, 자리가 나면 직원(플레이어)이 문 밖으로 나가 그 손님을 눌러
        // 빈자리 창에서 테이블(좌석 수 보고)을 골라 들여보냅니다. 고른 기록은 결과 보고서 '자리 안내'에 남습니다.

        // 줄 선 팀마다 머리 위에 뜬 "입장 안내" 카드, 열려 있는 빈자리 창
        private readonly Dictionary<QueuedGuestTeam, GameObject> queueCallCards = new Dictionary<QueuedGuestTeam, GameObject>();
        private readonly Dictionary<QueuedGuestTeam, GameObject> queueChoiceWindows = new Dictionary<QueuedGuestTeam, GameObject>();
        // 카드를 띄운(자리가 났던) 팀. 안내하지 않아 돌아가면 기록합니다.
        private readonly HashSet<QueuedGuestTeam> queueCallOffered = new HashSet<QueuedGuestTeam>();

        /// <summary>
        /// 줄 선 팀이 앉을 수 있는 빈 테이블이 있으면 그 팀 대표 손님 머리 위에 "입장 안내" 카드를 띄웁니다.
        /// 자리가 없어지거나 팀이 줄을 떠나면 카드를 지웁니다. 자동 입장(TryAdmitNextQueuedTeam) 대신 부릅니다.
        /// </summary>
        /// <summary>줄을 떠난(입장·포기) 팀의 "입장 안내" 카드·빈자리 창을 지웁니다.</summary>
        private void CleanupQueueCallUi()
        {
            foreach (QueuedGuestTeam stale in new List<QueuedGuestTeam>(queueCallCards.Keys))
            {
                if (!guestQueue.Contains(stale) || stale.IsEntering) RemoveQueueCallUi(stale);
            }
            foreach (QueuedGuestTeam stale in new List<QueuedGuestTeam>(queueChoiceWindows.Keys))
            {
                if (!guestQueue.Contains(stale) || stale.IsEntering) RemoveQueueCallUi(stale);
            }
        }

        private void RefreshQueueCallCards()
        {
            // 줄을 떠난(입장·포기) 팀의 카드·창 정리
            CleanupQueueCallUi();

            foreach (QueuedGuestTeam entry in guestQueue)
            {
                if (entry.IsEntering) continue;

                TestGuest leader = entry.Team.Find(guest => guest != null);
                // 줄 자리까지 아직 걸어오는 중이면 기다립니다.
                if (leader == null || leader.IsWalkingToQueueSlot) continue;

                int teamSize = entry.Team.FindAll(guest => guest != null).Count;
                bool seatAvailable = FindSmallestFittingTable(teamSize, null) != null;

                if (!seatAvailable)
                {
                    // 자리가 다시 없어지면 카드를 내립니다(열려 있는 창은 그대로 둡니다).
                    if (queueCallCards.TryGetValue(entry, out GameObject oldCard))
                    {
                        if (oldCard != null) Destroy(oldCard);
                        queueCallCards.Remove(entry);
                    }
                    continue;
                }

                if (queueCallCards.ContainsKey(entry) || queueChoiceWindows.ContainsKey(entry)) continue;

                QueuedGuestTeam captured = entry;
                GameObject card = CreateHospitalityCard(
                    leader.transform,
                    new Vector3(0f, guestSubtitleLocalHeight + 0.15f, 0f),
                    $"{teamSize}명",
                    "자리가 났어요",
                    "입장 안내",
                    () => OpenQueueSeatChoice(captured));
                queueCallCards[entry] = card;

                if (queueCallOffered.Add(entry))
                {
                    ShowHospitalityHint($"자리가 났어요.\n밖에서 기다리는 {teamSize}명 손님을 안내해 주세요.", 2.5f);
                }
            }
        }

        /// <summary>입장 안내 카드를 누르면 빈자리 창(테이블 번호 · 좌석 수)을 엽니다.</summary>
        private void OpenQueueSeatChoice(QueuedGuestTeam entry)
        {
            if (entry == null || !guestQueue.Contains(entry) || entry.IsEntering) return;

            if (queueCallCards.TryGetValue(entry, out GameObject card))
            {
                if (card != null) Destroy(card);
                queueCallCards.Remove(entry);
            }

            TestGuest leader = entry.Team.Find(guest => guest != null);
            if (leader == null) return;

            int teamSize = entry.Team.FindAll(guest => guest != null).Count;
            bool hadWrongPick = false;
            ShowHospitalityHint($"직원: 기다려 주셔서 감사합니다!\n{teamSize}분이시죠? 자리 안내해 드릴게요.", 2f);

            GameObject window = CreateTableChoiceWindow(leader.transform,
                new Vector3(0f, guestSubtitleLocalHeight + 0.2f, 0f),
                teamSize, null, table =>
                {
                    if (table == null || table.IsOccupied)
                    {
                        ShowHospitalityHint("그 테이블은 이미 다른 손님이 앉았어요.\n다른 자리를 골라 주세요.", 2f);
                        return false;
                    }

                    if (!TableFitsTeam(table, teamSize))
                    {
                        hadWrongPick = true;
                        seatingTooSmallCount++;
                        seatingMistakes.Add($"{teamSize}명 팀 | {table.tableId}번 테이블({table.capacity}인석)은 자리가 부족해요");
                        ShowHospitalityHint($"{table.tableId}번 테이블은 {table.capacity}인석이라 {teamSize}명이 앉을 수 없어요.", 2f);
                        return false;
                    }

                    if (frontDoorTeamInTransit || IsAnyGuestLeavingInside())
                    {
                        ShowHospitalityHint("문으로 다른 손님이 지나가는 중이에요.\n잠시 후 다시 골라 주세요.", 2f);
                        return false;
                    }

                    // 더 알맞은(작은) 빈 테이블이 있었는데 큰 테이블로 안내했는지 봅니다.
                    seatingTeamCount++;
                    RestaurantTable best = FindSmallestFittingTable(teamSize, null);
                    bool oversized = best != null && best.capacity < table.capacity;
                    if (oversized)
                    {
                        seatingOversizedCount++;
                        seatingMistakes.Add($"{teamSize}명 팀 | {table.tableId}번({table.capacity}인석)으로 안내 · " +
                                            $"{best.tableId}번({best.capacity}인석)이 더 알맞았어요");
                    }
                    if (!oversized && !hadWrongPick) seatingCorrectCount++;

                    RemoveQueueCallUi(entry);
                    queueCallOffered.Remove(entry);
                    ShowHospitalityHint($"직원: {table.tableId}번 테이블로 안내해 드릴게요.", 2.5f);
                    StartCoroutine(ShowTableGuideMarker(table, 6f));
                    AdmitQueuedTeam(entry, table);
                    return true;
                });
            queueChoiceWindows[entry] = window;
        }

        private void RemoveQueueCallUi(QueuedGuestTeam entry)
        {
            if (queueCallCards.TryGetValue(entry, out GameObject card))
            {
                if (card != null) Destroy(card);
                queueCallCards.Remove(entry);
            }
            if (queueChoiceWindows.TryGetValue(entry, out GameObject window))
            {
                if (window != null) Destroy(window);
                queueChoiceWindows.Remove(entry);
            }
        }

        /// <summary>
        /// 자리가 났는데 안내하지 않아 줄 선 팀이 돌아가면 결과 보고서에 남깁니다. AbandonQueuedTeam 에서 부릅니다.
        /// </summary>
        private void OnQueuedTeamAbandoned(QueuedGuestTeam entry)
        {
            RemoveQueueCallUi(entry);
            if (!queueCallOffered.Remove(entry)) return;

            int teamSize = entry.Team.FindAll(guest => guest != null).Count;
            seatingTeamCount++;
            seatingMissedCount++;
            seatingMistakes.Add($"{teamSize}명 팀 | 자리가 났는데 안내하지 않아 손님이 돌아감");
        }

        // 결과 보고서 '자리 안내' 페이지용 집계
        private int seatingTeamCount;
        private int seatingCorrectCount;
        private int seatingTooSmallCount;
        private int seatingOversizedCount;
        private int seatingMissedCount;
        private readonly List<string> seatingMistakes = new List<string>();

        /// <summary>이 테이블에 팀 전원이 앉을 수 있는지(인원 ≤ 좌석 수) 봅니다.</summary>
        private static bool TableFitsTeam(RestaurantTable table, int teamSize)
        {
            return table != null && teamSize <= table.capacity && table.GetSeat(teamSize - 1) != null;
        }

        /// <summary>팀이 앉을 수 있는 빈 테이블 중 좌석 수가 가장 적은 테이블입니다. 처음 배정된 테이블도 후보입니다.</summary>
        private RestaurantTable FindSmallestFittingTable(int teamSize, RestaurantTable reserved)
        {
            RestaurantTable best = null;
            foreach (RestaurantTable candidate in restaurantTables.Values)
            {
                if (candidate == null) continue;
                bool available = candidate == reserved || !candidate.IsOccupied;
                if (!available || !TableFitsTeam(candidate, teamSize)) continue;
                if (best == null || candidate.capacity < best.capacity) best = candidate;
            }
            return best;
        }

        /// <summary>결과 보고서에 자리 안내 결과를 넣습니다.</summary>
        private void FillSeatingReport(SimulationResultReport report)
        {
            report.seatingTeamCount = seatingTeamCount;
            report.seatingCorrectCount = seatingCorrectCount;
            report.seatingTooSmallCount = seatingTooSmallCount;
            report.seatingOversizedCount = seatingOversizedCount;
            report.seatingMissedCount = seatingMissedCount;
            report.seatingMistakes = new List<string>(seatingMistakes);

            report.waterOnTimeCount = hospitalityWaterOnTime;
            report.waterLateCount = hospitalityWaterLate;
            report.spillCount = hospitalitySpillCount;
            report.checkoutCount = hospitalityCheckoutTotal;
            report.checkoutPromptCount = hospitalityCheckoutPrompt;
            report.clearingCount = hospitalityClearingTotal;
            report.clearingOnTimeCount = hospitalityTablesCleared;
        }

        /// <summary>
        /// 계산 한 건을 기본 서비스 점수에 넣습니다. 손님이 첫 재촉(CheckoutReminderSeconds) 전에
        /// 카드를 받아 계산을 시작했으면 '바로 계산', 아니면 '기다리게 함'입니다.
        /// </summary>
        private void RecordCheckoutService(float waitedSeconds, bool paid)
        {
            hospitalityCheckoutTotal++;
            if (paid && waitedSeconds < CheckoutReminderSeconds) hospitalityCheckoutPrompt++;
        }

        /// <summary>
        /// 빈 테이블 목록 창입니다(번호 · 좌석 수). 인원에 맞는지는 직원(플레이어)이 직접 판단하도록 모든 빈 테이블을
        /// 똑같이 보여 줍니다. reserved 가 있으면(이미 예약된 테이블) 그것도 넣습니다.
        /// 버튼을 누르면(손가락·레이·마우스) onPick 을 부르고, false 를 돌려주면(거절) 다시 고를 수 있습니다.
        /// </summary>
        private GameObject CreateTableChoiceWindow(Transform parent, Vector3 localPosition, int teamSize,
            RestaurantTable reserved, Func<RestaurantTable, bool> onPick)
        {
            List<RestaurantTable> options = new List<RestaurantTable>();
            foreach (RestaurantTable candidate in restaurantTables.Values)
            {
                if (candidate == null) continue;
                if (candidate == reserved || !candidate.IsOccupied) options.Add(candidate);
            }
            options.Sort((left, right) => left.tableId.CompareTo(right.tableId));

            const float Width = 300f;
            const float Pad = 12f;
            const float ButtonHeight = 40f;
            const float Gap = 8f;
            int rows = Mathf.CeilToInt(options.Count / 2f);
            float height = 52f + rows * (ButtonHeight + Gap) + Pad;

            HudWindow window = HudWindow.Create("TableChoiceWindow", new Vector2(Width, height));
            window.SetMoveBarVisible(false);
            window.Canvas.sortingOrder = 170;

            GameObject canvasObject = window.gameObject;
            canvasObject.transform.SetParent(parent, false);
            canvasObject.transform.localPosition = localPosition;
            float parentScale = Mathf.Max(0.0001f, parent.lossyScale.x);
            canvasObject.transform.localScale = Vector3.one * (0.002f / parentScale);
            canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            Image badge = window.AddImage(window.Content, new Rect(Pad, Pad, 70f, 28f), HudTheme.Role.InfoFill, 8);
            window.AddText(badge.rectTransform, new Rect(0f, 0f, 70f, 28f), $"{teamSize}명", 16f,
                HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);
            window.AddText(window.Content, new Rect(Pad + 80f, Pad, Width - Pad * 2f - 80f, 28f), "빈자리 · 좌석 수 보고 고르기", 16f,
                HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft, true);

            bool picked = false;
            float buttonWidth = (Width - Pad * 2f - Gap) * 0.5f;
            for (int i = 0; i < options.Count; i++)
            {
                RestaurantTable option = options[i];
                float x = Pad + (i % 2) * (buttonWidth + Gap);
                float y = 52f + (i / 2) * (ButtonHeight + Gap);
                string label = $"{option.tableId}번 · {option.capacity}인석";

                float lastPressTime = -1f;
                Action pick = () =>
                {
                    // 손가락·레이·마우스가 한 번에 같이 눌러도 한 번만 처리합니다.
                    if (picked || Time.time - lastPressTime < 0.3f) return;
                    lastPressTime = Time.time;
                    AudioManager.Instance.PlayButtonClick();
                    if (onPick == null || onPick(option)) picked = true;
                };

                Button button = window.AddButton(window.Content, new Rect(x, y, buttonWidth, ButtonHeight), label, 17f,
                    HudTheme.Role.InfoFill, HudTheme.Role.OnInfo, 10, () => pick());

                // 레이·마우스 클릭용 판정(버튼마다)
                BoxCollider buttonCollider = button.gameObject.AddComponent<BoxCollider>();
                buttonCollider.isTrigger = true;
                RectTransform buttonRect = (RectTransform)button.transform;
                buttonCollider.size = new Vector3(buttonRect.rect.width, buttonRect.rect.height, 10f);
                buttonCollider.center = new Vector3(
                    (0.5f - buttonRect.pivot.x) * buttonRect.rect.width,
                    (0.5f - buttonRect.pivot.y) * buttonRect.rect.height, 0f);
                HospitalityActionTarget target = button.gameObject.AddComponent<HospitalityActionTarget>();
                target.onActivate = pick;
            }

            if (options.Count == 0)
            {
                window.AddText(window.Content, new Rect(Pad, 52f, Width - Pad * 2f, 30f), "빈자리가 없어요", 16f,
                    HudTheme.Role.TextSub, TextAlignmentOptions.Center);
            }

            canvasObject.AddComponent<FoodPickupButtonBillboard>();
            WorldUiOverlay.SetLayerRecursive(canvasObject.transform, 0);
            WorldUiOverlay.Apply(canvasObject);
            IsdkCanvasInput.Attach(window.Canvas, 30f, enablePoke: true);
            return canvasObject;
        }

        /// <summary>안내할 테이블 위에 잠깐 "N번 테이블 · 이쪽으로" 표시를 띄웁니다.</summary>
        private IEnumerator ShowTableGuideMarker(RestaurantTable table, float seconds)
        {
            if (table == null) yield break;

            Vector3 position = GetTableCenterTop(table.tableId) + Vector3.up * 0.55f;
            GameObject marker = CreateHospitalityLabel("TableGuideMarker", position,
                $"{table.tableId}번", "이쪽으로 안내", HudTheme.Role.GoodFill, HudTheme.Role.OnGood);

            yield return new WaitForSeconds(seconds);
            if (marker != null) Destroy(marker);
        }

        // ───────────────────────── 2. 물·기본찬 제공 ─────────────────────────

        /// <summary>
        /// 착석 직후 물·기본찬을 내고 나서 주문을 시작합니다. 기존 RequestTableOrder 자리에서 부릅니다.
        /// 정문 통과 처리(EndFrontDoorTransit) 뒤에 부르므로 이걸 기다리는 동안에도 다음 팀은 입장할 수 있습니다.
        /// </summary>
        private IEnumerator ServeWaterThenOrder(RestaurantTable table, List<TestGuest> team)
        {
            if (HospitalityActive && table != null)
            {
                yield return StartCoroutine(RunWaterService(table, team));
            }

            RequestTableOrder(table);
        }

        private IEnumerator RunWaterService(RestaurantTable table, List<TestGuest> team)
        {
            int tableId = table.tableId;
            waterServedTables.Remove(tableId);

            int guestCount = team != null ? team.FindAll(guest => guest != null).Count : 1;
            guestCount = Mathf.Clamp(guestCount, 1, 6);

            HospitalityItem waterSet = SpawnWaterSetAtStation(tableId, guestCount);
            waitingWaterSets[tableId] = waterSet;
            ShowHospitalityHint($"{tableId}번 테이블에 {WaterSetLabel}을 가져다 드리세요.", 2.5f);

            float startTime = Time.time;
            while (!waterServedTables.Contains(tableId) &&
                   Time.time - startTime < waterServeTimeout &&
                   table.IsOccupied)
            {
                yield return null;
            }

            if (waterServedTables.Contains(tableId))
            {
                hospitalityWaterOnTime++;
                yield break;
            }

            // 늦었지만 세트는 그대로 두어서 나중에라도 가져다 놓을 수 있습니다. 주문은 먼저 시작합니다.
            hospitalityWaterLate++;
            TestGuest guest = activeGuests.Find(member => member != null && member.currentTableId == tableId);
            if (guest != null)
            {
                // 테이블마다 손님 한 명만, 한 손을 들고 직원을 부릅니다.
                GuestHandRaise.Raise(guest, 2.5f);
                StartCoroutine(ShowHospitalityGuestLine(guest.transform, "손님", "저기요, 물 좀 주세요..", 2.5f));
            }
        }

        private HospitalityItem SpawnWaterSetAtStation(int tableId, int guestCount)
        {
            GameObject root = new GameObject($"WaterSet_Table_{tableId}");
            BuildWaterSetVisual(root.transform, guestCount);

            Vector3 basePosition;
            Vector3 rowStep;
            ResolveStationPosition(true, out basePosition, out rowStep);
            // 여러 테이블 세트가 겹치지 않게 줄을 따라 옆으로 늘어놓습니다.
            int index = waitingWaterSets.Count;
            Vector3 position = basePosition - rowStep * (0.75f * index);
            PlaceOnSurface(root, position);

            HospitalityItem item = SetupHospitalityItem(root, HospitalityItem.Kind.WaterSet, tableId);
            CreateHospitalityCard(root.transform, new Vector3(0f, 0.45f, 0f),
                $"{tableId}번", WaterSetLabel, "집기",
                () => PickupHospitalityItem(item, null));
            return item;
        }

        [SerializeField, Tooltip("켜면 물과 함께 기본찬(접시 2개)도 냅니다. 지금은 기본찬 모델이 없어 꺼 두었습니다.")]
        private bool includeSideDishes = false;

        // 화면 안내에 쓰는 이름(기본찬을 낼 때만 "물·기본찬")
        private string WaterSetLabel => includeSideDishes ? "물·기본찬" : "물";

        private HospitalityPropSet propSet;
        private bool propSetLoaded;

        /// <summary>Resources/HospitalityPropSet 의 모델 목록(유리잔·쟁반). 없으면 null 이고 기본 도형을 씁니다.</summary>
        private HospitalityPropSet Props
        {
            get
            {
                if (!propSetLoaded)
                {
                    propSetLoaded = true;
                    propSet = Resources.Load<HospitalityPropSet>(HospitalityPropSet.ResourcePath);
                }
                return propSet;
            }
        }

        /// <summary>쟁반 위에 물컵(인원수만큼)을 2줄로 놓습니다(+ 기본찬을 켜면 접시 두 개).</summary>
        private void BuildWaterSetVisual(Transform root, int guestCount)
        {
            float cupBaseY;
            if (Props != null && Props.trayPrefab != null)
            {
                GameObject tray = Instantiate(Props.trayPrefab, root);
                tray.name = "Tray";
                tray.transform.localPosition = Vector3.zero;
                tray.transform.localRotation = Quaternion.identity;
                tray.transform.localScale = Vector3.one * Mathf.Max(0.01f, Props.trayScale);
                // 쟁반 바닥면(가장자리보다 살짝 위)에 잔이 닿게 올립니다.
                cupBaseY = 0.022f * Props.trayScale;
            }
            else
            {
                CreateVisualPrimitive(PrimitiveType.Cube, root, "Tray",
                    new Vector3(0f, 0.01f, 0f), new Vector3(0.26f, 0.02f, 0.4f), new Color(0.45f, 0.3f, 0.18f));
                cupBaseY = 0.02f;
            }

            // 쟁반 한쪽 끝에 큰 물병, 나머지 자리에 빈 컵(인원수만큼)을 2열로 놓습니다.
            CreateWaterPitcherVisual(root, new Vector3(0f, cupBaseY, -0.12f));
            for (int i = 0; i < guestCount; i++)
            {
                float x = (i % 2 == 0) ? -0.06f : 0.06f;
                float z = -0.01f + (i / 2) * 0.1f;
                CreateWaterCupVisual(root, new Vector3(x, cupBaseY, z), true);
            }

            if (includeSideDishes)
            {
                CreateSideDishVisual(root, new Vector3(0.1f, 0.02f, -0.05f), new Color(0.8f, 0.2f, 0.12f));
                CreateSideDishVisual(root, new Vector3(0.1f, 0.02f, 0.06f), new Color(0.35f, 0.6f, 0.2f));
            }
        }

        /// <summary>물컵 하나. 유리잔 모델이 있으면 그것을, 없으면 기본 원기둥을 씁니다. empty 면 물 없이 빈 컵입니다.</summary>
        private GameObject CreateWaterCupVisual(Transform parent, Vector3 localPosition, bool empty = false)
        {
            GameObject cup = new GameObject("WaterCup");
            cup.transform.SetParent(parent, false);
            cup.transform.localPosition = localPosition;

            if (Props != null && Props.waterGlassPrefab != null)
            {
                GameObject glass = Instantiate(Props.waterGlassPrefab, cup.transform);
                glass.name = "Glass";
                glass.transform.localPosition = Vector3.zero;
                glass.transform.localRotation = Quaternion.identity;
                glass.transform.localScale = Vector3.one * Mathf.Max(0.01f, Props.waterGlassScale);
                if (empty)
                {
                    Transform water = glass.transform.Find("Water");
                    if (water != null) water.gameObject.SetActive(false);
                }
                return cup;
            }

            CreateVisualPrimitive(PrimitiveType.Cylinder, cup.transform, "Glass",
                new Vector3(0f, 0.05f, 0f), new Vector3(0.06f, 0.05f, 0.06f), new Color(0.82f, 0.92f, 1f));
            if (!empty)
            {
                CreateVisualPrimitive(PrimitiveType.Cylinder, cup.transform, "Water",
                    new Vector3(0f, 0.08f, 0f), new Vector3(0.05f, 0.003f, 0.05f), new Color(0.35f, 0.65f, 0.95f));
            }
            return cup;
        }

        /// <summary>물이 든 큰 물병 하나. 물병 모델이 있으면 그것을, 없으면 기본 원기둥을 씁니다.</summary>
        private GameObject CreateWaterPitcherVisual(Transform parent, Vector3 localPosition)
        {
            GameObject pitcher = new GameObject("WaterPitcher");
            pitcher.transform.SetParent(parent, false);
            pitcher.transform.localPosition = localPosition;

            if (Props != null && Props.waterPitcherPrefab != null)
            {
                GameObject model = Instantiate(Props.waterPitcherPrefab, pitcher.transform);
                model.name = "Pitcher";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                return pitcher;
            }

            CreateVisualPrimitive(PrimitiveType.Cylinder, pitcher.transform, "Body",
                new Vector3(0f, 0.11f, 0f), new Vector3(0.11f, 0.11f, 0.11f), new Color(0.82f, 0.92f, 1f));
            CreateVisualPrimitive(PrimitiveType.Cylinder, pitcher.transform, "Water",
                new Vector3(0f, 0.08f, 0f), new Vector3(0.1f, 0.07f, 0.1f), new Color(0.35f, 0.65f, 0.95f));
            CreateVisualPrimitive(PrimitiveType.Cube, pitcher.transform, "Handle",
                new Vector3(0.075f, 0.12f, 0f), new Vector3(0.015f, 0.12f, 0.02f), new Color(0.82f, 0.92f, 1f));
            return pitcher;
        }

        private static GameObject CreateSideDishVisual(Transform parent, Vector3 localPosition, Color foodColor)
        {
            GameObject dish = new GameObject("SideDish");
            dish.transform.SetParent(parent, false);
            dish.transform.localPosition = localPosition;
            CreateVisualPrimitive(PrimitiveType.Cylinder, dish.transform, "Plate",
                new Vector3(0f, 0.008f, 0f), new Vector3(0.1f, 0.008f, 0.1f), Color.white);
            CreateVisualPrimitive(PrimitiveType.Sphere, dish.transform, "Food",
                new Vector3(0f, 0.022f, 0f), new Vector3(0.07f, 0.025f, 0.07f), foodColor);
            return dish;
        }

        /// <summary>충돌체 없는 색 도형을 만듭니다. 집기 판정은 부모에 붙는 상자 하나로만 합니다.</summary>
        private static GameObject CreateVisualPrimitive(PrimitiveType type, Transform parent, string name,
            Vector3 localPosition, Vector3 localScale, Color color)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            Collider shapeCollider = shape.GetComponent<Collider>();
            if (shapeCollider != null) Destroy(shapeCollider);
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = localPosition;
            shape.transform.localScale = localScale;
            shape.GetComponent<Renderer>().material.color = color;
            return shape;
        }

        /// <summary>들고 온 물·기본찬 세트를 테이블 자리마다 물컵으로 나눠 놓고, 기본찬은 가운데에 놓습니다.</summary>
        private void PlaceWaterSetOnTable(HospitalityItem item, int tableId)
        {
            int cupCount = 0;
            foreach (Transform child in item.transform)
            {
                if (child.name == "WaterCup") cupCount++;
            }
            cupCount = Mathf.Max(1, cupCount);

            if (!tableSetItems.TryGetValue(tableId, out List<GameObject> placed))
            {
                placed = new List<GameObject>();
                tableSetItems[tableId] = placed;
            }

            Vector3 center = GetTableCenterTop(tableId);
            restaurantTables.TryGetValue(tableId, out RestaurantTable table);
            // 접시 자리(FoodPoint) 높이는 상판보다 살짝 떠 있어서, 실제 상판 윗면 높이에 컵·물병 바닥을 맞춥니다.
            center.y = GetTableTopSurfaceY(tableId, center.y);

            for (int seat = 0; seat < cupCount; seat++)
            {
                Transform foodPoint = table != null ? table.GetFoodPoint(seat) : null;
                Vector3 position;
                if (foodPoint != null)
                {
                    // 손님 앞 접시 자리 옆(오른쪽)에 놓습니다.
                    Vector3 toSeat = foodPoint.position - center;
                    toSeat.y = 0f;
                    Vector3 side = toSeat.sqrMagnitude > 0.0001f
                        ? Vector3.Cross(Vector3.up, toSeat.normalized)
                        : Vector3.right;
                    position = foodPoint.position + side * 0.18f;
                    position.y = center.y;
                }
                else
                {
                    position = center + new Vector3((seat - (cupCount - 1) * 0.5f) * 0.12f, 0f, 0.12f);
                }

                GameObject cupRoot = new GameObject($"TableWaterCup_Table_{tableId}_{seat}");
                CreateWaterCupVisual(cupRoot.transform, Vector3.zero, true);
                PlaceOnSurface(cupRoot, position);
                placed.Add(cupRoot);
            }

            // 물병은 테이블 가운데(살짝 옆)에 둡니다. 손님이 직접 따라 마시는 식입니다.
            GameObject pitcherRoot = new GameObject($"TableWaterPitcher_Table_{tableId}");
            CreateWaterPitcherVisual(pitcherRoot.transform, Vector3.zero);
            PlaceOnSurface(pitcherRoot, center + new Vector3(0.12f, 0f, 0f));
            placed.Add(pitcherRoot);

            if (includeSideDishes)
            {
                GameObject sideDishes = new GameObject($"TableSideDish_Table_{tableId}");
                CreateSideDishVisual(sideDishes.transform, new Vector3(-0.07f, 0f, 0f), new Color(0.8f, 0.2f, 0.12f));
                CreateSideDishVisual(sideDishes.transform, new Vector3(0.07f, 0f, 0f), new Color(0.35f, 0.6f, 0.2f));
                PlaceOnSurface(sideDishes, center);
                placed.Add(sideDishes);
            }

            waitingWaterSets.Remove(tableId);
            waterServedTables.Add(tableId);
            ShowHospitalityHint($"{tableId}번 테이블에 {WaterSetLabel}을 놓았어요.", 1.5f);
        }

        // ───────────────────────── 3. 계산 응대 ─────────────────────────

        /// <summary>
        /// 식사가 끝나면 손님이 카드를 테이블에 내놓습니다. 카드를 집으면 결제되고,
        /// 결제된 카드를 테이블에 돌려 놓으면 계산이 끝납니다. 매출은 이 다음에 반영됩니다.
        /// </summary>
        private IEnumerator RunCheckout(TableOrderData order, List<TestGuest> tableGuests)
        {
            if (!HospitalityActive || order == null || tableGuests == null || tableGuests.Count == 0) yield break;

            int tableId = order.tableId;
            TestGuest leader = tableGuests.Find(guest => guest != null);
            if (leader == null) yield break;

            CreateGuestSubtitleUI(leader.transform);
            ShowGuestSubtitle("손님: 계산할게요!");

            HospitalityItem card = SpawnPaymentCard(tableId);
            float startTime = Time.time;
            bool paymentStarted = false;
            float waitedSeconds = float.MaxValue;

            while (card != null && !card.isDone && Time.time - startTime < checkoutTimeout)
            {
                if (card.isHeld && !paymentStarted)
                {
                    paymentStarted = true;
                    waitedSeconds = Time.time - startTime;
                    HideGuestSubtitle();
                    StartCoroutine(ProcessPayment(card));
                }
                yield return null;
            }

            HideGuestSubtitle();
            RecordCheckoutService(waitedSeconds, card != null && card.isDone);

            if (card != null && card.isDone)
            {
                hospitalityCheckoutsDone++;
                CreateGuestSubtitleUI(leader.transform);
                ShowGuestSubtitle("손님: 감사합니다!");
                yield return new WaitForSeconds(1.2f);
                HideGuestSubtitle();
            }
            else
            {
                // 시간이 지나면 손님이 알아서 계산하고 나갑니다(매출은 그대로 반영).
                RemoveHospitalityItem(card);
                ShowHospitalityHint($"{tableId}번 테이블 손님이 기다리다 직접 계산했어요.", 2f);
            }
        }

        // ───────────────────────── 3-1. 계산대(단상)에서 계산 ─────────────────────────

        [SerializeField, Tooltip("손님이 계산하러 오는 계산대(단상). 비우면 씬에서 'SM_Receiption_Table_URP' 를 찾습니다.")]
        private Transform checkoutPodium;

        [SerializeField, Tooltip("계산대에서 손님이 직원을 기다리는 최대 시간(초). 0 이면 계산할 때까지 계속 기다립니다.")]
        private float podiumCheckoutTimeout = 180f;

        private const float CheckoutReminderSeconds = 12f;
        private const string CheckoutPodiumObjectName = "SM_Receiption_Table_URP";
        private const float CheckoutGuestDistance = 0.85f;
        // 계산대 앞에 가로로 나란히 설 때 손님 사이 간격(m)
        private const float CheckoutSideSpacing = 0.6f;
        private bool checkoutPodiumSearched;
        private Bounds checkoutPodiumBounds;
        // 계산대에 한 팀씩만 섭니다.
        private bool checkoutPodiumBusy;

        /// <summary>
        /// 직접 주문(키오스크가 아닐 때)이고 계산대가 있으면 손님이 계산대까지 걸어가서 계산합니다.
        /// 키오스크 주문은 키오스크에서 이미 결제한 것으로 보고 예전처럼 바로 나갑니다.
        /// </summary>
        private bool UsePodiumCheckout => HospitalityActive && IsCounterPaymentMode && ResolveCheckoutPodium() != null;

        // 블록 에디터 2단계 '결제 방식'(카운터 결제 / 키오스크)
        private const string PaymentModePrefKey = "RestaurantWizard_S1_R1_Value";
        private const string CounterPaymentModeValue = "카운터 결제";
        private const string KioskPaymentModeValue = "키오스크";

        /// <summary>
        /// 결제 방식이 '카운터 결제'면 true. 아직 고르지 않았으면 주문 방식을 따릅니다(키오스크 주문이면 키오스크 결제).
        /// 주문 방식과 상관없이 결제 방식만 봅니다(키오스크로 주문하고 카운터에서 계산할 수도 있음).
        /// </summary>
        private bool IsCounterPaymentMode
        {
            get
            {
                string value = PlayerPrefs.GetString(PaymentModePrefKey, string.Empty);
                if (value == CounterPaymentModeValue) return true;
                if (value == KioskPaymentModeValue) return false;
                return !IsKioskOrderMode;
            }
        }

        private Transform ResolveCheckoutPodium()
        {
            if (checkoutPodium == null && !checkoutPodiumSearched)
            {
                checkoutPodiumSearched = true;
                checkoutPodium = FindRestaurantObject(CheckoutPodiumObjectName);
                if (checkoutPodium != null)
                    Debug.Log($"[Hospitality] 계산대: {checkoutPodium.parent?.name}/{checkoutPodium.name} @ {checkoutPodium.position}");
                else Debug.LogWarning($"[Hospitality] 계산대 '{CheckoutPodiumObjectName}' 를 찾지 못해 테이블에서 계산합니다.");
            }

            if (checkoutPodium != null) checkoutPodiumBounds = GetRendererBounds(checkoutPodium.gameObject);
            return checkoutPodium;
        }

        [SerializeField, Tooltip("계산대(단상)에서 손님이 서는 앞면 방향(계산대 기준 로컬 축). " +
                                 "기본값 (-1,0,0): 서랍이 있는 열린 면(로컬 +X, 직원 쪽)의 반대편입니다.")]
        private Vector3 checkoutGuestSideLocal = Vector3.left;

        /// <summary>
        /// 계산대에서 손님이 서는 자리: 계산대 앞면(서랍 있는 직원 쪽의 반대편) 바로 앞입니다.
        /// 그 면이 NavMesh 밖이거나 가게 안에서 갈 수 없으면, 네 옆면 중 걸어서 가장 가까운 쪽을 씁니다.
        /// </summary>
        private Vector3 GetCheckoutGuestPoint(Vector3 from, out Vector3 facePodium)
        {
            Bounds bounds = checkoutPodiumBounds;
            Vector3 center = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            UnityEngine.AI.NavMesh.SamplePosition(from, out UnityEngine.AI.NavMeshHit fromHit, 2f,
                UnityEngine.AI.NavMesh.AllAreas);
            Vector3 start = fromHit.hit ? fromHit.position : from;
            UnityEngine.AI.NavMeshPath path = new UnityEngine.AI.NavMeshPath();

            // 1) 계산대 앞면
            Vector3 front = checkoutPodium.TransformDirection(checkoutGuestSideLocal);
            front.y = 0f;
            if (front.sqrMagnitude > 0.0001f)
            {
                front.Normalize();
                float reach = Mathf.Abs(front.x) * bounds.extents.x + Mathf.Abs(front.z) * bounds.extents.z +
                              CheckoutGuestDistance * 0.6f;
                Vector3 frontPoint = center + front * reach;
                if (UnityEngine.AI.NavMesh.SamplePosition(frontPoint, out UnityEngine.AI.NavMeshHit frontHit, 0.35f,
                        UnityEngine.AI.NavMesh.AllAreas) &&
                    UnityEngine.AI.NavMesh.CalculatePath(start, frontHit.position, UnityEngine.AI.NavMesh.AllAreas, path) &&
                    path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
                {
                    facePodium = -front;
                    return frontHit.position;
                }
            }

            // 2) 앞면에 갈 수 없으면 걸어서 가장 가까운 옆면
            Vector3[] sides =
            {
                Vector3.forward * (bounds.extents.z + CheckoutGuestDistance * 0.6f),
                Vector3.back * (bounds.extents.z + CheckoutGuestDistance * 0.6f),
                Vector3.right * (bounds.extents.x + CheckoutGuestDistance * 0.6f),
                Vector3.left * (bounds.extents.x + CheckoutGuestDistance * 0.6f)
            };

            Vector3 best = center + sides[1];
            float bestLength = float.PositiveInfinity;
            foreach (Vector3 side in sides)
            {
                Vector3 candidate = center + side;
                if (!UnityEngine.AI.NavMesh.SamplePosition(candidate, out UnityEngine.AI.NavMeshHit hit, 0.35f,
                        UnityEngine.AI.NavMesh.AllAreas)) continue;

                float length = float.PositiveInfinity;
                if (UnityEngine.AI.NavMesh.CalculatePath(start, hit.position, UnityEngine.AI.NavMesh.AllAreas, path) &&
                    path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
                {
                    length = 0f;
                    for (int i = 1; i < path.corners.Length; i++)
                        length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                }
                else
                {
                    // 경로를 못 구하면 직선거리에 벌점을 줘서 마지막 후보로만 씁니다.
                    length = 1000f + Vector3.Distance(start, hit.position);
                }

                if (length < bestLength)
                {
                    bestLength = length;
                    best = hit.position;
                }
            }

            facePodium = center - best;
            facePodium.y = 0f;
            return best;
        }

        /// <summary>
        /// 식사를 마친 팀이 일어나 계산대로 걸어가고, 대표 손님이 카드를 내밉니다.
        /// 카드를 집으면 결제되고, 결제된 카드를 계산대(또는 손님)에 돌려 드리면 끝납니다.
        /// 팀이 떠난 테이블은 그동안 치우기 단계로 넘어갈 수 있습니다.
        /// </summary>
        private IEnumerator RunPodiumCheckout(TableOrderData order, List<TestGuest> tableGuests)
        {
            int tableId = order.tableId;
            List<TestGuest> team = tableGuests.FindAll(guest => guest != null);
            if (team.Count == 0) yield break;

            // 앞 팀이 계산 중이면 자리에서 기다립니다.
            float waitStart = Time.time;
            while (checkoutPodiumBusy &&
                   (podiumCheckoutTimeout <= 0f || Time.time - waitStart < podiumCheckoutTimeout))
            {
                yield return null;
            }
            checkoutPodiumBusy = true;
            Debug.Log($"[Hospitality] {tableId}번 테이블 {team.Count}명이 계산대로 갑니다.");

            Vector3 guestPoint = GetCheckoutGuestPoint(team[0].transform.position, out Vector3 facePodium);
            Debug.Log($"[Hospitality] 계산대 손님 자리 {guestPoint} (계산대 {checkoutPodium.position})");
            Vector3 sideDirection = facePodium.sqrMagnitude > 0.0001f
                ? Vector3.Cross(Vector3.up, facePodium.normalized)
                : Vector3.right;

            int arrived = 0;
            for (int i = 0; i < team.Count; i++)
            {
                // 대표 손님이 계산대 바로 앞, 나머지는 양옆으로 번갈아 나란히(가로로) 섭니다. 모두 계산대를 봅니다.
                int step = (i + 1) / 2;
                float sign = i % 2 == 1 ? 1f : -1f;
                Vector3 target = guestPoint + sideDirection * (CheckoutSideSpacing * step * sign);
                if (UnityEngine.AI.NavMesh.SamplePosition(target, out UnityEngine.AI.NavMeshHit standHit, 0.4f,
                        UnityEngine.AI.NavMesh.AllAreas))
                {
                    target = standHit.position;
                }
                team[i].WalkToCheckout(target, facePodium, () => arrived++);
            }

            float walkStart = Time.time;
            while (arrived < team.Count && Time.time - walkStart < outdoorArrivalTimeout)
            {
                yield return null;
            }

            TestGuest leader = team[0];
            if (leader == null)
            {
                checkoutPodiumBusy = false;
                yield break;
            }

            Debug.Log($"[Hospitality] {tableId}번 테이블 {team.Count}명 계산대 도착({arrived}/{team.Count}), 계산 대기 시작");

            CreateGuestSubtitleUI(leader.transform);
            ShowGuestSubtitle("손님: 계산할게요!");
            ShowHospitalityHint($"{tableId}번 테이블 손님이 계산대에서 기다려요.", 2.5f);

            HospitalityItem card = SpawnPaymentCardAtPodium(tableId);
            Bounds podium = checkoutPodiumBounds;
            GameObject podiumLabel = CreateHospitalityLabel("CheckoutPodiumLabel",
                new Vector3(podium.center.x, podium.max.y + 0.75f, podium.center.z),
                "계산대", $"{tableId}번 테이블 계산 대기", HudTheme.Role.WarnFill, HudTheme.Role.OnWarn);

            float startTime = Time.time;
            float nextReminder = Time.time + CheckoutReminderSeconds;
            bool paymentStarted = false;
            float waitedSeconds = float.MaxValue;

            // 직원이 와서 계산할 때까지 기다립니다(podiumCheckoutTimeout 이 0 이면 끝까지 기다림).
            while (card != null && !card.isDone &&
                   (podiumCheckoutTimeout <= 0f || Time.time - startTime < podiumCheckoutTimeout))
            {
                if (card.isHeld && !paymentStarted)
                {
                    paymentStarted = true;
                    waitedSeconds = Time.time - startTime;
                    HideGuestSubtitle();
                    StartCoroutine(ProcessPayment(card));
                }

                if (!paymentStarted && Time.time >= nextReminder && leader != null)
                {
                    nextReminder = Time.time + CheckoutReminderSeconds;
                    StartCoroutine(ShowHospitalityGuestLine(leader.transform, "손님", "저기요, 계산이요~", 2f));
                    ShowHospitalityHint($"{tableId}번 테이블 손님이 계산대에서 기다리고 있어요.", 2f);
                }
                yield return null;
            }

            if (podiumLabel != null) Destroy(podiumLabel);
            HideGuestSubtitle();
            Debug.Log($"[Hospitality] {tableId}번 테이블 계산 " +
                      (card != null && card.isDone ? "완료" : $"시간 초과({Time.time - startTime:0}초)"));
            RecordCheckoutService(waitedSeconds, card != null && card.isDone);
            if (card != null && card.isDone)
            {
                hospitalityCheckoutsDone++;
                CreateGuestSubtitleUI(leader.transform);
                ShowGuestSubtitle("손님: 감사합니다!\n잘 먹었어요.");
                yield return new WaitForSeconds(1.2f);
                HideGuestSubtitle();
            }
            else
            {
                RemoveHospitalityItem(card);
                ShowHospitalityHint($"{tableId}번 테이블 손님이 기다리다 직접 계산했어요.", 2f);
            }

            checkoutPodiumBusy = false;
        }

        private HospitalityItem SpawnPaymentCardAtPodium(int tableId)
        {
            GameObject root = new GameObject($"PaymentCard_Table_{tableId}");
            CreateVisualPrimitive(PrimitiveType.Cube, root.transform, "Card",
                new Vector3(0f, 0.002f, 0f), new Vector3(0.085f, 0.004f, 0.054f), new Color(0.12f, 0.22f, 0.55f));
            CreateVisualPrimitive(PrimitiveType.Cube, root.transform, "Chip",
                new Vector3(-0.022f, 0.0045f, 0f), new Vector3(0.012f, 0.001f, 0.01f), new Color(0.9f, 0.78f, 0.3f));

            Bounds bounds = checkoutPodiumBounds;
            PlaceOnSurface(root, new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));

            HospitalityItem item = SetupHospitalityItem(root, HospitalityItem.Kind.PaymentCard, tableId);
            item.returnAtPodium = true;
            CreateHospitalityCard(root.transform, new Vector3(0f, 0.3f, 0f),
                $"{tableId}번", "계산 · 카드", "받기",
                () => PickupHospitalityItem(item, null));
            return item;
        }

        /// <summary>결제된 카드를 계산대 위나 대표 손님 가까이 가져가면 돌려 드린 것으로 봅니다.</summary>
        private bool IsNearCheckoutReturn(GameObject held, int tableId)
        {
            if (held == null || checkoutPodium == null) return false;
            Vector3 center = GetRendererBounds(held).center;

            Bounds expanded = checkoutPodiumBounds;
            expanded.Expand(new Vector3(0.3f, 0.4f, 0.3f));
            if (expanded.Contains(center)) return true;

            TestGuest leader = activeGuests.Find(guest => guest != null && guest.currentTableId == tableId);
            if (leader == null) return false;
            Vector3 offset = center - leader.transform.position;
            return new Vector2(offset.x, offset.z).magnitude <= 0.7f;
        }

        private bool TryReturnPaymentCardAtPodium(HeldFoodSlot slot)
        {
            HospitalityItem item = GetHeldHospitalityItem(slot);
            if (item == null || item.kind != HospitalityItem.Kind.PaymentCard || !item.returnAtPodium) return false;
            if (!item.isPaid) return true;

            ReleaseHospitalitySlot(slot);
            item.isDone = true;
            Destroy(item.gameObject);
            return true;
        }

        private HospitalityItem SpawnPaymentCard(int tableId)
        {
            GameObject root = new GameObject($"PaymentCard_Table_{tableId}");
            CreateVisualPrimitive(PrimitiveType.Cube, root.transform, "Card",
                new Vector3(0f, 0.002f, 0f), new Vector3(0.085f, 0.004f, 0.054f), new Color(0.12f, 0.22f, 0.55f));
            CreateVisualPrimitive(PrimitiveType.Cube, root.transform, "Chip",
                new Vector3(-0.022f, 0.0045f, 0f), new Vector3(0.012f, 0.001f, 0.01f), new Color(0.9f, 0.78f, 0.3f));

            Vector3 position = GetTableCenterTop(tableId);
            if (restaurantTables.TryGetValue(tableId, out RestaurantTable table))
            {
                Transform foodPoint = table.GetFoodPoint(0);
                if (foodPoint != null)
                {
                    // 첫 손님 접시와 테이블 가운데 사이에 놓습니다.
                    position = Vector3.Lerp(foodPoint.position, position, 0.5f);
                    position.y = GetTableCenterTop(tableId).y;
                }
            }

            PlaceOnSurface(root, position);
            HospitalityItem item = SetupHospitalityItem(root, HospitalityItem.Kind.PaymentCard, tableId);
            CreateHospitalityCard(root.transform, new Vector3(0f, 0.35f, 0f),
                $"{tableId}번", "계산 · 카드", "받기",
                () => PickupHospitalityItem(item, null));
            return item;
        }

        private IEnumerator ProcessPayment(HospitalityItem card)
        {
            string processing = "결제 중...";
            ShowSubtitle(processing);
            yield return new WaitForSeconds(PaymentProcessSeconds);
            if (card == null || card.isDone) yield break;

            card.isPaid = true;
            AudioManager.Instance.PlayButtonClick();
            ShowHospitalityHint($"결제 완료!\n카드를 {card.tableId}번 테이블 손님께 돌려드리세요.", 2.5f);
        }

        // ───────────────────────── 4. 치우기·세팅 ─────────────────────────

        /// <summary>
        /// 손님이 나간 뒤 남은 그릇·물컵·기본찬을 하나씩 퇴식구로 옮기고, 테이블을 닦아야 끝납니다.
        /// 끝나기 전까지 테이블은 비워지지 않아서 다음 손님을 받을 수 없습니다.
        /// </summary>
        private IEnumerator RunTableClearing(TableOrderData order)
        {
            if (order == null) yield break;
            int tableId = order.tableId;

            if (!HospitalityActive)
            {
                CleanupHospitalityForTable(tableId);
                yield break;
            }

            List<HospitalityItem> dishes = new List<HospitalityItem>();
            dirtyDishes[tableId] = dishes;

            // 음식 접시는 이제 치울 그릇이 됩니다. 기존 정리 코드(DestroyOrderFoodObjects)가 지우지 않도록 넘겨받습니다.
            foreach (FoodOrderUnit unit in order.units)
            {
                if (unit == null || unit.servedFoodObject == null) continue;
                dishKindKeys[unit.servedFoodObject] = "food:" + (unit.menuName ?? "메뉴");
                dishes.Add(SetupHospitalityItem(unit.servedFoodObject, HospitalityItem.Kind.DirtyDish, tableId));
                unit.servedFoodObject = null;
            }

            if (tableSetItems.TryGetValue(tableId, out List<GameObject> setItems))
            {
                foreach (GameObject setItem in setItems)
                {
                    if (setItem == null) continue;
                    dishKindKeys[setItem] = setItem.name.Contains("Pitcher") ? "pitcher"
                        : setItem.name.Contains("Cup") ? "cup"
                        : "side";
                    dishes.Add(SetupHospitalityItem(setItem, HospitalityItem.Kind.DirtyDish, tableId));
                }
                tableSetItems.Remove(tableId);
            }

            // 아직 준비대에 남은 물 세트(끝내 못 낸 것)는 치울 것이 아니라 그냥 정리합니다.
            if (waitingWaterSets.TryGetValue(tableId, out HospitalityItem leftoverWater))
            {
                RemoveHospitalityItem(leftoverWater);
                waitingWaterSets.Remove(tableId);
            }

            Vector3 labelPosition = GetTableCenterTop(tableId) + Vector3.up * 0.6f;
            TextMeshProUGUI labelBody;
            GameObject label = CreateHospitalityLabel("TableClearingLabel", labelPosition,
                $"{tableId}번", "그릇 치우기", HudTheme.Role.WarnFill, HudTheme.Role.OnWarn, out labelBody);

            float startTime = Time.time;
            bool timedOut = false;

            HospitalityItem busTray = null;
            if (dishes.Count > 0)
            {
                EnsureDishReturnMarker();
                // 물 준비대 쪽(행주 옆)에 그릇 나르는 쟁반을 놓습니다. 쟁반을 들고 테이블을 터치하면 그릇이 한 번에 실립니다.
                busTray = SpawnBusTray(tableId);
                ShowHospitalityHint($"쟁반을 들고 {tableId}번 테이블 그릇을 담아 퇴식구에 놓아 주세요.", 2.5f);
            }

            while (true)
            {
                dishes.RemoveAll(dish => dish == null || dish.isDone);
                if (dishes.Count == 0)
                {
                    // 그릇을 다 치우면 쟁반은 사라집니다(손에 들고 있었어도).
                    RemoveHospitalityItem(busTray);
                    busTray = null;
                    break;
                }
                if (Time.time - startTime >= tableClearTimeout)
                {
                    timedOut = true;
                    break;
                }

                if (labelBody != null) labelBody.text = $"그릇 치우기 · 남은 {dishes.Count}개";
                yield return null;
            }

            // 닦기: 테이블 위에 행주가 놓이고, 행주를 집어 문질러야 닦입니다.
            HospitalityItem towel = null;
            if (!timedOut)
            {
                wipeProgress[tableId] = 0f;
                towel = SpawnTowel(tableId);
                ShowHospitalityHint($"물 준비대에서 행주를 집어 {tableId}번 테이블을 닦아 주세요.", 2.5f);

                while (wipeProgress[tableId] < tableWipeDistance)
                {
                    if (Time.time - startTime >= tableClearTimeout)
                    {
                        timedOut = true;
                        break;
                    }

                    if (labelBody != null)
                    {
                        int percent = Mathf.RoundToInt(Mathf.Clamp01(wipeProgress[tableId] / tableWipeDistance) * 100f);
                        labelBody.text = $"테이블 닦기 · {percent}%";
                    }
                    yield return null;
                }
            }

            wipeProgress.Remove(tableId);
            dirtyDishes.Remove(tableId);
            if (label != null) Destroy(label);
            // 다 닦으면 행주는 손에서 사라집니다.
            RemoveHospitalityItem(towel);
            RemoveHospitalityItem(busTray);

            hospitalityClearingTotal++;
            if (timedOut)
            {
                foreach (HospitalityItem dish in dishes) RemoveHospitalityItem(dish);
                ShowHospitalityHint($"{tableId}번 테이블이 늦게 정리됐어요.", 2f);
            }
            else
            {
                hospitalityTablesCleared++;
                ShowHospitalityHint($"{tableId}번 테이블 세팅 완료!\n다음 손님을 받을 수 있어요.", 2f);
            }

            CleanupHospitalityForTable(tableId);
        }

        /// <summary>치우기를 따로 돌리고 끝나면 알려 줍니다(계산대 계산과 동시에 진행할 때).</summary>
        private IEnumerator RunTableClearingThen(TableOrderData order, Action onDone)
        {
            // 손님이 의자에서 일어나 자리를 비울 때까지 잠깐 기다립니다.
            yield return new WaitForSeconds(1.5f);
            yield return StartCoroutine(RunTableClearing(order));
            onDone?.Invoke();
        }

        [SerializeField, Tooltip("치운 그릇을 올려놓는 퇴식구 카운터. 비우면 주방의 'SM_Kitchen_Cabinet_02_URP'(빈 스테인리스 카운터)를 씁니다.")]
        private Transform dishReturnCounter;

        private const string DishReturnCounterObjectName = "SM_Kitchen_Cabinet_02_URP";
        private bool dishReturnCounterSearched;
        private Bounds dishReturnCounterBounds;

        private Transform ResolveDishReturnCounter()
        {
            if (dishReturnCounter == null && !dishReturnCounterSearched)
            {
                dishReturnCounterSearched = true;
                dishReturnCounter = FindRestaurantObject(DishReturnCounterObjectName);
                if (dishReturnCounter == null)
                    Debug.LogWarning($"[Hospitality] 퇴식구 카운터 '{DishReturnCounterObjectName}' 를 찾지 못해 기본 위치를 씁니다.");
            }

            if (dishReturnCounter != null) dishReturnCounterBounds = GetRendererBounds(dishReturnCounter.gameObject);
            return dishReturnCounter;
        }

        private const string RestaurantPropsRootName = "Resturant Props";

        /// <summary>
        /// 이름으로 우리 식당 안의 물건을 찾습니다. 길 건너 상점(Exterior_Background)에도 같은 모델이 여러 개 있어서
        /// GameObject.Find 는 엉뚱한 가게 계산대를 고를 수 있었습니다(2026-11-29: 손님이 30m 떨어진 건너편 가게로 걸어 나감).
        /// 식당 소품 묶음(Resturant Props) 아래를 먼저 찾고, 없으면 정문 안쪽에서 가장 가까운 것을 씁니다.
        /// </summary>
        private Transform FindRestaurantObject(string objectName)
        {
            EnsureOutdoorPoints();
            Vector3 anchor = guestEntranceInside != null ? guestEntranceInside.position : transform.position;

            Transform best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (Transform candidate in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (candidate.name != objectName) continue;
                if (candidate.parent != null && candidate.parent.name == RestaurantPropsRootName) return candidate;
                if (candidate.GetComponentInParent<Transform>() != null &&
                    candidate.root.name.StartsWith("Exterior", StringComparison.OrdinalIgnoreCase)) continue;

                float distance = Vector3.Distance(candidate.position, anchor);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
            return best;
        }

        /// <summary>퇴식구(카운터 윗면 가운데)에 안내 표시를 한 번 만듭니다.</summary>
        private void EnsureDishReturnMarker()
        {
            if (dishReturnMarker != null) return;

            Vector3 position;
            if (ResolveDishReturnCounter() != null)
            {
                Bounds bounds = dishReturnCounterBounds;
                position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            }
            else
            {
                ResolveStationPosition(false, out position, out _);
            }

            resolvedDishReturnPosition = position;
            dishReturnResolved = true;

            dishReturnMarker = CreateHospitalityLabel("DishReturnMarker", position + Vector3.up * 0.45f,
                "퇴식구", "그릇 올려놓기", HudTheme.Role.InfoFill, HudTheme.Role.OnInfo);
        }

        /// <summary>들고 있는 그릇이 퇴식구 카운터 윗면 위(조금 떠 있어도 됨)에 닿았는지 봅니다.</summary>
        private bool IsNearDishReturn(GameObject held)
        {
            if (!dishReturnResolved || held == null) return false;
            Bounds heldBounds = GetRendererBounds(held);

            if (dishReturnCounter != null)
            {
                Bounds counter = dishReturnCounterBounds;
                Vector3 center = heldBounds.center;
                // 판정을 넉넉하게(2026-12-01): 퇴식구 카운터 가장자리 밖 20cm, 윗면 위 30cm ~ 아래 35cm.
                bool overTop = center.x >= counter.min.x - 0.2f && center.x <= counter.max.x + 0.2f &&
                               center.z >= counter.min.z - 0.2f && center.z <= counter.max.z + 0.2f;
                float heightAboveTop = heldBounds.min.y - counter.max.y;
                return overTop && heightAboveTop <= 0.3f && heightAboveTop >= -0.35f;
            }

            Vector3 offset = heldBounds.center - resolvedDishReturnPosition;
            return new Vector2(offset.x, offset.z).magnitude <= DishReturnRadius + 0.2f &&
                   Mathf.Abs(offset.y) <= 0.6f;
        }

        /// <summary>손(맨손·컨트롤러) 위치가 퇴식구 카운터에 닿았는지 넉넉하게 봅니다.</summary>
        private bool IsHandAtDishReturn(Vector3 hand)
        {
            if (!dishReturnResolved) return false;
            if (dishReturnCounter != null)
            {
                Bounds counter = dishReturnCounterBounds;
                bool overTop = hand.x >= counter.min.x - 0.2f && hand.x <= counter.max.x + 0.2f &&
                               hand.z >= counter.min.z - 0.2f && hand.z <= counter.max.z + 0.2f;
                float height = hand.y - counter.max.y;
                return overTop && height <= 0.3f && height >= -0.4f;
            }
            Vector3 offset = hand - resolvedDishReturnPosition;
            return new Vector2(offset.x, offset.z).magnitude <= DishReturnRadius + 0.25f && Mathf.Abs(offset.y) <= 0.7f;
        }

        /// <summary>
        /// 그릇·그릇 쟁반을 든 채 어느 손(맨손·컨트롤러)이든 퇴식구에 닿으면 든 그릇을 모두 퇴식구에 내려놓습니다(2026-12-01).
        /// </summary>
        private void UpdateHandDishReturnTouch()
        {
            bool holdingDishes = GetHeldBusTray() != null;
            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                HospitalityItem held = GetHeldHospitalityItem(slot);
                if (held != null && held.kind == HospitalityItem.Kind.DirtyDish) holdingDishes = true;
            }
            if (!holdingDishes) return;

            for (int hand = 0; hand < 2; hand++)
            {
                Transform anchor = FindHandAnchor(hand == 0);
                if (anchor != null && IsHandAtDishReturn(anchor.position))
                {
                    ReturnAllHeldDirtyDishes();
                    return;
                }
            }
        }

        private bool IsDishReturnHit(Transform hit)
        {
            if (dishReturnMarker != null && hit.IsChildOf(dishReturnMarker.transform)) return true;
            return dishReturnCounter != null && hit.IsChildOf(dishReturnCounter);
        }

        /// <summary>처리한 그릇을 카운터 위에 잠깐 놓아 보여 주고 사라지게 합니다.</summary>
        private IEnumerator ShowReturnedDishThenRemove(GameObject dish, int placeIndex)
        {
            if (dish == null) yield break;

            if (dishReturnCounter != null)
            {
                Bounds counter = dishReturnCounterBounds;
                Vector3 current = GetRendererBounds(dish).center;
                // 함께 내려놓은 그릇끼리 겹쳐 보이지 않게 카운터 긴 방향으로 나란히 놓습니다.
                Vector3 along = counter.size.x >= counter.size.z ? Vector3.right : Vector3.forward;
                current += along * (0.3f * placeIndex);
                Vector3 spot = new Vector3(
                    Mathf.Clamp(current.x, counter.min.x + 0.15f, counter.max.x - 0.15f),
                    counter.max.y,
                    Mathf.Clamp(current.z, counter.min.z + 0.15f, counter.max.z - 0.15f));
                PlaceOnSurface(dish, spot);
            }

            yield return new WaitForSeconds(1f);
            if (dish != null) Destroy(dish);
        }

        // 물 준비대 기준 바깥쪽 거리(접시 줄 한 칸 = rowStep): 물 쟁반 → 행주 → 그릇 나르는 쟁반 순서
        private const float TowelStationOffset = 1.6f;
        private const float BusTrayStationOffset = 2.5f;

        /// <summary>그릇을 한 번에 나르는 쟁반을 행주 옆 빈 곳에 놓습니다.</summary>
        private HospitalityItem SpawnBusTray(int tableId)
        {
            GameObject root = new GameObject($"BusTray_Table_{tableId}");
            float baseY;
            if (Props != null && Props.trayPrefab != null)
            {
                // 그릇 쟁반은 물 쟁반보다 크게(1.4배) 써서 그릇이 겹치지 않게 놓을 자리를 넉넉히 둡니다.
                float scale = Mathf.Max(0.01f, Props.trayScale) * BusTrayScaleMultiplier;
                GameObject tray = Instantiate(Props.trayPrefab, root.transform);
                tray.name = "Tray";
                tray.transform.localPosition = Vector3.zero;
                tray.transform.localRotation = Quaternion.identity;
                tray.transform.localScale = Vector3.one * scale;
                baseY = 0.022f * scale;
            }
            else
            {
                CreateVisualPrimitive(PrimitiveType.Cube, root.transform, "Tray",
                    new Vector3(0f, 0.01f, 0f), new Vector3(0.36f, 0.02f, 0.56f), new Color(0.45f, 0.3f, 0.18f));
                baseY = 0.02f;
            }

            // 쟁반 안쪽 크기(가장자리 턱 빼고)를 처음 놓인 수평 자세에서 재 둡니다. 그릇 배치 칸 계산에 씁니다.
            Bounds trayBounds = GetVisibleRendererBounds(root);
            busTrayInner[root] = new Vector3(trayBounds.size.x * 0.84f, baseY, trayBounds.size.z * 0.86f);

            ResolveStationPosition(true, out Vector3 stationBase, out Vector3 rowStep);
            int trayIndex = 0;
            foreach (HospitalityItem other in FindObjectsByType<HospitalityItem>(FindObjectsSortMode.None))
            {
                if (other != null && other.kind == HospitalityItem.Kind.BusTray && !other.isDone) trayIndex++;
            }
            PlaceOnSurface(root, stationBase - rowStep * (BusTrayStationOffset + 0.6f * trayIndex));

            HospitalityItem item = SetupHospitalityItem(root, HospitalityItem.Kind.BusTray, tableId);
            CreateHospitalityCard(root.transform, new Vector3(0f, 0.35f, 0f), $"{tableId}번", "그릇 쟁반", "집기",
                () => PickupHospitalityItem(item, null));
            return item;
        }

        /// <summary>손에 든 그릇 쟁반을 돌려줍니다. 없으면 null 입니다.</summary>
        private HospitalityItem GetHeldBusTray()
        {
            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                HospitalityItem held = GetHeldHospitalityItem(slot);
                if (held != null && held.kind == HospitalityItem.Kind.BusTray) return held;
            }
            return null;
        }

        // 그릇 쟁반을 물 쟁반보다 크게 쓰는 배율
        private const float BusTrayScaleMultiplier = 1.4f;
        // 그릇 쟁반 안쪽 크기(x: 폭, y: 바닥 높이, z: 길이, 쟁반 기준)
        private readonly Dictionary<GameObject, Vector3> busTrayInner = new Dictionary<GameObject, Vector3>();
        // 쟁반에 올리기 전 그릇 크기(쟁반 기준). 그릇 수가 바뀔 때마다 이 크기에서 다시 줄여 배치합니다.
        private readonly Dictionary<GameObject, Vector3> trayDishOriginalScale = new Dictionary<GameObject, Vector3>();

        /// <summary>치울 그릇 하나를 들고 있는 쟁반 위에 싣고, 쟁반 위 그릇 전체를 겹치지 않게 다시 배치합니다.</summary>
        private void LoadDishOnTray(HospitalityItem tray, HospitalityItem dish)
        {
            if (tray == null || dish == null || dish.isDone || dish.onTray) return;

            dish.onTray = true;
            foreach (Collider dishCollider in dish.GetComponentsInChildren<Collider>(true)) dishCollider.enabled = false;
            Transform oldCard = dish.transform.Find("HospitalityCard");
            if (oldCard != null) Destroy(oldCard.gameObject);

            dish.transform.SetParent(tray.transform, true);
            trayDishOriginalScale[dish.gameObject] = dish.transform.localScale;
            LayoutTrayDishes(tray);
        }

        /// <summary>
        /// 쟁반 위 그릇을 원래 크기 그대로 칸에 하나씩 놓습니다(2026-12-01). 칸 크기는 실린 그릇 중 가장 큰 것에 맞추고,
        /// 쟁반 안쪽에 들어가는 칸 수만큼만 보여 줍니다. 더 실린 그릇은 숨겨 두고(실린 것으로는 셈) 퇴식구에서 다시 보입니다.
        /// 그래서 그릇이 겹치거나 줄어들지 않습니다.
        /// </summary>
        private void LayoutTrayDishes(HospitalityItem tray)
        {
            List<HospitalityItem> dishes = new List<HospitalityItem>();
            foreach (Transform child in tray.transform)
            {
                HospitalityItem onTray = child.GetComponent<HospitalityItem>();
                if (onTray != null && onTray.onTray && !onTray.isDone) dishes.Add(onTray);
            }
            if (dishes.Count == 0) return;

            if (!busTrayInner.TryGetValue(tray.gameObject, out Vector3 inner)) inner = new Vector3(0.3f, 0.03f, 0.45f);

            // 쟁반 위에는 대표만 보여 줍니다: 물병 1개, 물컵 1개, 음식은 종류별로 1개씩(최대 2종류).
            // 나머지는 숨겨 두고(실린 것으로는 셈) 퇴식구에서 다시 보입니다.
            List<HospitalityItem> shown = new List<HospitalityItem>();
            List<string> foodKinds = new List<string>();
            bool hasPitcher = false, hasCup = false;
            foreach (HospitalityItem dish in dishes)
            {
                dishKindKeys.TryGetValue(dish.gameObject, out string key);
                key = key ?? "food:" + dish.name;
                bool show = false;
                if (key == "pitcher") { show = !hasPitcher; hasPitcher = true; }
                else if (key == "cup") { show = !hasCup; hasCup = true; }
                else if (key.StartsWith("food:") && !foodKinds.Contains(key) && foodKinds.Count < 2)
                {
                    foodKinds.Add(key);
                    show = true;
                }
                if (show) shown.Add(dish);
                else SetDishVisible(dish.gameObject, false);
            }
            // 순서: 물병, 물컵, 음식
            shown.Sort((a, b) => DishOrder(a).CompareTo(DishOrder(b)));
            dishes = shown;
            if (dishes.Count == 0) return;

            // 원래 크기 그대로, 각자 크기만큼 2열로 차곡차곡 놓습니다(대표 물건은 모두 보입니다).
            // 예전에는 가장 큰 물건(물병 등) 크기로 칸을 똑같이 나눠서 칸이 1~2개뿐이라 나머지가 숨겨졌습니다.
            const float gap = 0.012f;
            List<HospitalityItem>[] columnItems = { new List<HospitalityItem>(), new List<HospitalityItem>() };
            float[] columnLength = new float[2];
            Dictionary<HospitalityItem, float> depth = new Dictionary<HospitalityItem, float>();
            int columnCount = dishes.Count >= 2 ? 2 : 1;

            foreach (HospitalityItem dish in dishes)
            {
                dish.transform.localRotation = Quaternion.identity;
                if (trayDishOriginalScale.TryGetValue(dish.gameObject, out Vector3 original))
                    dish.transform.localScale = original;
                SetDishVisible(dish.gameObject, true);
                Vector3 localSize = tray.transform.InverseTransformVector(GetRendererBounds(dish.gameObject).size);
                float d = Mathf.Max(0.03f, Mathf.Abs(localSize.z));
                depth[dish] = d;

                int column = columnCount == 1 || columnLength[0] <= columnLength[1] ? 0 : 1;
                columnItems[column].Add(dish);
                columnLength[column] += d + (columnItems[column].Count > 1 ? gap : 0f);
            }

            for (int column = 0; column < columnCount; column++)
            {
                float x = columnCount == 1 ? 0f : (column == 0 ? -inner.x * 0.25f : inner.x * 0.25f);
                float z = -columnLength[column] * 0.5f;
                foreach (HospitalityItem dish in columnItems[column])
                {
                    float d = depth[dish];
                    Vector3 local = new Vector3(x, inner.y, z + d * 0.5f);
                    z += d + gap;

                    Bounds bounds = GetRendererBounds(dish.gameObject);
                    Vector3 dishBottomLocal = tray.transform.InverseTransformPoint(
                        new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
                    dish.transform.localPosition += local - dishBottomLocal;
                }
            }
        }

        // 치울 그릇 종류(pitcher / cup / side / food:메뉴이름). 쟁반에 대표만 보여 줄 때 씁니다.
        private readonly Dictionary<GameObject, string> dishKindKeys = new Dictionary<GameObject, string>();

        private int DishOrder(HospitalityItem dish)
        {
            dishKindKeys.TryGetValue(dish.gameObject, out string key);
            if (key == "pitcher") return 0;
            if (key == "cup") return 1;
            return 2;
        }

        private static void SetDishVisible(GameObject dish, bool visible)
        {
            foreach (Renderer renderer in dish.GetComponentsInChildren<Renderer>(true)) renderer.enabled = visible;
        }

        /// <summary>쟁반을 든 채 테이블을 터치하면 그 테이블의 치울 그릇이 모두 쟁반에 실립니다.</summary>
        private bool LoadTableDishesOnTray(int tableId)
        {
            HospitalityItem tray = GetHeldBusTray();
            if (tray == null || !dirtyDishes.TryGetValue(tableId, out List<HospitalityItem> dishes)) return false;

            int loaded = 0;
            foreach (HospitalityItem dish in dishes)
            {
                if (dish == null || dish.isDone || dish.onTray || dish.isHeld) continue;
                LoadDishOnTray(tray, dish);
                loaded++;
            }

            if (loaded > 0) ShowHospitalityHint($"그릇 {loaded}개를 쟁반에 담았어요.\n퇴식구로 가져가세요.", 1.5f);
            return loaded > 0;
        }

        /// <summary>쟁반에 실린 그릇을 모두 퇴식구에 내려놓습니다. 내려놓은 개수를 돌려줍니다.</summary>
        private int ReturnTrayDishes()
        {
            HospitalityItem tray = GetHeldBusTray();
            if (tray == null) return 0;

            List<HospitalityItem> loaded = new List<HospitalityItem>();
            foreach (Transform child in tray.transform)
            {
                HospitalityItem dish = child.GetComponent<HospitalityItem>();
                if (dish != null && dish.onTray && !dish.isDone) loaded.Add(dish);
            }

            for (int i = 0; i < loaded.Count; i++)
            {
                HospitalityItem dish = loaded[i];
                dish.isDone = true;
                dish.onTray = false;
                // 쟁반이 꽉 차 숨겨 두었던 그릇도 퇴식구에서는 보이게 합니다.
                SetDishVisible(dish.gameObject, true);
                trayDishOriginalScale.Remove(dish.gameObject);
                dishKindKeys.Remove(dish.gameObject);
                dish.transform.SetParent(null, true);
                StartCoroutine(ShowReturnedDishThenRemove(dish.gameObject, i));
            }
            return loaded.Count;
        }

        /// <summary>닦기를 시작한 테이블 가운데에 접힌 행주를 놓습니다.</summary>
        private HospitalityItem SpawnTowel(int tableId)
        {
            GameObject root = new GameObject($"Towel_Table_{tableId}");
            if (Props != null && Props.towelPrefab != null)
            {
                GameObject model = Instantiate(Props.towelPrefab, root.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
            }
            else
            {
                // 반으로 접은 행주: 두 겹 + 가장자리 줄무늬
                Color cloth = new Color(0.62f, 0.78f, 0.9f);
                CreateVisualPrimitive(PrimitiveType.Cube, root.transform, "Cloth",
                    new Vector3(0f, 0.006f, 0f), new Vector3(0.2f, 0.012f, 0.13f), cloth);
                CreateVisualPrimitive(PrimitiveType.Cube, root.transform, "Fold",
                    new Vector3(0.005f, 0.015f, 0f), new Vector3(0.19f, 0.006f, 0.125f), cloth * 0.95f);
                CreateVisualPrimitive(PrimitiveType.Cube, root.transform, "Stripe",
                    new Vector3(0.005f, 0.0185f, 0.045f), new Vector3(0.19f, 0.001f, 0.012f), new Color(0.2f, 0.35f, 0.65f));
            }

            // 물이 놓이는 준비대 옆(주방 완성 접시 줄 쪽)에 놓습니다. 여러 테이블 행주는 조금씩 옆으로 비켜 놓습니다.
            ResolveStationPosition(true, out Vector3 stationBase, out Vector3 rowStep);
            int towelIndex = 0;
            foreach (HospitalityItem other in FindObjectsByType<HospitalityItem>(FindObjectsSortMode.None))
            {
                if (other != null && other.kind == HospitalityItem.Kind.Towel && !other.isDone) towelIndex++;
            }
            // 물 쟁반이 늘어서는 쪽(-rowStep)으로 더 바깥, 물 쟁반 두 개 자리 너머의 빈 곳입니다.
            Vector3 towelPosition = stationBase - rowStep * (TowelStationOffset + 0.35f * towelIndex);
            PlaceOnSurface(root, towelPosition);
            HospitalityItem item = SetupHospitalityItem(root, HospitalityItem.Kind.Towel, tableId);
            CreateHospitalityCard(root.transform, new Vector3(0f, 0.3f, 0f), $"{tableId}번", "행주", "집기",
                () => PickupHospitalityItem(item, null));
            return item;
        }

        /// <summary>손에 든 행주(그 테이블 것)를 돌려줍니다. 없으면 null 입니다.</summary>
        private HospitalityItem GetHeldTowel(int tableId)
        {
            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                HospitalityItem held = GetHeldHospitalityItem(slot);
                if (held != null && held.kind == HospitalityItem.Kind.Towel && held.tableId == tableId) return held;
            }
            return null;
        }

        /// <summary>
        /// 손(컨트롤러·맨손)에 든 행주가 테이블 위에서 움직인 수평 거리를 닦은 거리로 쌓습니다.
        /// 행주를 들지 않은 맨손으로는 닦이지 않습니다.
        /// </summary>
        private void UpdateTableWiping()
        {
            if (wipeProgress.Count == 0)
            {
                lastWipeHandPositions.Clear();
                return;
            }

            List<int> wipingTables = new List<int>(wipeProgress.Keys);
            UpdateMouseWiping(wipingTables);
            UpdateBarePalmWiping(wipingTables);

            foreach (int tableId in wipingTables)
            {
                HospitalityItem towel = GetHeldTowel(tableId);
                if (towel == null) continue;
                // 맨손으로 든 행주는 손바닥 움직임(UpdateBarePalmWiping)으로 세므로 여기서 또 세지 않습니다.
                if (IsHeldByTrackedHand(towel)) continue;

                Transform key = towel.transform;
                Vector3 current = GetRendererBounds(towel.gameObject).center;
                bool hadLast = lastWipeHandPositions.TryGetValue(key, out Vector3 last);
                lastWipeHandPositions[key] = current;
                if (!hadLast) continue;

                Vector2 move = new Vector2(current.x - last.x, current.z - last.z);
                float distance = move.magnitude;
                // 순간 이동(추적 끊김)은 빼고 셉니다.
                if (distance <= 0.0005f || distance > 0.25f) continue;

                if (IsHandOverTableTop(tableId, current))
                {
                    wipeProgress[tableId] += distance;
                }
            }
        }

        // 맨손을 테이블에 대고만 있어도 이 시간(초)이면 다 닦입니다.
        private const float BarePalmWipeSeconds = 3f;

        // 맨손 닦기: 손마다 직전 프레임 손바닥 위치
        private readonly Vector3[] lastPalmWipe = new Vector3[2];
        private readonly bool[] hasLastPalmWipe = new bool[2];

        private bool IsHeldByTrackedHand(HospitalityItem item)
        {
            if (item == null) return false;
            if (rightHandFood.foodObj == item.gameObject && HandTrackingBridge.TryGet(false, out _, out _)) return true;
            if (leftHandFood.foodObj == item.gameObject && HandTrackingBridge.TryGet(true, out _, out _)) return true;
            return false;
        }

        /// <summary>
        /// 맨손 닦기(2026-12-01): 손바닥을 펴고(주먹·핀치 아님) 닦을 테이블 위에서 밀면 손이 움직인 거리만큼 닦입니다.
        /// 판정은 넉넉하게: 상판 가장자리 밖 15cm, 상판 위 20cm ~ 아래 30cm(손이 상판을 뚫고 내려가도) 안이면 셉니다.
        /// 그 테이블 행주를 아직 안 들었고 그 손이 비어 있으면 행주를 그 손바닥 밑으로 가져옵니다(행주 없이도 닦기는 셉니다).
        /// </summary>
        private void UpdateBarePalmWiping(List<int> wipingTables)
        {
            for (int hand = 0; hand < 2; hand++)
            {
                bool isLeft = hand == 0;
                // 손 모양(펼침·주먹·핀치)과 상관없이, 맨손이 테이블에 닿아 있기만 하면 닦습니다.
                if (!HandTrackingBridge.TryGet(isLeft, out _, out _))
                {
                    hasLastPalmWipe[hand] = false;
                    continue;
                }

                Transform handAnchor = FindHandAnchor(isLeft);
                Vector3 palm;
                if (TryGetPinchPoint(isLeft, out Vector3 pinchPoint, out Vector3 wristPoint))
                    palm = Vector3.Lerp(wristPoint, pinchPoint, 0.45f);
                else if (handAnchor != null)
                    palm = handAnchor.position;
                else
                {
                    hasLastPalmWipe[hand] = false;
                    continue;
                }

                int wipeTable = -1;
                foreach (int tableId in wipingTables)
                {
                    Vector3 top = GetTableCenterTop(tableId);
                    float surface = GetTableTopSurfaceY(tableId, top.y);
                    Vector2 flat = new Vector2(palm.x - top.x, palm.z - top.z);
                    float height = palm.y - surface;
                    if (flat.magnitude <= GetTableTopRadius(tableId) + 0.15f && height <= 0.2f && height >= -0.3f)
                    {
                        wipeTable = tableId;
                        break;
                    }
                }

                if (wipeTable < 0)
                {
                    hasLastPalmWipe[hand] = false;
                    continue;
                }

                // 행주를 안 들었으면 이 손바닥 밑으로 가져옵니다.
                HeldFoodSlot slot = isLeft ? leftHandFood : rightHandFood;
                if (!slot.isHolding && GetHeldTowel(wipeTable) == null)
                {
                    foreach (HospitalityItem towel in FindObjectsByType<HospitalityItem>(FindObjectsSortMode.None))
                    {
                        if (towel == null || towel.kind != HospitalityItem.Kind.Towel || towel.tableId != wipeTable ||
                            towel.isHeld || towel.isDone) continue;
                        PickupHospitalityItem(towel, handAnchor);
                        break;
                    }
                }

                // 터치하고 있는 동안 계속 닦입니다(가만히 대고 있어도 BarePalmWipeSeconds 면 끝). 문지르면 그만큼 더 빨리 끝납니다.
                wipeProgress[wipeTable] += tableWipeDistance / BarePalmWipeSeconds * Time.deltaTime;
                if (hasLastPalmWipe[hand])
                {
                    Vector2 move = new Vector2(palm.x - lastPalmWipe[hand].x, palm.z - lastPalmWipe[hand].z);
                    float distance = move.magnitude;
                    // 아주 작은 떨림과 순간 이동(추적 끊김)은 빼고 셉니다.
                    if (distance > 0.0003f && distance < 0.3f) wipeProgress[wipeTable] += distance;
                }
                lastPalmWipe[hand] = palm;
                hasLastPalmWipe[hand] = true;
            }
        }

        // 마우스 닦기: 직전 프레임에 커서가 닿았던 테이블 위 지점
        private bool hasLastMouseWipePoint;
        private Vector3 lastMouseWipePoint;
        private int lastMouseWipeTable = -1;

        /// <summary>
        /// PC 테스트: 마우스 왼쪽 버튼을 누른 채 닦을 테이블 위를 문지르면(끌면) 커서가 지나간 거리만큼 닦입니다.
        /// </summary>
        private void UpdateMouseWiping(List<int> wipingTables)
        {
            bool held = false;
#if ENABLE_INPUT_SYSTEM
            held = UnityEngine.InputSystem.Mouse.current != null &&
                   UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            held = Input.GetMouseButton(0);
#endif
            if (!held || Camera.main == null)
            {
                hasLastMouseWipePoint = false;
                return;
            }

            Ray ray = GetMouseScreenRay();
            int hitTable = -1;
            Vector3 hitPoint = Vector3.zero;
            foreach (int tableId in wipingTables)
            {
                // 그 테이블 행주를 들고 있을 때만 닦입니다.
                if (GetHeldTowel(tableId) == null) continue;

                // 테이블 윗면 높이의 평면과 커서 레이가 만나는 점이 테이블 위인지 봅니다(충돌체 모양과 상관없이).
                Vector3 top = GetTableCenterTop(tableId);
                Plane plane = new Plane(Vector3.up, top);
                if (!plane.Raycast(ray, out float distance) || distance > 10f) continue;
                Vector3 point = ray.GetPoint(distance);
                Vector2 flat = new Vector2(point.x - top.x, point.z - top.z);
                if (flat.magnitude > GetTableTopRadius(tableId)) continue;

                hitTable = tableId;
                hitPoint = point;
                break;
            }

            if (hitTable < 0)
            {
                hasLastMouseWipePoint = false;
                return;
            }

            if (hasLastMouseWipePoint && lastMouseWipeTable == hitTable)
            {
                float moved = Vector3.Distance(hitPoint, lastMouseWipePoint);
                if (moved < 0.5f) wipeProgress[hitTable] += moved;
            }

            hasLastMouseWipePoint = true;
            lastMouseWipePoint = hitPoint;
            lastMouseWipeTable = hitTable;
        }

        private bool IsHandOverTableTop(int tableId, Vector3 handPosition)
        {
            Vector3 top = GetTableCenterTop(tableId);
            float radius = GetTableTopRadius(tableId);
            Vector2 flat = new Vector2(handPosition.x - top.x, handPosition.z - top.z);
            float height = handPosition.y - top.y;
            // 맨손은 상판을 그대로 뚫고 내려갈 수 있어 아래쪽 여유를 넉넉히 둡니다.
            return flat.magnitude <= radius + 0.05f && height >= -0.25f && height <= 0.3f;
        }

        // ───────────────────────── 집기 · 내려놓기 공통 ─────────────────────────

        /// <summary>응대 물건 하나를 비어 있는 손으로 집습니다. 양손이 차 있으면 안내만 띄웁니다.</summary>
        public void PickupHospitalityItem(HospitalityItem item, Transform handOrigin)
        {
            if (!HospitalityActive || item == null || item.isHeld || item.isDone || item.onTray) return;

            // 그릇 쟁반을 들고 있으면 치울 그릇은 손 대신 쟁반에 싣습니다.
            if (item.kind == HospitalityItem.Kind.DirtyDish)
            {
                HospitalityItem tray = GetHeldBusTray();
                if (tray != null)
                {
                    // 그릇 하나를 눌러도 그 테이블 그릇이 한 번에 모두 담깁니다(2026-12-01).
                    if (!LoadTableDishesOnTray(item.tableId))
                    {
                        LoadDishOnTray(tray, item);
                        ShowHospitalityHint("쟁반에 그릇을 담았어요.", 1f);
                    }
                    return;
                }
            }

            // 그릇 쟁반·물 세트(쟁반 위 물병과 컵)는 한 손에 붙이지 않고 양손으로 들어 몸 앞에 수평으로 받쳐 듭니다.
            if (item.kind == HospitalityItem.Kind.BusTray)
            {
                PickupWithBothHands(item, "쟁반을 양손으로 들었어요.\n테이블을 터치하면 그릇이 한 번에 담겨요.");
                return;
            }
            if (item.kind == HospitalityItem.Kind.WaterSet)
            {
                PickupWithBothHands(item, $"{WaterSetLabel}을 양손으로 들었어요.\n{item.tableId}번 테이블에 놓거나 카트에 실어 주세요.");
                return;
            }

            HeldFoodSlot slot = ResolveFreeHandSlot(handOrigin);
            if (slot == null)
            {
                ShowHospitalityHint("양손이 가득 찼어요.\n하나를 내려놓아 주세요.", 1.5f);
                return;
            }

            Transform card = item.transform.Find("HospitalityCard");
            if (card != null) Destroy(card.gameObject);

            slot.orderTableId = -1;
            slot.unit = null;
            slot.foodObj = item.gameObject;
            slot.isHolding = true;
            // 기존 음식 서빙 코드(OnTableTouched 의 예전 흐름, UpdateFoodServingInput)가 건드리지 않게 합니다.
            slot.isServed = true;
            item.isHeld = true;

            foreach (Rigidbody body in item.GetComponentsInChildren<Rigidbody>(true))
            {
                body.useGravity = false;
                body.isKinematic = true;
            }

            Transform holdAnchor = FindFoodHoldAnchor(slot == leftHandFood);
            if (holdAnchor != null)
            {
                item.transform.SetParent(holdAnchor, false);
                item.transform.localPosition = Vector3.zero;
                item.transform.localRotation = Quaternion.identity;
            }

            string hint = item.kind == HospitalityItem.Kind.WaterSet
                ? $"{WaterSetLabel}: {item.tableId}번 테이블에 가져다 놓으세요."
                : item.kind == HospitalityItem.Kind.DirtyDish
                    ? "퇴식구에 내려놓으세요."
                    : item.kind == HospitalityItem.Kind.Towel
                        ? "행주로 테이블 위를 문질러 닦아 주세요."
                        : item.kind == HospitalityItem.Kind.BusTray
                            ? "쟁반을 들고 테이블을 터치하면 그릇이 한 번에 담겨요."
                            : null;
            if (hint != null) ShowHospitalityHint(hint, 1.5f);
        }

        /// <summary>양손으로 들고 있는 물건(그릇 쟁반·물 세트)입니다. 두 손 슬롯이 같은 물건을 가리킵니다.</summary>
        private HospitalityItem GetHeldTwoHandItem()
        {
            if (rightHandFood.foodObj == null || rightHandFood.foodObj != leftHandFood.foodObj) return null;
            return GetHeldHospitalityItem(rightHandFood);
        }

        /// <summary>물건을 들고 있는 손 슬롯을 모두 비웁니다(양손으로 든 물건도 두 손 다).</summary>
        private void ReleaseAllSlotsFor(HospitalityItem item)
        {
            if (item == null) return;
            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                if (slot.foodObj == item.gameObject) ReleaseHospitalitySlot(slot);
            }
        }

        /// <summary>쟁반 같은 물건을 양손으로 듭니다. 두 손이 모두 비어 있어야 합니다.</summary>
        private void PickupWithBothHands(HospitalityItem item, string hint)
        {
            if (rightHandFood.isHolding || leftHandFood.isHolding)
            {
                ShowHospitalityHint("양손으로 들어야 해요.\n손에 든 것을 먼저 내려놓아 주세요.", 1.5f);
                return;
            }

            Transform card = item.transform.Find("HospitalityCard");
            if (card != null) Destroy(card.gameObject);

            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                slot.orderTableId = -1;
                slot.unit = null;
                slot.foodObj = item.gameObject;
                slot.isHolding = true;
                slot.isServed = true;
            }
            item.isHeld = true;

            foreach (Rigidbody body in item.GetComponentsInChildren<Rigidbody>(true))
            {
                body.useGravity = false;
                body.isKinematic = true;
            }

            // 한 손 앵커에 붙이지 않고, 매 프레임 두 손 사이(또는 몸 앞)에 수평으로 맞춥니다.
            item.transform.SetParent(null, true);
            UpdateTwoHandTrayPose(item);

            ShowHospitalityHint(hint, 1.5f);
        }

        /// <summary>
        /// 양손으로 든 쟁반 위치: 두 컨트롤러(손)가 추적되면 그 가운데에, 아니면(PC) 카메라 앞 허리 높이에 둡니다.
        /// 쟁반은 항상 수평을 유지하고, 두 손을 잇는 방향에 맞춰 돌아갑니다.
        /// </summary>
        private void UpdateTwoHandTrayPose(HospitalityItem tray)
        {
            if (tray == null) return;

            Camera cam = Camera.main;
            Vector3 headPos = cam != null ? cam.transform.position : transform.position;
            Vector3 viewForward = cam != null ? cam.transform.forward : transform.forward;
            viewForward.y = 0f;
            if (viewForward.sqrMagnitude < 0.0001f) viewForward = Vector3.forward;
            viewForward.Normalize();

            GameObject leftController = GameObject.Find("LeftControllerAnchor");
            GameObject rightController = GameObject.Find("RightControllerAnchor");

            Vector3 position;
            Vector3 forward = viewForward;
            bool useHands = false;
            // 두 손 높이 차이만큼 좌우로 기웁니다(한쪽 손을 내리면 그쪽으로 기울어짐).
            float roll = 0f;
            if (leftController != null && rightController != null)
            {
                Vector3 l = leftController.transform.position;
                Vector3 r = rightController.transform.position;
                Vector3 mid = (l + r) * 0.5f;
                float span = Vector3.Distance(l, r);
                // 추적이 안 되면 두 앵커가 한 점에 겹치거나 머리에서 멀리 떨어져 있습니다.
                useHands = span > 0.12f && span < 1f && Vector3.Distance(mid, headPos) < 1.2f && mid.y < headPos.y;
                if (useHands)
                {
                    Vector3 across = r - l;
                    across.y = 0f;
                    if (across.sqrMagnitude > 0.0001f)
                    {
                        Vector3 handsForward = Vector3.Cross(across.normalized, Vector3.up);
                        if (Vector3.Dot(handsForward, viewForward) < 0f) handsForward = -handsForward;
                        forward = handsForward;
                    }
                    // 손바닥 위에 얹히도록 손 가운데보다 살짝 앞·위에 둡니다.
                    position = mid + forward * 0.08f + Vector3.up * 0.02f;
                    float flatSpan = new Vector2(r.x - l.x, r.z - l.z).magnitude;
                    roll = Mathf.Atan2(r.y - l.y, Mathf.Max(0.01f, flatSpan)) * Mathf.Rad2Deg;
                }
                else
                {
                    position = Vector3.zero;
                }
            }
            else
            {
                position = Vector3.zero;
            }

            if (!useHands)
            {
                position = headPos + viewForward * 0.45f + Vector3.down * 0.5f;
            }

            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            // 물 세트·그릇 쟁반은 앞뒤로 긴 쟁반이라, 들 때는 90도 돌려 좌우로 길게(가로로) 듭니다.
            if (tray.kind == HospitalityItem.Kind.WaterSet || tray.kind == HospitalityItem.Kind.BusTray)
                rotation *= Quaternion.Euler(0f, 90f, 0f);
            tray.transform.SetPositionAndRotation(position, rotation);

            // 물 세트를 너무 기울이면(두 손 높이 차이) 쏟아집니다.
            if (tray.kind != HospitalityItem.Kind.WaterSet) return;
            twoHandTiltTime = Mathf.Abs(roll) > TwoHandSpillAngle ? twoHandTiltTime + Time.deltaTime : 0f;
            if (twoHandTiltTime >= SpillHoldSeconds)
            {
                twoHandTiltTime = 0f;
                SpillHeldWaterSet(tray);
            }
        }

        // 양손으로 든 물 세트가 이 각도(도) 넘게 좌우로 기운 채 SpillHoldSeconds 가 지나면 쏟아집니다.
        private const float TwoHandSpillAngle = 30f;
        private float twoHandTiltTime;

        /// <summary>
        /// 들고 가던 물 세트를 쏟았습니다. 감점하고, 같은 테이블 물 세트를 준비대에 새로 놓습니다(2026-12-01).
        /// </summary>
        private void SpillHeldWaterSet(HospitalityItem water)
        {
            int tableId = water.tableId;
            int cups = 0;
            foreach (Transform child in water.transform)
            {
                if (child.name == "WaterCup") cups++;
            }

            ReleaseAllSlotsFor(water);
            water.isDone = true;
            if (waitingWaterSets.TryGetValue(tableId, out HospitalityItem waiting) && waiting == water)
                waitingWaterSets.Remove(tableId);
            Destroy(water.gameObject);

            hospitalitySpillCount++;
            ServiceEvaluator.AddPenalty("Spill", 5, $"{tableId}번 테이블 물을 쏟았습니다.");
            XRControllerInputBootstrap.SendHaptic(true, 0.8f, 0.2f);
            XRControllerInputBootstrap.SendHaptic(false, 0.8f, 0.2f);
            ShowHospitalityHint($"{WaterSetLabel}을 쏟았어요!\n준비대에서 {tableId}번 테이블 물을 다시 가져가세요.", 2.5f);

            // 손님이 아직 앉아 있고 물을 못 받았으면 새 세트를 놓습니다.
            if (restaurantTables.TryGetValue(tableId, out RestaurantTable table) && table != null && table.IsOccupied &&
                !waterServedTables.Contains(tableId))
            {
                waitingWaterSets[tableId] = SpawnWaterSetAtStation(tableId, Mathf.Max(1, cups));
            }
        }

        /// <summary>손에 든 응대 물건을 해당 테이블에 내려놓습니다. 처리했으면 true 입니다.</summary>
        private bool TryDeliverHospitalityToTable(HeldFoodSlot slot, int tableId)
        {
            HospitalityItem item = GetHeldHospitalityItem(slot);
            if (item == null) return false;

            if (item.kind == HospitalityItem.Kind.DirtyDish || item.kind == HospitalityItem.Kind.Towel ||
                item.kind == HospitalityItem.Kind.BusTray) return false;

            if (item.kind == HospitalityItem.Kind.PaymentCard && item.returnAtPodium) return false;

            if (item.tableId != tableId)
            {
                string what = item.kind == HospitalityItem.Kind.WaterSet ? WaterSetLabel : "카드";
                ShowHospitalityHint($"잘못된 테이블이에요.\n{what}은 {item.tableId}번 테이블이에요.", 1.5f);
                return true;
            }

            if (item.kind == HospitalityItem.Kind.WaterSet)
            {
                // 양손으로 들고 있었으므로 두 손을 모두 비웁니다.
                ReleaseAllSlotsFor(item);
                PlaceWaterSetOnTable(item, tableId);
                item.isDone = true;
                Destroy(item.gameObject);
                return true;
            }

            if (item.kind == HospitalityItem.Kind.PaymentCard)
            {
                // 계산대에서 받은 카드는 계산대(손님)에게 돌려 드려야 합니다.
                if (item.returnAtPodium) return false;
                if (!item.isPaid) return true; // 결제 처리 중에는 계속 들고 있습니다.
                ReleaseHospitalitySlot(slot);
                item.isDone = true;
                Destroy(item.gameObject);
                return true;
            }

            return false;
        }

        /// <summary>양손에 든 치울 그릇을 모두 퇴식구에 내려놓습니다. 내려놓은 개수를 돌려줍니다.</summary>
        private int ReturnAllHeldDirtyDishes()
        {
            // 쟁반에 실린 그릇부터 한 번에 내려놓고, 손에 직접 든 그릇도 내려놓습니다.
            int returned = ReturnTrayDishes();
            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                if (ReturnDirtyDish(slot, returned)) returned++;
            }

            if (returned > 0)
            {
                ShowHospitalityHint(returned > 1
                    ? $"그릇 {returned}개를 퇴식구에 올려놓았어요."
                    : "그릇을 퇴식구에 올려놓았어요.", 1f);
            }
            return returned;
        }

        private bool ReturnDirtyDish(HeldFoodSlot slot, int placeIndex)
        {
            HospitalityItem item = GetHeldHospitalityItem(slot);
            if (item == null || item.kind != HospitalityItem.Kind.DirtyDish) return false;

            ReleaseHospitalitySlot(slot);
            item.isDone = true;
            item.transform.SetParent(null, true);
            foreach (Collider dishCollider in item.GetComponentsInChildren<Collider>(true)) dishCollider.enabled = false;
            StartCoroutine(ShowReturnedDishThenRemove(item.gameObject, placeIndex));
            return true;
        }

        private HospitalityItem GetHeldHospitalityItem(HeldFoodSlot slot)
        {
            if (slot == null || !slot.isHolding || slot.foodObj == null) return null;
            HospitalityItem item = slot.foodObj.GetComponent<HospitalityItem>();
            return item != null && item.isHeld ? item : null;
        }

        private void ReleaseHospitalitySlot(HeldFoodSlot slot)
        {
            HospitalityItem item = GetHeldHospitalityItem(slot);
            if (item != null) item.isHeld = false;

            slot.orderTableId = -1;
            slot.unit = null;
            slot.foodObj = null;
            slot.isHolding = false;
            slot.isServed = false;
        }

        /// <summary>물건을 없앱니다. 손에 들려 있었으면 손도 비웁니다.</summary>
        private void RemoveHospitalityItem(HospitalityItem item)
        {
            if (item == null) return;

            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                if (slot.foodObj == item.gameObject) ReleaseHospitalitySlot(slot);
            }

            item.isDone = true;
            Destroy(item.gameObject);
        }

        /// <summary>테이블에 남은 응대 물건을 모두 정리합니다. 손님이 화나서 나간 경우 등에서 부릅니다.</summary>
        private void CleanupHospitalityForTable(int tableId)
        {
            if (tableSetItems.TryGetValue(tableId, out List<GameObject> items))
            {
                foreach (GameObject setItem in items)
                {
                    if (setItem == null) continue;
                    HospitalityItem held = setItem.GetComponent<HospitalityItem>();
                    if (held != null) RemoveHospitalityItem(held);
                    else Destroy(setItem);
                }
                tableSetItems.Remove(tableId);
            }

            if (waitingWaterSets.TryGetValue(tableId, out HospitalityItem water))
            {
                RemoveHospitalityItem(water);
                waitingWaterSets.Remove(tableId);
            }

            if (dirtyDishes.TryGetValue(tableId, out List<HospitalityItem> dishes))
            {
                foreach (HospitalityItem dish in dishes) RemoveHospitalityItem(dish);
                dirtyDishes.Remove(tableId);
            }

            waterServedTables.Remove(tableId);
            wipeProgress.Remove(tableId);
        }

        /// <summary>
        /// OnTableTouched 맨 앞에서 부릅니다. 응대 물건을 내려놓았거나 닦기로 셌으면 true 를 돌려서
        /// 기존 음식 서빙 처리를 건너뜁니다.
        /// </summary>
        private bool HandleHospitalityTableTouch(int tableId)
        {
            if (!HospitalityActive) return false;

            bool handled = false;
            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                if (TryDeliverHospitalityToTable(slot, tableId)) handled = true;
            }

            // 그릇 쟁반을 들고 테이블을 터치하면 그 테이블 그릇이 한 번에 실립니다.
            if (LoadTableDishesOnTray(tableId)) handled = true;

            if (wipeProgress.ContainsKey(tableId) && GetHeldTowel(tableId) != null)
            {
                wipeProgress[tableId] += WipeTouchProgress;
                handled = true;
            }

            return handled;
        }

        /// <summary>매 프레임: 레이 집기, 손에 든 물건의 테이블·퇴식구 닿음 확인, 닦기 거리 계산.</summary>
        private void UpdateHospitality()
        {
            if (!HospitalityActive) return;

            UpdateHospitalityRayInput();

            HospitalityItem twoHandItem = GetHeldTwoHandItem();
            if (twoHandItem != null) UpdateTwoHandTrayPose(twoHandItem);
            UpdateHandDishReturnTouch();

            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                HospitalityItem item = GetHeldHospitalityItem(slot);
                if (item == null) continue;
                // 양손 쟁반은 두 손 슬롯이 같은 물건이라 한 번만 처리합니다.
                if (slot == leftHandFood && rightHandFood.foodObj == slot.foodObj) continue;

                if (item.kind == HospitalityItem.Kind.DirtyDish)
                {
                    // 한 손이 퇴식구에 닿으면 양손에 든 그릇을 모두 내려놓습니다.
                    if (IsNearDishReturn(item.gameObject)) ReturnAllHeldDirtyDishes();
                }
                else if (item.kind == HospitalityItem.Kind.BusTray)
                {
                    // 쟁반이 퇴식구에 닿으면 실린 그릇을 한 번에 내려놓고, 테이블에 닿으면 그 테이블 그릇을 싣습니다.
                    if (IsNearDishReturn(item.gameObject))
                    {
                        ReturnAllHeldDirtyDishes();
                    }
                    else
                    {
                        foreach (int dirtyTableId in new List<int>(dirtyDishes.Keys))
                        {
                            if (IsHeldItemTouchingTable(item.gameObject, dirtyTableId))
                                LoadTableDishesOnTray(dirtyTableId);
                        }
                    }
                }
                else if (item.kind == HospitalityItem.Kind.PaymentCard && item.returnAtPodium)
                {
                    if (item.isPaid && IsNearCheckoutReturn(item.gameObject, item.tableId))
                        TryReturnPaymentCardAtPodium(slot);
                }
                else if (IsHeldItemTouchingTable(item.gameObject, item.tableId))
                {
                    TryDeliverHospitalityToTable(slot, item.tableId);
                }
            }

            UpdateNearHandGrab();
            UpdateTableWiping();
        }

        /// <summary>
        /// 마우스 커서가 가리키는 곳으로 가는 레이입니다. 커서가 잠겨 있거나 마우스가 없으면 화면 가운데입니다.
        /// </summary>
        private static Ray GetMouseScreenRay()
        {
            Camera camera = Camera.main;
            Vector3 screenPoint = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            if (Cursor.lockState != CursorLockMode.Locked)
            {
#if ENABLE_INPUT_SYSTEM
                if (UnityEngine.InputSystem.Mouse.current != null)
                    screenPoint = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
                screenPoint = Input.mousePosition;
#endif
            }
            return camera != null ? camera.ScreenPointToRay(screenPoint) : new Ray(Vector3.zero, Vector3.forward);
        }

        /// <summary>
        /// 고르기 입력(컨트롤러 트리거·맨손 핀치 레이, 마우스 왼쪽 클릭)을 처리합니다.
        /// 레이에 걸린 것 중 집을 물건·안내 카드를 테이블보다 먼저 봅니다. 테이블의 터치 판정 상자가
        /// 접시를 감싸고 있어서, 예전에는 테이블이 먼저 걸려 접시를 클릭할 수 없었습니다.
        /// </summary>
        private void UpdateHospitalityRayInput()
        {
            if (Camera.main == null) return;

            if (!XRControllerInputBootstrap.TryGetTriggerRayThisFrame(out Ray ray))
            {
                bool clicked = false;
#if ENABLE_LEGACY_INPUT_MANAGER
                clicked |= Input.GetMouseButtonDown(0);
#endif
#if ENABLE_INPUT_SYSTEM
                clicked |= UnityEngine.InputSystem.Mouse.current != null &&
                           UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
#endif
                if (!clicked) return;
                ray = GetMouseScreenRay();
            }

            RaycastHit[] hits = Physics.RaycastAll(ray, 10f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
            Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));

            // 1순위: 안내 카드, 집을 물건
            foreach (RaycastHit hit in hits)
            {
                if (IsHeldObject(hit.transform)) continue;

                HospitalityActionTarget action = hit.collider.GetComponentInParent<HospitalityActionTarget>();
                if (action != null)
                {
                    action.Activate();
                    return;
                }

                HospitalityItem item = hit.collider.GetComponentInParent<HospitalityItem>();
                if (item != null && !item.isHeld && !item.isDone && !item.onTray)
                {
                    PickupHospitalityItem(item, null);
                    return;
                }
            }

            // 2순위: 퇴식구, 계산대·손님(카드 돌려드리기), 테이블(내려놓기·닦기)
            foreach (RaycastHit hit in hits)
            {
                if (IsHeldObject(hit.transform)) continue;

                if (IsDishReturnHit(hit.transform))
                {
                    if (ReturnAllHeldDirtyDishes() > 0) return;
                }

                bool hitPodium = checkoutPodium != null && hit.transform.IsChildOf(checkoutPodium);
                bool hitGuest = hit.collider.GetComponentInParent<TestGuest>() != null;
                if (hitPodium || hitGuest)
                {
                    bool returned = false;
                    foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
                    {
                        HospitalityItem held = GetHeldHospitalityItem(slot);
                        if (held != null && held.kind == HospitalityItem.Kind.PaymentCard && held.returnAtPodium)
                        {
                            if (held.isPaid) TryReturnPaymentCardAtPodium(slot);
                            returned = true;
                        }
                    }
                    if (returned) return;
                    if (hitPodium) continue;
                }

                foreach (KeyValuePair<int, GameObject> pair in tables)
                {
                    if (pair.Value == null) continue;
                    if (hit.transform == pair.Value.transform || hit.transform.IsChildOf(pair.Value.transform))
                    {
                        HandleHospitalityTableTouch(pair.Key);
                        return;
                    }
                }
            }
        }

        // 맨손 핀치·컨트롤러 그립을 눌렀던 상태(눌린 순간만 집기)
        private readonly bool[] nearGrabWasPressed = new bool[2];
        private const float NearGrabReach = 0.15f;

        /// <summary>
        /// 손을 물건 가까이 가져가 맨손으로 검지·엄지를 맞대거나(핀치) 컨트롤러 그립·트리거를 누르면 그 손으로 집습니다.
        /// 멀리 있는 물건은 레이(핀치 레이·트리거 레이)로 집습니다.
        /// </summary>
        private void UpdateNearHandGrab()
        {
            for (int hand = 0; hand < 2; hand++)
            {
                bool isLeft = hand == 0;
                bool pressed = XRControllerInputBootstrap.IsGripPressed(isLeft);
                if (HandTrackingBridge.TryGet(isLeft, out _, out float pinch))
                {
                    pressed |= pinch >= 0.8f;
                }
                else
                {
                    UnityEngine.XR.InputDevice device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(
                        isLeft ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);
                    if (device.isValid &&
                        device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool trigger))
                    {
                        pressed |= trigger;
                    }
                }

                bool justPressed = pressed && !nearGrabWasPressed[hand];
                nearGrabWasPressed[hand] = pressed;
                if (!justPressed) continue;

                Transform handAnchor = FindHandAnchor(isLeft);
                if (handAnchor == null) continue;

                HospitalityItem nearest = FindNearestGrabbableItem(handAnchor.position);
                if (nearest != null) PickupHospitalityItem(nearest, handAnchor);
            }
        }

        private Transform FindHandAnchor(bool isLeft)
        {
            // 맨손 추적 중이면 손 앵커, 아니면 컨트롤러 앵커
            string handName = isLeft ? "LeftHandAnchor" : "RightHandAnchor";
            string controllerName = isLeft ? "LeftControllerAnchor" : "RightControllerAnchor";
            bool handTracked = HandTrackingBridge.TryGet(isLeft, out _, out _);
            GameObject anchor = GameObject.Find(handTracked ? handName : controllerName);
            if (anchor == null) anchor = GameObject.Find(handTracked ? controllerName : handName);
            return anchor != null ? anchor.transform : null;
        }

        private HospitalityItem FindNearestGrabbableItem(Vector3 handPosition)
        {
            HospitalityItem best = null;
            float bestDistance = NearGrabReach;
            foreach (HospitalityItem item in FindObjectsByType<HospitalityItem>(FindObjectsSortMode.None))
            {
                if (item == null || item.isHeld || item.isDone || item.onTray) continue;
                Bounds bounds = GetRendererBounds(item.gameObject);
                float distance = Vector3.Distance(bounds.ClosestPoint(handPosition), handPosition);
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = item;
                }
            }
            return best;
        }

        private bool IsHeldObject(Transform target)
        {
            return (rightHandFood.foodObj != null && target.IsChildOf(rightHandFood.foodObj.transform)) ||
                   (leftHandFood.foodObj != null && target.IsChildOf(leftHandFood.foodObj.transform));
        }

        private bool IsHeldItemTouchingTable(GameObject held, int tableId)
        {
            if (held == null || !tables.TryGetValue(tableId, out GameObject table) || table == null) return false;

            Bounds bounds = GetRendererBounds(held);
            Collider[] overlaps = Physics.OverlapBox(bounds.center, bounds.extents + Vector3.one * 0.06f,
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            foreach (Collider overlap in overlaps)
            {
                if (overlap == null || overlap.transform.IsChildOf(held.transform)) continue;
                if (overlap.transform == table.transform || overlap.transform.IsChildOf(table.transform)) return true;
            }

            // 충돌체가 없는 테이블도 있어서, 테이블 윗면 바로 위까지 내려오면 놓은 것으로 봅니다.
            Vector3 top = GetTableCenterTop(tableId);
            Vector2 flat = new Vector2(bounds.center.x - top.x, bounds.center.z - top.z);
            return flat.magnitude <= GetTableTopRadius(tableId) &&
                   bounds.min.y - top.y <= 0.08f && bounds.min.y - top.y >= -0.15f;
        }

        // ───────────────────────── 위치 계산 ─────────────────────────

        /// <summary>테이블 접시 자리들의 가운데(윗면 높이)입니다. 접시 자리가 없으면 테이블 렌더러 기준입니다.</summary>
        private Vector3 GetTableCenterTop(int tableId)
        {
            if (restaurantTables.TryGetValue(tableId, out RestaurantTable table) && table != null)
            {
                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int i = 0; i < 12; i++)
                {
                    Transform point = table.GetFoodPoint(i);
                    if (point == null) break;
                    sum += point.position;
                    count++;
                }

                if (count > 0) return sum / count;
            }

            if (tables.TryGetValue(tableId, out GameObject tableObject) && tableObject != null)
            {
                Vector3 position = tableObject.transform.position;
                position.y = GetTableSurfaceTop(tableObject);
                return position;
            }

            return transform.position;
        }

        /// <summary>
        /// 테이블 상판 윗면의 실제 높이입니다. 의자·UI·손에 든 물건을 빼고, 위에서 봤을 때 가장 넓은 메시(상판)의 윗면을 씁니다.
        /// 찾지 못하면 fallback 을 돌려줍니다.
        /// </summary>
        private float GetTableTopSurfaceY(int tableId, float fallback)
        {
            if (!restaurantTables.TryGetValue(tableId, out RestaurantTable table) || table == null) return fallback;

            float bestArea = 0f;
            float top = fallback;
            foreach (Renderer renderer in table.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer.GetComponentInParent<Canvas>() != null ||
                    IsUnderChair(renderer.transform, table.transform) ||
                    IsHeldFoodRenderer(renderer)) continue;

                Bounds bounds = renderer.bounds;
                // 테이블 위에 놓인 접시·컵처럼 작은 것은 빼고, 상판 높이 근처(±0.25m)만 봅니다.
                if (Mathf.Abs(bounds.max.y - fallback) > 0.25f) continue;
                float area = bounds.size.x * bounds.size.z;
                if (area > bestArea)
                {
                    bestArea = area;
                    top = bounds.max.y;
                }
            }
            return top;
        }

        /// <summary>테이블 윗면 반경(접시 자리 퍼진 정도 + 여유)입니다.</summary>
        private float GetTableTopRadius(int tableId)
        {
            float radius = 0.45f;
            if (restaurantTables.TryGetValue(tableId, out RestaurantTable table) && table != null)
            {
                Vector3 center = GetTableCenterTop(tableId);
                for (int i = 0; i < 12; i++)
                {
                    Transform point = table.GetFoodPoint(i);
                    if (point == null) break;
                    Vector2 flat = new Vector2(point.position.x - center.x, point.position.z - center.z);
                    radius = Mathf.Max(radius, flat.magnitude + 0.3f);
                }
            }
            return radius;
        }

        /// <summary>
        /// 물·기본찬 준비대(waterStation = true) 또는 퇴식구 위치를 찾습니다.
        /// 직접 지정한 Transform → 이름으로 찾은 오브젝트 → 주방 완성 접시 줄의 양 끝 순서로 씁니다.
        /// rowStep 은 여러 개를 옆으로 늘어놓을 때 쓰는 방향(접시 줄 방향)입니다.
        /// </summary>
        private void ResolveStationPosition(bool waterStation, out Vector3 position, out Vector3 rowStep)
        {
            rowStep = Vector3.right * 0.45f;

            Transform assigned = waterStation ? waterStationPoint : dishReturnPoint;
            if (assigned == null)
            {
                GameObject named = GameObject.Find(waterStation ? "WaterStationPoint" : "DishReturnPoint");
                if (named != null) assigned = named.transform;
            }

            EnsureKitchenReadyPlateSlots();
            if (kitchenReadyPlateSlots.Count >= 2)
            {
                Vector3 first = kitchenReadyPlateSlots[0].position;
                Vector3 second = kitchenReadyPlateSlots[1].position;
                Vector3 last = kitchenReadyPlateSlots[kitchenReadyPlateSlots.Count - 1].position;
                rowStep = second - first;
                rowStep.y = 0f;

                if (assigned == null)
                {
                    // 물은 줄 앞쪽 끝 바깥, 퇴식구는 줄 뒤쪽 끝 바깥에 둡니다.
                    position = waterStation ? first - rowStep * 1.3f : last + rowStep * 1.3f;
                    return;
                }
            }

            if (assigned != null)
            {
                position = assigned.position;
                return;
            }

            if (foodSpawnPoint != null)
            {
                position = foodSpawnPoint.position + (waterStation ? -rowStep : rowStep) * 2f;
                return;
            }

            position = transform.position + Vector3.up;
            Debug.LogWarning("[Hospitality] 준비대/퇴식구 위치를 찾지 못했습니다. " +
                             "SimulationRunner 의 waterStationPoint / dishReturnPoint 를 지정해 주세요.");
        }

        /// <summary>켜져 있는 렌더러만으로 잰 영역입니다. 없으면 GetRendererBounds 와 같습니다.</summary>
        private Bounds GetVisibleRendererBounds(GameObject target)
        {
            bool found = false;
            Bounds bounds = new Bounds(target.transform.position, Vector3.zero);
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(false))
            {
                if (!renderer.enabled) continue;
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
            return found ? bounds : GetRendererBounds(target);
        }

        /// <summary>물건 바닥이 지정 위치 높이에 닿도록 놓습니다.</summary>
        private void PlaceOnSurface(GameObject target, Vector3 surfacePosition)
        {
            target.transform.position = surfacePosition;
            // 꺼 둔 자식(빈 컵의 'Water' 등)은 bounds 가 엉뚱한 자리로 잡혀 물건이 떠 보일 수 있어 보이는 것만 셉니다.
            Bounds bounds = GetVisibleRendererBounds(target);
            target.transform.position += new Vector3(
                surfacePosition.x - bounds.center.x,
                surfacePosition.y - bounds.min.y + 0.002f,
                surfacePosition.z - bounds.center.z);
        }

        // ───────────────────────── 물건 · UI 만들기 ─────────────────────────

        /// <summary>집을 수 있게 상자 충돌체, 손 잡기(XR), HospitalityItem 을 붙입니다.</summary>
        private HospitalityItem SetupHospitalityItem(GameObject target, HospitalityItem.Kind kind, int tableId)
        {
            foreach (Rigidbody body in target.GetComponentsInChildren<Rigidbody>(true))
            {
                body.useGravity = false;
                body.isKinematic = true;
            }

            // 손가락 집기 카드가 붙어 있던 음식이면 카드를 지웁니다.
            Transform oldCard = target.transform.Find("FoodPickupButton");
            if (oldCard != null) Destroy(oldCard.gameObject);

            Bounds bounds = GetRendererBounds(target);
            BoxCollider box = target.GetComponent<BoxCollider>();
            if (box == null) box = target.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = target.transform.InverseTransformPoint(bounds.center);
            Vector3 scale = target.transform.lossyScale;
            box.size = new Vector3(
                bounds.size.x / Mathf.Max(0.0001f, Mathf.Abs(scale.x)) + 0.04f,
                bounds.size.y / Mathf.Max(0.0001f, Mathf.Abs(scale.y)) + 0.04f,
                bounds.size.z / Mathf.Max(0.0001f, Mathf.Abs(scale.z)) + 0.04f);

            HospitalityItem item = target.GetComponent<HospitalityItem>();
            if (item == null) item = target.AddComponent<HospitalityItem>();
            item.runner = this;
            item.kind = kind;
            item.tableId = tableId;
            item.isHeld = false;
            item.isPaid = false;
            item.isDone = false;

            XRSimpleInteractable interactable = target.GetComponent<XRSimpleInteractable>();
            if (interactable == null)
            {
                interactable = target.AddComponent<XRSimpleInteractable>();
                interactable.selectEntered.AddListener(args =>
                    PickupHospitalityItem(item, args.interactorObject.transform));
            }

            return item;
        }

        /// <summary>
        /// 음식 집기 카드와 같은 모양의 안내 카드(번호 배지 + 제목 + 파란 버튼)를 만듭니다.
        /// 손가락 누르기·레이·마우스 모두로 누를 수 있습니다.
        /// </summary>
        private GameObject CreateHospitalityCard(Transform parent, Vector3 localPosition,
            string badge, string title, string buttonText, Action onPress)
        {
            const float Width = 220f;
            const float Height = 130f;
            const float Pad = 12f;

            HudWindow window = HudWindow.Create("HospitalityCard", new Vector2(Width, Height));
            window.SetMoveBarVisible(false);
            window.Canvas.sortingOrder = 160;

            GameObject canvasObject = window.gameObject;
            canvasObject.transform.SetParent(parent, false);
            canvasObject.transform.localPosition = localPosition;
            // 부모 크기(손님·식당 배율)와 상관없이 같은 크기로 보이게 합니다.
            float parentScale = Mathf.Max(0.0001f, parent.lossyScale.x);
            canvasObject.transform.localScale = Vector3.one * (0.002f / parentScale);
            canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform content = window.Content;
            Image surface = content.GetComponent<Image>();

            Image badgeImage = window.AddImage(content, new Rect(Pad, Pad, 70f, 28f), HudTheme.Role.InfoFill, 8);
            window.AddText(badgeImage.rectTransform, new Rect(0f, 0f, 70f, 28f), badge, 16f,
                HudTheme.Role.OnInfo, TextAlignmentOptions.Center, true);

            TextMeshProUGUI titleText = window.AddText(content, new Rect(Pad, 44f, Width - Pad * 2f, 32f), title, 20f,
                HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft, true);
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 12f;
            titleText.fontSizeMax = 20f;
            titleText.textWrappingMode = TextWrappingModes.NoWrap;
            titleText.overflowMode = TextOverflowModes.Ellipsis;

            Image strip = window.AddImage(content, new Rect(Pad, 84f, Width - Pad * 2f, 34f), HudTheme.Role.AccentFill, 12);
            window.AddText(strip.rectTransform, new Rect(0f, 0f, Width - Pad * 2f, 34f), buttonText, 18f,
                HudTheme.Role.OnAccent, TextAlignmentOptions.Center, true);

            bool pressed = false;
            Action pressOnce = () =>
            {
                // 손가락·레이·충돌체가 한 번에 같이 눌러도 한 번만 실행합니다.
                if (pressed) return;
                pressed = true;
                AudioManager.Instance.PlayButtonClick();
                onPress?.Invoke();
            };

            Button button = canvasObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => pressOnce());

            BoxCollider collider = canvasObject.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(Width, Height + 28f, 18f);

            HospitalityActionTarget target = canvasObject.AddComponent<HospitalityActionTarget>();
            target.onActivate = pressOnce;
            canvasObject.AddComponent<FoodPickupButtonBillboard>();

            WorldUiOverlay.SetLayerRecursive(canvasObject.transform, 0);
            WorldUiOverlay.Apply(canvasObject);
            IsdkCanvasInput.Attach(window.Canvas, 30f, enablePoke: true);
            return canvasObject;
        }

        private GameObject CreateHospitalityLabel(string objectName, Vector3 position, string badge, string text,
            HudTheme.Role badgeFill, HudTheme.Role badgeText)
        {
            return CreateHospitalityLabel(objectName, position, badge, text, badgeFill, badgeText, out _);
        }

        /// <summary>누를 수 없는 안내 표시(배지 + 글자)를 월드 위치에 띄웁니다.</summary>
        private GameObject CreateHospitalityLabel(string objectName, Vector3 position, string badge, string text,
            HudTheme.Role badgeFill, HudTheme.Role badgeText, out TextMeshProUGUI body)
        {
            const float Width = 240f;
            const float Height = 56f;
            const float Pad = 12f;

            HudWindow window = HudWindow.Create(objectName, new Vector2(Width, Height));
            window.SetMoveBarVisible(false);
            window.Canvas.sortingOrder = 150;

            GameObject canvasObject = window.gameObject;
            canvasObject.transform.position = position;
            canvasObject.transform.localScale = Vector3.one * 0.002f;

            Image badgeImage = window.AddImage(window.Content, new Rect(Pad, 12f, 70f, 32f), badgeFill, 8);
            window.AddText(badgeImage.rectTransform, new Rect(0f, 0f, 70f, 32f), badge, 16f,
                badgeText, TextAlignmentOptions.Center, true);

            body = window.AddText(window.Content, new Rect(Pad + 80f, 12f, Width - Pad * 2f - 80f, 32f), text, 18f,
                HudTheme.Role.Text, TextAlignmentOptions.MidlineLeft, true);
            body.enableAutoSizing = true;
            body.fontSizeMin = 11f;
            body.fontSizeMax = 18f;
            body.textWrappingMode = TextWrappingModes.NoWrap;

            foreach (Graphic graphic in canvasObject.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            canvasObject.AddComponent<FoodPickupButtonBillboard>();
            WorldUiOverlay.SetLayerRecursive(canvasObject.transform, 0);
            WorldUiOverlay.Apply(canvasObject);
            return canvasObject;
        }

        /// <summary>화면 자막으로 잠깐 안내합니다. 그 사이 다른 자막이 덮으면 그대로 둡니다.</summary>
        private void ShowHospitalityHint(string message, float seconds)
        {
            ShowSubtitle(message);
            StartCoroutine(HideTrayHintLater(message, seconds));
        }

        /// <summary>주문 대화용 말풍선을 덮어쓰지 않도록, 짧은 한 마디용 말풍선을 따로 띄웁니다.</summary>
        private IEnumerator ShowHospitalityGuestLine(Transform guestTransform, string speaker, string line, float seconds)
        {
            if (guestTransform == null) yield break;

            GuestBubbleUi bubble = BuildGuestBubble(guestTransform);
            bubble.window.name = "HospitalityGuestBubble";
            LayoutGuestBubble(bubble, speaker, line);
            FaceCameraOnce(bubble.window.transform);
            GameObject bubbleObject = bubble.window.gameObject;

            yield return new WaitForSeconds(seconds);
            if (bubbleObject != null) Destroy(bubbleObject);
        }
    }
}

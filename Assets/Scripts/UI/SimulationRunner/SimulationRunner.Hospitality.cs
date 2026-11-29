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
        private float tableWipeDistance = 1.2f;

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
        private void RefreshQueueCallCards()
        {
            // 줄을 떠난(입장·포기) 팀의 카드·창 정리
            foreach (QueuedGuestTeam stale in new List<QueuedGuestTeam>(queueCallCards.Keys))
            {
                if (!guestQueue.Contains(stale) || stale.IsEntering) RemoveQueueCallUi(stale);
            }
            foreach (QueuedGuestTeam stale in new List<QueuedGuestTeam>(queueChoiceWindows.Keys))
            {
                if (!guestQueue.Contains(stale) || stale.IsEntering) RemoveQueueCallUi(stale);
            }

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
                    ShowHospitalityHint($"자리가 났어요. 밖에서 기다리는 {teamSize}명 손님을 안내해 주세요.", 2.5f);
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
            ShowHospitalityHint($"직원: 기다려 주셔서 감사합니다! {teamSize}분이시죠? 자리 안내해 드릴게요.", 2f);

            GameObject window = CreateTableChoiceWindow(leader.transform,
                new Vector3(0f, guestSubtitleLocalHeight + 0.2f, 0f),
                teamSize, null, table =>
                {
                    if (table == null || table.IsOccupied)
                    {
                        ShowHospitalityHint("그 테이블은 이미 다른 손님이 앉았어요. 다른 자리를 골라 주세요.", 2f);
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
                        ShowHospitalityHint("문으로 다른 손님이 지나가는 중이에요. 잠시 후 다시 골라 주세요.", 2f);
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

            // 쟁반 긴 쪽(z)을 따라 2열 × 3행으로 놓습니다.
            for (int i = 0; i < guestCount; i++)
            {
                float x = (i % 2 == 0) ? -0.06f : 0.06f;
                float z = -0.13f + (i / 2) * 0.13f;
                CreateWaterCupVisual(root, new Vector3(x, cupBaseY, z));
            }

            if (includeSideDishes)
            {
                CreateSideDishVisual(root, new Vector3(0.1f, 0.02f, -0.05f), new Color(0.8f, 0.2f, 0.12f));
                CreateSideDishVisual(root, new Vector3(0.1f, 0.02f, 0.06f), new Color(0.35f, 0.6f, 0.2f));
            }
        }

        /// <summary>물컵 하나. 유리잔 모델이 있으면 그것을, 없으면 기본 원기둥을 씁니다.</summary>
        private GameObject CreateWaterCupVisual(Transform parent, Vector3 localPosition)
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
                return cup;
            }

            CreateVisualPrimitive(PrimitiveType.Cylinder, cup.transform, "Glass",
                new Vector3(0f, 0.05f, 0f), new Vector3(0.06f, 0.05f, 0.06f), new Color(0.82f, 0.92f, 1f));
            CreateVisualPrimitive(PrimitiveType.Cylinder, cup.transform, "Water",
                new Vector3(0f, 0.08f, 0f), new Vector3(0.05f, 0.003f, 0.05f), new Color(0.35f, 0.65f, 0.95f));
            return cup;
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
                CreateWaterCupVisual(cupRoot.transform, Vector3.zero);
                PlaceOnSurface(cupRoot, position);
                placed.Add(cupRoot);
            }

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

            while (card != null && !card.isDone && Time.time - startTime < checkoutTimeout)
            {
                if (card.isHeld && !paymentStarted)
                {
                    paymentStarted = true;
                    HideGuestSubtitle();
                    StartCoroutine(ProcessPayment(card));
                }
                yield return null;
            }

            HideGuestSubtitle();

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

            // 직원이 와서 계산할 때까지 기다립니다(podiumCheckoutTimeout 이 0 이면 끝까지 기다림).
            while (card != null && !card.isDone &&
                   (podiumCheckoutTimeout <= 0f || Time.time - startTime < podiumCheckoutTimeout))
            {
                if (card.isHeld && !paymentStarted)
                {
                    paymentStarted = true;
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
            if (card != null && card.isDone)
            {
                hospitalityCheckoutsDone++;
                CreateGuestSubtitleUI(leader.transform);
                ShowGuestSubtitle("손님: 감사합니다! 잘 먹었어요.");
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
            ShowHospitalityHint($"결제 완료! 카드를 {card.tableId}번 테이블 손님께 돌려드리세요.", 2.5f);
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
                dishes.Add(SetupHospitalityItem(unit.servedFoodObject, HospitalityItem.Kind.DirtyDish, tableId));
                unit.servedFoodObject = null;
            }

            if (tableSetItems.TryGetValue(tableId, out List<GameObject> setItems))
            {
                foreach (GameObject setItem in setItems)
                {
                    if (setItem != null)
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

            if (timedOut)
            {
                foreach (HospitalityItem dish in dishes) RemoveHospitalityItem(dish);
                ShowHospitalityHint($"{tableId}번 테이블이 늦게 정리됐어요.", 2f);
            }
            else
            {
                hospitalityTablesCleared++;
                ShowHospitalityHint($"{tableId}번 테이블 세팅 완료! 다음 손님을 받을 수 있어요.", 2f);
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
                bool overTop = center.x >= counter.min.x - 0.05f && center.x <= counter.max.x + 0.05f &&
                               center.z >= counter.min.z - 0.05f && center.z <= counter.max.z + 0.05f;
                float heightAboveTop = heldBounds.min.y - counter.max.y;
                return overTop && heightAboveTop <= 0.12f && heightAboveTop >= -0.2f;
            }

            Vector3 offset = heldBounds.center - resolvedDishReturnPosition;
            return new Vector2(offset.x, offset.z).magnitude <= DishReturnRadius &&
                   Mathf.Abs(offset.y) <= 0.6f;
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
            if (Props != null && Props.trayPrefab != null)
            {
                GameObject tray = Instantiate(Props.trayPrefab, root.transform);
                tray.name = "Tray";
                tray.transform.localPosition = Vector3.zero;
                tray.transform.localRotation = Quaternion.identity;
                tray.transform.localScale = Vector3.one * Mathf.Max(0.01f, Props.trayScale);
            }
            else
            {
                CreateVisualPrimitive(PrimitiveType.Cube, root.transform, "Tray",
                    new Vector3(0f, 0.01f, 0f), new Vector3(0.26f, 0.02f, 0.4f), new Color(0.45f, 0.3f, 0.18f));
            }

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

        /// <summary>치울 그릇 하나를 들고 있는 쟁반 위에 싣습니다. 쟁반 위에 2열로 작게 쌓습니다.</summary>
        private void LoadDishOnTray(HospitalityItem tray, HospitalityItem dish)
        {
            if (tray == null || dish == null || dish.isDone || dish.onTray) return;

            int loaded = 0;
            foreach (Transform child in tray.transform)
            {
                HospitalityItem onTray = child.GetComponent<HospitalityItem>();
                if (onTray != null && onTray.onTray) loaded++;
            }

            dish.onTray = true;
            foreach (Collider dishCollider in dish.GetComponentsInChildren<Collider>(true)) dishCollider.enabled = false;
            Transform oldCard = dish.transform.Find("HospitalityCard");
            if (oldCard != null) Destroy(oldCard.gameObject);

            // 쟁반에 맞게 줄이고(가장 긴 변 0.16m), 2열 × 앞뒤로 놓고 4개 넘으면 위로 쌓습니다.
            Bounds dishBounds = GetRendererBounds(dish.gameObject);
            float longest = Mathf.Max(0.01f, Mathf.Max(dishBounds.size.x, dishBounds.size.z));
            float shrink = Mathf.Min(1f, 0.16f / longest);

            dish.transform.SetParent(tray.transform, true);
            dish.transform.localScale *= shrink;
            int column = loaded % 2;
            int row = (loaded / 2) % 2;
            int layer = loaded / 4;
            Vector3 local = new Vector3(column == 0 ? -0.065f : 0.065f, 0.03f + layer * 0.06f, row == 0 ? -0.09f : 0.09f);
            Vector3 world = tray.transform.TransformPoint(local);
            Bounds shrunk = GetRendererBounds(dish.gameObject);
            dish.transform.position += new Vector3(world.x - shrunk.center.x, world.y - shrunk.min.y, world.z - shrunk.center.z);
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

            if (loaded > 0) ShowHospitalityHint($"그릇 {loaded}개를 쟁반에 담았어요. 퇴식구로 가져가세요.", 1.5f);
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

            foreach (int tableId in wipingTables)
            {
                HospitalityItem towel = GetHeldTowel(tableId);
                if (towel == null) continue;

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
            return flat.magnitude <= radius && height >= -0.05f && height <= 0.3f;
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
                    LoadDishOnTray(tray, item);
                    ShowHospitalityHint("쟁반에 그릇을 담았어요.", 1f);
                    return;
                }
            }

            HeldFoodSlot slot = ResolveFreeHandSlot(handOrigin);
            if (slot == null)
            {
                ShowHospitalityHint("양손이 가득 찼어요. 먼저 내려놓아 주세요.", 1.5f);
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
                ShowHospitalityHint($"잘못된 테이블이에요. {what}은 {item.tableId}번 테이블이에요.", 1.5f);
                return true;
            }

            if (item.kind == HospitalityItem.Kind.WaterSet)
            {
                ReleaseHospitalitySlot(slot);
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

            foreach (HeldFoodSlot slot in new[] { rightHandFood, leftHandFood })
            {
                HospitalityItem item = GetHeldHospitalityItem(slot);
                if (item == null) continue;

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

        /// <summary>물건 바닥이 지정 위치 높이에 닿도록 놓습니다.</summary>
        private void PlaceOnSurface(GameObject target, Vector3 surfacePosition)
        {
            target.transform.position = surfacePosition;
            Bounds bounds = GetRendererBounds(target);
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

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Simulation
{
    /// <summary>
    /// 바깥 스폰점에서 손님이 걸어서 입장하는 기능입니다.
    ///
    /// - 씬의 "GuestSpawnPoints" 아래 자식들이 바깥 스폰점입니다. 팀마다 하나를 무작위로 고릅니다.
    /// - "GuestEntrance_Outside" → "GuestEntrance_Inside"(문 바깥 → 문 안쪽)를 지나
    ///   기존 대기 위치(GuestSpawnPoint 주변)까지 걸어옵니다.
    /// - 바깥 스폰점이나 입구 지점이 없으면 기존처럼 대기 위치에 바로 생성됩니다.
    /// </summary>
    public partial class SimulationRunner
    {
        [Header("바깥 스폰 → 걸어서 입장")]
        [Tooltip("손님 팀 전원이 대기 위치에 도착할 때까지 기다리는 최대 시간(초)")]
        [SerializeField] private float outdoorArrivalTimeout = 60f;

        [Tooltip("같은 팀 손님끼리 스폰점에서 벌려 세우는 간격(m)")]
        [SerializeField] private float outdoorSpawnSpacing = 0.8f;

        private readonly List<Transform> outdoorSpawnPoints = new List<Transform>();
        private Transform guestEntranceOutside;
        private Transform guestEntranceInside;
        private bool outdoorPointsSearched;
        private Transform currentTeamOutdoorSpawn;
        private readonly Dictionary<TestGuest, Vector3> pendingArrivalPositions =
            new Dictionary<TestGuest, Vector3>();

        [Header("문 앞 대기 줄")]
        [Tooltip("줄에 설 수 있는 최대 인원. 넘게 되는 팀은 자리가 날 때까지 기다렸다가 스폰합니다.")]
        [SerializeField] private int guestQueueCapacity = 13;

        [Tooltip("빈 테이블과 입장 가능 여부를 확인하는 간격(초)")]
        [SerializeField] private float guestQueueCheckInterval = 3f;

        [Tooltip("줄에 선 뒤 포기하고 돌아갈 때까지의 시간(초). 게임 30분 = 실제 30초")]
        [SerializeField] private float guestQueueMaxWaitSeconds = 30f;

        [Tooltip("줄에서 손님 사이의 간격(m)")]
        [SerializeField] private float guestQueueSpacing = 0.8f;

        [Tooltip("문 바깥 지점 기준 줄 맨 앞 손님의 X 위치(m)")]
        [SerializeField] private float guestQueueFirstOffsetX = -2.8f;

        [Tooltip("문 바깥 지점 기준 줄의 Z 위치(m). 유리창 쪽입니다.")]
        [SerializeField] private float guestQueueLineOffsetZ = -0.6f;

        [Tooltip("문 바깥 지점 기준 줄 옆 통행로의 Z 위치(m)")]
        [SerializeField] private float guestQueueLaneOffsetZ = 0.4f;

        [Tooltip("같은 팀 손님이 순서대로 출발하는 간격(초)")]
        [SerializeField] private float guestDoorStaggerSeconds = 0.5f;

        private const int MaxGuestsPerTeam = 6;

        // 한 번에 한 팀만 입장합니다. 입장이 정해진 팀이 모두 앉을 때까지 다른 팀은 줄에서 기다립니다.
        private List<TestGuest> frontDoorTransitTeam;

        private bool frontDoorTeamInTransit => frontDoorTransitTeam != null;

        private sealed class QueuedGuestTeam
        {
            public readonly List<TestGuest> Team;
            public readonly float JoinedTime;
            public float WaitStartTime = -1f;

            // 입장이 정해져 팀원이 한 명씩 들어가는 중입니다. 들어가는 동안 줄 자리를 유지합니다.
            public bool IsEntering;

            public QueuedGuestTeam(List<TestGuest> team, float joinedTime)
            {
                Team = team;
                JoinedTime = joinedTime;
            }
        }

        private readonly List<QueuedGuestTeam> guestQueue = new List<QueuedGuestTeam>();
        private readonly Dictionary<TestGuest, int> queuedGuestSlots =
            new Dictionary<TestGuest, int>();
        private bool guestQueueRoutineRunning;
        private bool nextGuestsJoinQueue;

        private int GuestQueuePersonCount
        {
            get
            {
                int count = 0;
                foreach (QueuedGuestTeam entry in guestQueue)
                {
                    count += entry.Team.Count;
                }
                return count;
            }
        }

        private bool HasOutdoorArrivalRoute
        {
            get
            {
                EnsureOutdoorPoints();
                return outdoorSpawnPoints.Count > 0 &&
                       guestEntranceOutside != null &&
                       guestEntranceInside != null;
            }
        }

        private void EnsureOutdoorPoints()
        {
            if (outdoorPointsSearched) return;
            outdoorPointsSearched = true;

            outdoorSpawnPoints.Clear();
            GameObject root = GameObject.Find("GuestSpawnPoints");
            if (root != null)
            {
                foreach (Transform child in root.transform)
                {
                    if (child.gameObject.activeInHierarchy)
                    {
                        outdoorSpawnPoints.Add(child);
                    }
                }
            }

            GameObject outside = GameObject.Find("GuestEntrance_Outside");
            GameObject inside = GameObject.Find("GuestEntrance_Inside");
            guestEntranceOutside = outside != null ? outside.transform : null;
            guestEntranceInside = inside != null ? inside.transform : null;
        }

        /// <summary>새 손님 팀이 사용할 바깥 스폰점을 무작위로 고릅니다.</summary>
        private void PickOutdoorSpawnForNewTeam()
        {
            currentTeamOutdoorSpawn = HasOutdoorArrivalRoute
                ? outdoorSpawnPoints[Random.Range(0, outdoorSpawnPoints.Count)]
                : null;
        }

        /// <summary>
        /// 이미 대기 위치에 배치된 손님을 바깥 스폰점으로 옮기고, 문을 지나 대기 위치까지 걸어오게 합니다.
        /// </summary>
        private void BeginOutdoorArrival(TestGuest guest, int indexInTeam, int teamMemberIndex = -1)
        {
            if (guest == null || currentTeamOutdoorSpawn == null) return;

            int memberIndex = teamMemberIndex >= 0 ? teamMemberIndex : indexInTeam;
            Vector3 arrivalPosition = guest.transform.position;

            Transform spawn = currentTeamOutdoorSpawn;
            Vector3 start = spawn.position + spawn.right * ((memberIndex % 4) * outdoorSpawnSpacing);

            Vector3 lookDirection = guestEntranceOutside.position - start;
            lookDirection.y = 0f;

            guest.transform.position = start;
            if (lookDirection.sqrMagnitude > 0.001f)
            {
                guest.transform.rotation = Quaternion.LookRotation(lookDirection);
            }

            guest.SnapFeetToFloor(GetRestaurantFloorHeight(start));

            pendingArrivalPositions[guest] = arrivalPosition;

            if (nextGuestsJoinQueue)
            {
                guest.PrepareOutdoorRoute(
                    guest.transform.position,
                    guestEntranceOutside.position,
                    guestEntranceInside.position,
                    memberIndex);
                return;
            }

            guest.ArriveFromOutdoor(
                guest.transform.position,
                guestEntranceOutside.position,
                guestEntranceInside.position,
                arrivalPosition,
                null,
                memberIndex,
                (memberIndex % MaxGuestsPerTeam) * guestDoorStaggerSeconds);
        }

        /// <summary>현재 팀 손님이 모두 대기 위치에 도착할 때까지 기다립니다.</summary>
        private IEnumerator WaitForTeamArrival(List<TestGuest> team)
        {
            float startTime = Time.time;

            while (Time.time - startTime < outdoorArrivalTimeout)
            {
                bool anyArriving = false;
                foreach (TestGuest guest in team)
                {
                    if (guest != null && guest.IsArriving)
                    {
                        anyArriving = true;
                        break;
                    }
                }

                if (!anyArriving)
                {
                    ForgetPendingArrivals(team);
                    yield break;
                }

                yield return null;
            }

            foreach (TestGuest guest in team)
            {
                if (guest != null &&
                    guest.IsArriving &&
                    pendingArrivalPositions.TryGetValue(guest, out Vector3 arrival))
                {
                    Debug.LogWarning($"[GuestArrival] {guest.name} 도착 시간 초과 - 대기 위치로 이동합니다.");
                    guest.FinishArrivalImmediately(arrival);
                }
            }

            ForgetPendingArrivals(team);
        }

        // 여러 팀이 동시에 걸어올 수 있으므로 해당 팀 손님 기록만 지웁니다.
        private void ForgetPendingArrivals(List<TestGuest> team)
        {
            foreach (TestGuest guest in team)
            {
                if (!ReferenceEquals(guest, null)) pendingArrivalPositions.Remove(guest);
            }
        }

        /// <summary>
        /// 새 팀이 줄을 서지 않고 바로 들어갈 수 있으면 테이블을 돌려줍니다.
        /// 줄이 있거나, 다른 팀이 문을 쓰고 있거나, 아직 가게 안에서 나가는 손님이 있으면 null입니다.
        /// </summary>
        private RestaurantTable FindTableForNewArrival(int teamSize)
        {
            if (guestQueue.Count > 0 || frontDoorTeamInTransit || IsAnyGuestLeavingInside())
            {
                return null;
            }

            return FindBestAvailableTable(teamSize);
        }

        /// <summary>이 팀이 자리에 모두 앉을 때까지 다른 팀의 입장을 막습니다.</summary>
        private void BeginFrontDoorTransit(List<TestGuest> team)
        {
            frontDoorTransitTeam = team;
            StartCoroutine(ReleaseFrontDoorAfterTimeout(team));
        }

        private void EndFrontDoorTransit(List<TestGuest> team)
        {
            if (frontDoorTransitTeam == team)
            {
                frontDoorTransitTeam = null;
            }
        }

        // 착석이 끝나지 못하는 예외 상황에서도 뒤 팀이 영원히 기다리지 않게 합니다.
        private IEnumerator ReleaseFrontDoorAfterTimeout(List<TestGuest> team)
        {
            yield return new WaitForSeconds(outdoorArrivalTimeout * 2f);

            if (frontDoorTransitTeam == team)
            {
                Debug.LogWarning("[GuestQueue] 입장 중인 팀의 착석이 끝나지 않아 다음 팀 입장을 허용합니다.");
                frontDoorTransitTeam = null;
            }
        }

        private bool CanJoinGuestQueue(int teamSize)
        {
            return GuestQueuePersonCount + teamSize <= guestQueueCapacity;
        }

        private static bool IsAnyGuestLeavingInside()
        {
            foreach (TestGuest guest in FindObjectsByType<TestGuest>(
                         FindObjectsInactive.Exclude,
                         FindObjectsSortMode.None))
            {
                if (guest != null && guest.IsStillInsideWhileLeaving)
                {
                    return true;
                }
            }

            return false;
        }

        private List<TestGuest> CreateQueuedGuestTeam(int teamSize)
        {
            List<TestGuest> team = new List<TestGuest>(teamSize);

            nextGuestsJoinQueue = true;
            for (int i = 0; i < teamSize; i++)
            {
                TestGuest guest = CreatePopulationGuest(
                    Random.value < 0.5f,
                    i,
                    i);
                if (guest != null)
                {
                    team.Add(guest);
                }
            }
            nextGuestsJoinQueue = false;

            return team;
        }

        private QueuedGuestTeam JoinGuestQueue(List<TestGuest> team)
        {
            if (team.Count == 0) return null;

            QueuedGuestTeam entry = new QueuedGuestTeam(team, Time.time);
            guestQueue.Add(entry);
            RefreshGuestQueueSlots();

            if (!guestQueueRoutineRunning)
            {
                guestQueueRoutineRunning = true;
                StartCoroutine(GuestQueueRoutine());
            }

            return entry;
        }

        /// <summary>팀의 입장 차례를 잡습니다. 실제 입장은 EnterTeamToTable에서 진행합니다.</summary>
        private void BeginTeamDoorEntry(QueuedGuestTeam entry)
        {
            if (entry == null) return;

            BeginFrontDoorTransit(entry.Team);
            entry.IsEntering = true;

            foreach (TestGuest guest in entry.Team)
            {
                if (guest != null)
                {
                    guest.MarkWaitingForDoorTurn();
                }
            }
        }

        /// <summary>
        /// 1번부터 차례로 줄에서 나와 문을 지나 자기 자리로 곧장 갑니다.
        /// 앞사람이 출발하면 간격을 두고 다음 사람이 뒤따르고, 전원이 앉으면 끝납니다.
        /// </summary>
        private IEnumerator EnterTeamToTable(QueuedGuestTeam entry, RestaurantTable table)
        {
            bool doorHeldOpen = false;
            int pendingSeats = 0;
            int assignedGuests = 0;

            for (int seatIndex = 0; seatIndex < entry.Team.Count; seatIndex++)
            {
                TestGuest guest = entry.Team[seatIndex];

                // 줄 자리까지 오는 중이면 도착할 때까지 기다립니다.
                float walkStartTime = Time.time;
                while (guest != null &&
                       guest.IsWalkingToQueueSlot &&
                       Time.time - walkStartTime < outdoorArrivalTimeout)
                {
                    yield return null;
                }

                // 첫 손님이 줄에 서면 마지막 손님이 들어갈 때까지 문을 열어 둡니다.
                if (!doorHeldOpen)
                {
                    doorHeldOpen = true;
                    foreach (TestGuest teamMember in entry.Team)
                    {
                        if (teamMember != null)
                        {
                            teamMember.HoldFrontDoorOpenForTeam();
                        }
                    }
                }

                Transform seat = table.GetSeat(seatIndex);
                if (guest == null || seat == null)
                {
                    continue;
                }

                assignedGuests++;
                tableOccupancies[table.tableId] = assignedGuests;
                pendingSeats++;

                guest.EnterFromQueueToSeat(
                    GetGuestQueueLanePoint(guest.transform.position),
                    table.tableId,
                    seatIndex,
                    seat,
                    () => pendingSeats--);

                // 앞사람이 출발하면 간격을 두고 바로 뒤따라 출발합니다.
                yield return new WaitForSeconds(guestDoorStaggerSeconds);
            }

            float passStartTime = Time.time;
            while (Time.time - passStartTime < outdoorArrivalTimeout &&
                   entry.Team.Exists(member => member != null && member.IsArriving))
            {
                yield return null;
            }

            // 팀원이 모두 문을 지난 뒤에 줄의 뒤 팀이 앞으로 당겨 섭니다.
            RemoveFromGuestQueue(entry);
            RefreshGuestQueueSlots();
            ForgetPendingArrivals(entry.Team);

            while (pendingSeats > 0)
            {
                yield return null;
            }
        }

        private Vector3 GetGuestQueueSlotPosition(int slotIndex)
        {
            Vector3 origin = guestEntranceOutside.position;
            return new Vector3(
                origin.x + guestQueueFirstOffsetX - slotIndex * guestQueueSpacing,
                origin.y,
                origin.z + guestQueueLineOffsetZ);
        }

        private Vector3 GetGuestQueueLanePoint(Vector3 position)
        {
            Vector3 origin = guestEntranceOutside.position;
            return new Vector3(position.x, origin.y, origin.z + guestQueueLaneOffsetZ);
        }

        /// <summary>팀 순서대로 줄 자리를 다시 매기고, 자리가 바뀐 손님만 걸어가게 합니다.</summary>
        private void RefreshGuestQueueSlots()
        {
            int slotIndex = 0;

            foreach (QueuedGuestTeam entry in guestQueue)
            {
                QueuedGuestTeam owner = entry;

                // 입장 중인 팀은 이미 문 안에 있을 수 있으므로 다시 줄로 부르지 않습니다.
                if (entry.IsEntering)
                {
                    slotIndex += entry.Team.Count;
                    continue;
                }

                for (int memberIndex = 0; memberIndex < entry.Team.Count; memberIndex++)
                {
                    TestGuest guest = entry.Team[memberIndex];
                    int slot = slotIndex++;
                    if (guest == null) continue;

                    bool alreadyInLine = queuedGuestSlots.TryGetValue(guest, out int previousSlot);
                    if (alreadyInLine && previousSlot == slot) continue;

                    queuedGuestSlots[guest] = slot;

                    Vector3 position = GetGuestQueueSlotPosition(slot);
                    Vector3? lanePoint = alreadyInLine
                        ? (Vector3?)null
                        : GetGuestQueueLanePoint(position);

                    guest.WalkToQueueSlot(
                        position,
                        lanePoint,
                        guestEntranceOutside.position - position,
                        () =>
                        {
                            if (owner.WaitStartTime < 0f)
                            {
                                owner.WaitStartTime = Time.time;
                            }
                        },
                        alreadyInLine ? 0f : memberIndex * guestDoorStaggerSeconds);
                }
            }
        }

        private IEnumerator GuestQueueRoutine()
        {
            WaitForSeconds wait = new WaitForSeconds(guestQueueCheckInterval);

            while (guestQueue.Count > 0)
            {
                yield return wait;
                TryAdmitNextQueuedTeam();
                AbandonExpiredQueuedTeams();
            }

            guestQueueRoutineRunning = false;
        }

        /// <summary>
        /// 정문을 쓰는 팀과 가게 안에서 나가는 손님이 없을 때,
        /// 들어갈 수 있는 팀 중 가장 먼저 온 팀을 입장시킵니다.
        /// </summary>
        private void TryAdmitNextQueuedTeam()
        {
            if (frontDoorTeamInTransit || IsAnyGuestLeavingInside()) return;

            for (int i = 0; i < guestQueue.Count; i++)
            {
                QueuedGuestTeam entry = guestQueue[i];
                if (entry.IsEntering) continue;

                RestaurantTable table = FindBestAvailableTable(entry.Team.Count);
                if (table == null) continue;

                AdmitQueuedTeam(entry, table);
                return;
            }
        }

        private void AdmitQueuedTeam(QueuedGuestTeam entry, RestaurantTable table)
        {
            table.Reserve();

            foreach (TestGuest guest in entry.Team)
            {
                if (guest != null)
                {
                    activeGuests.Add(guest);
                }
            }

            BeginTeamDoorEntry(entry);
            guestTeams.Add(entry.Team);
            expectedTableOrderCount++;
            StartCoroutine(SeatScheduledTeam(entry.Team, table, entry));

            Debug.Log($"[GuestQueue] {entry.Team.Count}명 팀이 Table_{table.tableId}로 입장합니다.");
        }

        private void AbandonExpiredQueuedTeams()
        {
            bool removedAny = false;

            for (int i = guestQueue.Count - 1; i >= 0; i--)
            {
                QueuedGuestTeam entry = guestQueue[i];
                if (entry.IsEntering) continue;

                // 줄까지 오는 길에 막혀도 대기 시간이 멈추지 않게 합니다.
                if (entry.WaitStartTime < 0f &&
                    Time.time - entry.JoinedTime >= outdoorArrivalTimeout)
                {
                    entry.WaitStartTime = Time.time;
                }

                if (entry.WaitStartTime < 0f ||
                    Time.time - entry.WaitStartTime < guestQueueMaxWaitSeconds)
                {
                    continue;
                }

                AbandonQueuedTeam(entry);
                removedAny = true;
            }

            if (removedAny)
            {
                RefreshGuestQueueSlots();
            }
        }

        private void AbandonAllQueuedTeams()
        {
            for (int i = guestQueue.Count - 1; i >= 0; i--)
            {
                if (!guestQueue[i].IsEntering)
                {
                    AbandonQueuedTeam(guestQueue[i]);
                }
            }
        }

        // 결과 보고서용: 입장이 정해진 팀을 빼고 아직 줄에서 기다리는 팀과 인원을 셉니다.
        private void CountWaitingQueuedGuests(out int teams, out int guests)
        {
            teams = 0;
            guests = 0;

            foreach (QueuedGuestTeam entry in guestQueue)
            {
                if (entry.IsEntering) continue;

                teams++;
                guests += entry.Team.Count;
            }
        }

        private void AbandonQueuedTeam(QueuedGuestTeam entry)
        {
            RemoveFromGuestQueue(entry);
            ForgetPendingArrivals(entry.Team);
            resultLostTeamCount++;
            resultLostGuestCount += entry.Team.Count;

            if (entry.Team.Count > 0 && entry.Team[0] != null)
            {
                StartCoroutine(ShowQueueLeaveBubble(entry.Team[0].transform));
            }

            foreach (TestGuest guest in entry.Team)
            {
                if (guest == null) continue;

                TestGuest leavingGuest = guest;
                leavingGuest.LeaveQueue(
                    GetGuestQueueLanePoint(leavingGuest.transform.position),
                    () =>
                    {
                        if (leavingGuest != null)
                        {
                            Destroy(leavingGuest.gameObject);
                        }
                    });
            }

            Debug.Log($"[GuestQueue] {entry.Team.Count}명 팀이 오래 기다려 돌아갑니다.");
        }

        private void RemoveFromGuestQueue(QueuedGuestTeam entry)
        {
            guestQueue.Remove(entry);

            foreach (TestGuest guest in entry.Team)
            {
                if (!ReferenceEquals(guest, null)) queuedGuestSlots.Remove(guest);
            }
        }

        /// <summary>
        /// 주문 대화에 쓰는 말풍선을 덮어쓰지 않도록, 줄을 떠나는 손님 전용 말풍선을 따로 띄웁니다.
        /// </summary>
        private IEnumerator ShowQueueLeaveBubble(Transform guestTransform)
        {
            GameObject canvasObject = new GameObject("GuestQueueLeaveBubble");
            canvasObject.transform.SetParent(guestTransform, false);
            canvasObject.transform.localPosition = new Vector3(0f, guestSubtitleLocalHeight, 0f);
            canvasObject.transform.localScale = Vector3.one * 0.008f;

            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 200;

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(canvasObject.transform, false);

            Text text = textObject.AddComponent<Text>();
            text.font = GetKoreanUIFont();
            text.fontSize = guestSubtitleFontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.yellow;
            text.text = "손님: 너무 오래 기다렸어요. 다음에 올게요.";

            Outline outline = textObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2f, -2f);

            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = new Vector2(600f, 200f);
            textRect.anchoredPosition = Vector2.zero;

            float endTime = Time.time + 3f;
            while (Time.time < endTime && canvasObject != null)
            {
                Camera viewer = Camera.main;
                if (viewer != null)
                {
                    canvasObject.transform.rotation = Quaternion.LookRotation(
                        canvasObject.transform.position - viewer.transform.position);
                }

                yield return null;
            }

            if (canvasObject != null)
            {
                Destroy(canvasObject);
            }
        }
    }
}

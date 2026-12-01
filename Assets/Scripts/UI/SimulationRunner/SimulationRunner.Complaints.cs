using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Simulation.Compiler;

namespace Simulation
{
    /// <summary>
    /// SimulationRunner의 음식 불만 전용 기능입니다.
    /// 명령 실행과 분리되어 손님 입장 및 다른 서비스가 진행되는 동안에도 작동합니다.
    /// </summary>
    public partial class SimulationRunner
    {
        [Header("음식 불만")]
        [SerializeField]
        private ComplaintBubble complaintBubblePrefab;

        private const float ComplaintBubbleSideOffsetX = 1.05f;

        [SerializeField]
        private float complaintCheckInterval = 1f;

        private readonly List<ComplaintRuleRuntime>
            complaintRules =
                new List<ComplaintRuleRuntime>();

        private readonly List<ComplaintInstance>
            activeComplaints =
                new List<ComplaintInstance>();

        private float complaintCheckTimer;
        private int resolvedComplaintCount;
        private int failedComplaintCount;
        // 돌발상황 여부와 상관없이 손님이 음식을 못 먹고 나간 전체 횟수입니다.
        private int servingFailureCount;
        private readonly List<string> missionFailureMessages =
            new List<string>();
        private const float ServingFailureCaptionDuration = 2.2f;

        public int ResolvedComplaintCount =>
            resolvedComplaintCount;

        public int FailedComplaintCount =>
            failedComplaintCount;

        public int ServingFailureCount =>
            servingFailureCount;

        /// <summary>
        /// FoodComplaint 명령을 실행할 때 호출합니다.
        /// 불만 해결을 기다리지 않고 규칙만 등록하기 때문에 전체 명령 흐름이 멈추지 않습니다.
        /// </summary>
        private void RegisterComplaintRule(
            CommandData command
        )
        {
            if (command == null)
            {
                return;
            }

            bool alreadyRegistered =
                complaintRules.Exists(
                    rule =>
                        rule.Command.complaintRuleId ==
                        command.complaintRuleId
                );

            if (alreadyRegistered)
            {
                return;
            }

            complaintRules.Add(
                new ComplaintRuleRuntime(command)
            );

            Debug.Log(
                $"[FoodComplaint] 규칙 등록: " +
                $"확률={command.occurrenceChance}%, " +
                (command.complaintTimeLimitRandom
                    ? $"제한=조리시간×{command.complaintTimeLimitRandomMin}~{command.complaintTimeLimitRandomMax}(랜덤)"
                    : command.complaintTimeLimitCookRatio > 0f
                        ? $"제한=조리시간×{command.complaintTimeLimitCookRatio}"
                        : $"제한={command.complaintTimeLimit}초")
            );
        }

        /// <summary>
        /// SimulationRunner.Update에서 매 프레임 호출합니다.
        /// 기존 명령 코루틴과 독립적으로 불만 타이머 및 신규 발생을 처리합니다.
        /// </summary>
        private void UpdateComplaintSystem()
        {
            UpdateActiveComplaints();

            complaintCheckTimer -= Time.deltaTime;

            if (complaintCheckTimer > 0f)
            {
                return;
            }

            complaintCheckTimer =
                Mathf.Max(
                    0.1f,
                    complaintCheckInterval
                );

            foreach (
                ComplaintRuleRuntime rule
                in complaintRules
            )
            {
                TryCreateComplaint(rule);
            }
        }

        /// <summary>
        /// 주문별로 확률을 정확히 한 번만 판정하고, 선택된 주문만
        /// 실제 조리 시작 후 조리시간의 4/3이 지났을 때 돌발상황을 발생시킵니다.
        /// </summary>
        private void TryCreateComplaint(
            ComplaintRuleRuntime rule
        )
        {
            if (rule == null || rule.Command == null)
            {
                return;
            }

            foreach (TableOrderData order in tableOrders.Values)
            {
                if (order == null || order.isServed || order.isFinished ||
                    order.incidentTriggered || order.incidentFailed ||
                    order.cookingStartedAt < 0f)
                {
                    continue;
                }

                if (!order.incidentSelectionMade)
                {
                    order.incidentSelectionMade = true;
                    float probability = Mathf.Clamp(
                        rule.Command.occurrenceChance, 0f, 100f);
                    order.willIncidentOccur =
                        Random.Range(0f, 100f) < probability;
                    Debug.Log(
                        $"[FoodComplaint] Table_{order.tableId} 1회 확률 판정: " +
                        $"{probability:0.#}% => {order.willIncidentOccur}");
                }

                if (!order.willIncidentOccur) continue;

                float elapsedWaitTime = Time.time - order.cookingStartedAt;
                float incidentTriggerTime =
                    Mathf.Max(1f, order.cookDuration) * (4f / 3f);
                if (elapsedWaitTime < incidentTriggerTime) continue;

                TestGuest guest = activeGuests.Find(candidate =>
                    candidate != null &&
                    candidate.currentTableId == order.tableId &&
                    candidate.State == GuestState.WaitingForFood &&
                    !candidate.HasActiveComplaint);
                if (guest == null) continue;

                order.incidentTriggered = true;
                CreateComplaint(
                    rule.Command,
                    guest,
                    order
                );
            }
        }

        /// <summary>
        /// 확률 판정에 성공한 손님에게 불만 인스턴스와 말풍선을 생성합니다.
        /// </summary>
        private void CreateComplaint(
            CommandData command,
            TestGuest guest,
            TableOrderData order
        )
        {
            float timeLimit = GetComplaintTimeLimit(command, order);
            ComplaintInstance complaint =
                new ComplaintInstance(
                    command.complaintRuleId,
                    guest,
                    command.complaintType,
                    command.complaintMessage,
                    timeLimit
                );
            Debug.Log($"[FoodComplaint] Table_{order?.tableId} 제한시간 {timeLimit:0.#}초 " +
                      $"(조리시간 {order?.cookDuration ?? 0f:0.#}초)");

            guest.ActiveComplaint = complaint;
            activeComplaints.Add(complaint);

            // 손님 대신 테이블 기준으로 띄워서 테이블 현황 패널 옆에 나란히 보이게 함.
            Transform bubbleParent =
                tables.TryGetValue(guest.currentTableId, out GameObject tableObj)
                    ? tableObj.transform
                    : guest.transform;

            ComplaintBubble bubble = complaintBubblePrefab != null
                ? Instantiate(complaintBubblePrefab, bubbleParent)
                : ComplaintBubble.CreateRuntime(bubbleParent);

            bubble.Initialize(complaint);

            // 부모 좌표계를 거치지 않고, 테이블 현황 패널의 실제 월드 위치/회전을
            // 그대로 가져와 패널의 오른쪽(panelT.right) 방향으로만 띄움.
            // 이러면 테이블이 어느 방향을 보고 있든 항상 패널과 같은 평면,
            // 같은 각도로 나란히 붙습니다.
            if (tableOrderPanelObjects.TryGetValue(
                    guest.currentTableId, out GameObject panelObj) &&
                panelObj != null)
            {
                Transform panelT = panelObj.transform;
                bubble.transform.SetPositionAndRotation(
                    panelT.position + panelT.right * ComplaintBubbleSideOffsetX,
                    panelT.rotation
                );

                // 패널이 플레이어 쪽으로 돌 때 오른쪽에 붙은 채 같이 돕니다(2026-11-23).
                WorldBillboard follow = bubble.gameObject.AddComponent<WorldBillboard>();
                follow.follow = panelT;
                follow.followRight = ComplaintBubbleSideOffsetX;
            }
            else
            {
                bubble.gameObject.AddComponent<WorldBillboard>();
            }
            complaint.Bubble = bubble;

            AudioManager.Instance.PlayComplaintTriggered(
                GetTableSoundPosition(guest.currentTableId, guest.transform.position));

            Debug.Log(
                $"[FoodComplaint] 손님 {guest.guestId}에게 " +
                $"'{command.complaintType}' 불만 발생"
            );
        }

        /// <summary>
        /// 테이블 효과음(주문, 불만 발생/실패, 일반 지연 퇴장)을 낼 위치.
        /// 그 테이블이 없으면 fallback(보통 손님 위치)을 씁니다.
        /// </summary>
        private Vector3 GetTableSoundPosition(int tableId, Vector3 fallback)
        {
            return tables.TryGetValue(tableId, out GameObject table) && table != null
                ? table.transform.position
                : fallback;
        }

        /// <summary>
        /// 불만 뒤 손님이 기다려 주는 시간(초).
        /// 위저드 규칙이면 그 주문의 조리시간 × 배율(랜덤이면 주문마다 한 번 뽑음),
        /// 노드 블록 규칙이면 정해진 초를 그대로 씁니다.
        /// 조리시간이 이미 시간압축된 초라서 압축 여부는 따로 볼 필요가 없습니다.
        /// </summary>
        private static float GetComplaintTimeLimit(CommandData command, TableOrderData order)
        {
            if (command == null) return DefaultComplaintTimeLimit;
            bool usesRatio = command.complaintTimeLimitRandom || command.complaintTimeLimitCookRatio > 0f;
            if (!usesRatio || order == null)
                return Mathf.Max(1f, command.complaintTimeLimit);

            if (order.complaintLimitSeconds < 0f)
            {
                float ratio = command.complaintTimeLimitRandom
                    ? Random.Range(
                        Mathf.Min(command.complaintTimeLimitRandomMin, command.complaintTimeLimitRandomMax),
                        Mathf.Max(command.complaintTimeLimitRandomMin, command.complaintTimeLimitRandomMax))
                    : command.complaintTimeLimitCookRatio;
                order.complaintLimitSeconds = Mathf.Max(1f, Mathf.Max(1f, order.cookDuration) * ratio);
            }
            return order.complaintLimitSeconds;
        }

        /// <summary>
        /// 활성 불만의 제한 시간을 갱신하고 새로 종료된 결과를 정리합니다.
        /// </summary>
        private void UpdateActiveComplaints()
        {
            for (
                int i = activeComplaints.Count - 1;
                i >= 0;
                i--
            )
            {
                ComplaintInstance complaint =
                    activeComplaints[i];

                if (
                    complaint == null ||
                    complaint.Guest == null
                )
                {
                    activeComplaints.RemoveAt(i);
                    continue;
                }

                bool wasFinished =
                    complaint.IsFinished;

                complaint.Tick(Time.deltaTime);

                if (
                    !wasFinished &&
                    complaint.IsFinished
                )
                {
                    FinishComplaint(complaint);
                }
            }
        }

        /// <summary>
        /// 음식이 전달된 테이블과 일치하는 접수된 음식 지연 불만을 해결합니다.
        /// 기존 음식 전달 성공 지점에서 이 함수를 호출해야 합니다.
        /// </summary>
        private void NotifyFoodServedForComplaint(
            int tableId
        )
        {
            foreach (
                ComplaintInstance complaint
                in activeComplaints
            )
            {
                if (
                    complaint == null ||
                    complaint.IsFinished ||
                    complaint.RemainingTime <= 0f ||
                    complaint.Guest == null ||
                    complaint.Guest.currentTableId !=
                        tableId
                )
                {
                    continue;
                }

                // 현재 돌발상황은 음식 지연 규칙이므로 실제 음식 배치가 해결 행동임.
                complaint.Resolve();
                FinishComplaint(complaint);
                return;
            }
        }

        /// <summary>
        /// 성공 또는 실패 횟수를 기록하고 말풍선과 손님의 불만 참조를 정리합니다.
        /// </summary>
        private void FinishComplaint(
            ComplaintInstance complaint
        )
        {
            if (complaint == null)
            {
                return;
            }

            if (
                complaint.Status ==
                ComplaintStatus.Resolved
            )
            {
                resolvedComplaintCount++;
                if (complaint.Guest != null &&
                    tableOrders.TryGetValue(complaint.Guest.currentTableId,
                        out TableOrderData resolvedOrder))
                {
                    resolvedOrder.incidentSucceeded = true;
                }
                UpdateSimulationDashboard();
            }
            else if (
                complaint.Status ==
                ComplaintStatus.Failed
            )
            {
                failedComplaintCount++;
                AudioManager.Instance.PlayComplaintFailed(complaint.Guest != null
                    ? GetTableSoundPosition(complaint.Guest.currentTableId, complaint.Guest.transform.position)
                    : transform.position);
                string failure = complaint.Guest != null
                    ? $"{complaint.Guest.currentTableId}번 테이블 | {complaint.Message}"
                    : complaint.Message;
                missionFailureMessages.Add(failure);

                // 다음 프레임을 기다리지 않고 대시보드에 실패 1을 바로 표시했음.
                UpdateSimulationDashboard();

                if (complaint.Guest != null &&
                    tableOrders.TryGetValue(complaint.Guest.currentTableId,
                        out TableOrderData failedOrder))
                {
                    failedOrder.incidentFailed = true;
                    RecordOrderResult(failedOrder, false);
                }
            }

            if (complaint.Bubble != null)
            {
                // 실패/성공 대사는 각각 중앙 자막과 손님 대화 UI로 따로 보여주므로
                // 말풍선 자체는 손님이 나갈 때까지 붙어있지 않도록 바로 지웁니다.
                Destroy(complaint.Bubble.gameObject);
                complaint.Bubble = null;
            }

                if (
                complaint.Guest != null &&
                complaint.Guest.ActiveComplaint ==
                    complaint
            )
            {
                complaint.Guest.ActiveComplaint = null;
            }

            activeComplaints.Remove(complaint);

            if (complaint.Status == ComplaintStatus.Failed &&
                complaint.Guest != null)
            {
                StartCoroutine(HandleComplaintFailureExit(complaint.Guest));
            }

            Debug.Log(
                $"[FoodComplaint] 결과: " +
                $"{complaint.Status}, " +
                $"성공={resolvedComplaintCount}, " +
                $"실패={failedComplaintCount}"
            );
        }

        private IEnumerator HandleComplaintFailureExit(TestGuest failedGuest)
        {
            if (failedGuest == null) yield break;

            int tableId = failedGuest.currentTableId;
            List<TestGuest> tableGuests = activeGuests.FindAll(guest =>
                guest != null && guest.currentTableId == tableId);
            if (tableGuests.Count == 0) yield break;

            CreateGuestSubtitleUI(failedGuest.transform);
            ShowGuestSubtitle("손님: 아 늦게 나오네 그냥 갈께요");
            yield return new WaitForSeconds(GuestFarewellLineDuration);
            HideGuestSubtitle();

            tableOrders.TryGetValue(tableId, out TableOrderData order);

            // 손님이 일어나 나가기 시작하는 시점에 대화창과 테이블 주문 패널을 바로 정리합니다.
            ClearTableOrderVisuals(tableId);
            ShowServingFailureCaption(tableId);

            int leavingGuests = 0;
            Vector3 exitPosition = guestSpawnPoint != null
                ? guestSpawnPoint.position
                : transform.position;
            foreach (TestGuest guest in tableGuests)
            {
                if (guest == null) continue;
                guest.SetState(GuestState.Leaving);
                activeGuests.Remove(guest);
                leavingGuests++;
                TestGuest leavingGuest = guest;
                leavingGuest.LeaveRestaurant(exitPosition, () =>
                {
                    if (leavingGuest != null) Destroy(leavingGuest.gameObject);
                }, () => leavingGuests--);
            }

            // 손님 전원이 정문을 나가면 테이블을 비웁니다.
            while (leavingGuests > 0) yield return null;

            if (restaurantTables.TryGetValue(tableId, out RestaurantTable table))
                table.Release();
            tableOccupancies[tableId] = 0;
            // 손님이 완전히 자리를 뜬 뒤에 남아있던 음식(들고 있던 것 포함)을 치웁니다.
            DestroyOrderFoodObjects(order);
            CleanupHospitalityForTable(tableId);
        }

        /// <summary>
        /// 하나의 블록 규칙을 런타임에서 보관합니다.
        /// </summary>
        private sealed class ComplaintRuleRuntime
        {
            public CommandData Command { get; }

            public ComplaintRuleRuntime(
                CommandData command
            )
            {
                Command = command;
            }

        }
    }
}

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

        [SerializeField]
        private float complaintCheckInterval = 1f;

        [SerializeField]
        [Tooltip("주문을 받은 뒤 돌발상황 판정을 시작하기까지 기다리는 시간입니다.")]
        private float complaintDelayAfterOrder = 3f;

        private readonly List<ComplaintRuleRuntime>
            complaintRules =
                new List<ComplaintRuleRuntime>();

        private readonly List<ComplaintInstance>
            activeComplaints =
                new List<ComplaintInstance>();

        private float complaintCheckTimer;
        private int resolvedComplaintCount;
        private int failedComplaintCount;
        private readonly List<string> missionFailureMessages =
            new List<string>();

        public int ResolvedComplaintCount =>
            resolvedComplaintCount;

        public int FailedComplaintCount =>
            failedComplaintCount;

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
                $"제한={command.complaintTimeLimit}초"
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
        /// 음식 대기 상태이면서 아직 이 규칙의 판정을 받지 않은 손님을 찾습니다.
        /// 각 손님은 규칙별로 한 번만 확률 판정을 받으므로 매초 확률이 누적되지 않습니다.
        /// </summary>
        private void TryCreateComplaint(
            ComplaintRuleRuntime rule
        )
        {
            if (rule == null || rule.Command == null)
            {
                return;
            }

            bool appliesToEveryone =
                rule.Command.occurrenceChance >= 99.999f;

            if (!appliesToEveryone && !arrivalSequenceCompleted)
            {
                return;
            }

            if (!appliesToEveryone)
            {
                rule.InitializeSelection(
                    activeGuests,
                    initialConfiguredGuestCount,
                    rule.Command.occurrenceChance
                );
            }

            foreach (TestGuest guest in activeGuests)
            {
                if (
                    guest == null ||
                    guest.State != GuestState.WaitingForFood ||
                    guest.FoodWaitingStartedAt < 0f ||
                    Time.time - guest.FoodWaitingStartedAt <
                        Mathf.Max(0f, complaintDelayAfterOrder) ||
                    guest.HasActiveComplaint ||
                    (!appliesToEveryone &&
                     !rule.IsSelected(guest.guestId)) ||
                    rule.HasEvaluated(guest.guestId)
                )
                {
                    continue;
                }

                rule.MarkEvaluated(guest.guestId);

                CreateComplaint(
                    rule.Command,
                    guest
                );
            }
        }

        /// <summary>
        /// 확률 판정에 성공한 손님에게 불만 인스턴스와 말풍선을 생성합니다.
        /// </summary>
        private void CreateComplaint(
            CommandData command,
            TestGuest guest
        )
        {
            ComplaintInstance complaint =
                new ComplaintInstance(
                    command.complaintRuleId,
                    guest,
                    command.complaintType,
                    command.complaintMessage,
                    command.complaintTimeLimit
                );

            guest.ActiveComplaint = complaint;
            activeComplaints.Add(complaint);

            ComplaintBubble bubble = complaintBubblePrefab != null
                ? Instantiate(complaintBubblePrefab, guest.transform)
                : ComplaintBubble.CreateRuntime(guest.transform);

            bubble.Initialize(complaint);
            complaint.Bubble = bubble;

            Debug.Log(
                $"[FoodComplaint] 손님 {guest.guestId}에게 " +
                $"'{command.complaintType}' 불만 발생"
            );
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
                    complaint.Status !=
                        ComplaintStatus.Accepted ||
                    complaint.Guest == null ||
                    complaint.Guest.currentTableId !=
                        tableId
                )
                {
                    continue;
                }

                if (
                    complaint.Type == "음식 지연" ||
                    complaint.Type == "FoodDelay"
                )
                {
                    complaint.Resolve();
                    FinishComplaint(complaint);
                    return;
                }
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
            }
            else if (
                complaint.Status ==
                ComplaintStatus.Failed
            )
            {
                failedComplaintCount++;
                string failure = complaint.Guest != null
                    ? $"Table_{complaint.Guest.currentTableId} | {complaint.Message}"
                    : complaint.Message;
                missionFailureMessages.Add(failure);
            }

            if (complaint.Bubble != null)
            {
                if (complaint.Status == ComplaintStatus.Failed)
                {
                    complaint.Bubble.ShowMissionFailed();
                }
                else
                {
                    Destroy(complaint.Bubble.gameObject);
                    complaint.Bubble = null;
                }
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

            Debug.Log(
                $"[FoodComplaint] 결과: " +
                $"{complaint.Status}, " +
                $"성공={resolvedComplaintCount}, " +
                $"실패={failedComplaintCount}"
            );
        }

        /// <summary>
        /// 하나의 블록 규칙과 이미 확률 판정을 받은 손님 목록을 보관합니다.
        /// </summary>
        private sealed class ComplaintRuleRuntime
        {
            private readonly HashSet<int>
                evaluatedGuestIds =
                    new HashSet<int>();
            private readonly HashSet<int> selectedGuestIds =
                new HashSet<int>();
            private bool selectionInitialized;

            public CommandData Command { get; }

            public ComplaintRuleRuntime(
                CommandData command
            )
            {
                Command = command;
            }

            public bool HasEvaluated(int guestId)
            {
                return evaluatedGuestIds.Contains(
                    guestId
                );
            }

            public void MarkEvaluated(int guestId)
            {
                evaluatedGuestIds.Add(guestId);
            }

            public bool IsSelected(int guestId)
            {
                return selectedGuestIds.Contains(guestId);
            }

            public void InitializeSelection(
                List<TestGuest> guests,
                int configuredGuestCount,
                float occurrenceChance
            )
            {
                if (selectionInitialized)
                {
                    return;
                }

                selectionInitialized = true;
                List<TestGuest> candidates = guests.FindAll(
                    guest => guest != null
                );

                int targetCount = Mathf.Clamp(
                    Mathf.RoundToInt(
                        Mathf.Max(0, configuredGuestCount) *
                        Mathf.Clamp01(occurrenceChance / 100f)
                    ),
                    0,
                    candidates.Count
                );

                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int swapIndex = Random.Range(0, i + 1);
                    TestGuest temp = candidates[i];
                    candidates[i] = candidates[swapIndex];
                    candidates[swapIndex] = temp;
                }

                for (int i = 0; i < targetCount; i++)
                {
                    selectedGuestIds.Add(candidates[i].guestId);
                }
            }
        }
    }
}

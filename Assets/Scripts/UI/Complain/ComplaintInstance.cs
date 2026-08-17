using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 하나의 불만 사건이 현재 어느 단계인지 나타냅니다.
    /// </summary>
    public enum ComplaintStatus
    {
        WaitingForTouch,
        Accepted,
        Resolved,
        Failed
    }

    /// <summary>
    /// 특정 손님에게 실제로 발생한 불만 한 건의 실행 데이터를 보관합니다.
    /// 손님마다 별도 인스턴스를 사용하므로 여러 불만을 동시에 처리할 수 있습니다.
    /// </summary>
    public sealed class ComplaintInstance
    {
        public int RuleId { get; }
        public TestGuest Guest { get; }
        public string Type { get; }
        public string Message { get; }
        public float RemainingTime { get; private set; }
        public ComplaintStatus Status { get; private set; }
        public ComplaintBubble Bubble { get; set; }

        public bool IsFinished =>
            Status == ComplaintStatus.Resolved ||
            Status == ComplaintStatus.Failed;

        /// <summary>
        /// 불만 발생 순간에 대상 손님, 메시지 및 제한 시간을 저장합니다.
        /// </summary>
        public ComplaintInstance(
            int ruleId,
            TestGuest guest,
            string type,
            string message,
            float timeLimit
        )
        {
            RuleId = ruleId;
            Guest = guest;
            Type = type;
            Message = message;
            RemainingTime = Mathf.Max(1f, timeLimit);
            Status = ComplaintStatus.WaitingForTouch;
        }

        /// <summary>
        /// 매 프레임 남은 시간을 감소시키며, 0초가 되면 자동 실패 처리합니다.
        /// 말풍선을 터치했더라도 해결 전까지 제한 시간은 계속 흐릅니다.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (IsFinished)
            {
                return;
            }

            RemainingTime = Mathf.Max(
                0f,
                RemainingTime - deltaTime
            );

            if (RemainingTime <= 0f)
            {
                Status = ComplaintStatus.Failed;
            }
        }

        /// <summary>
        /// 플레이어가 말풍선을 터치했을 때 불만을 접수 상태로 변경합니다.
        /// </summary>
        public void Accept()
        {
            if (Status == ComplaintStatus.WaitingForTouch)
            {
                Status = ComplaintStatus.Accepted;
            }
        }

        /// <summary>
        /// 올바른 해결 행동을 완료했을 때 불만을 성공 상태로 변경합니다.
        /// 현재 음식 지연 불만은 해당 테이블에 음식을 전달하면 호출됩니다.
        /// </summary>
        public void Resolve()
        {
            if (!IsFinished)
            {
                Status = ComplaintStatus.Resolved;
            }
        }

        /// <summary>
        /// 손님이 사라지는 등의 이유로 더 이상 진행할 수 없을 때 실패 처리합니다.
        /// </summary>
        public void Fail()
        {
            if (!IsFinished)
            {
                Status = ComplaintStatus.Failed;
            }
        }
    }
}

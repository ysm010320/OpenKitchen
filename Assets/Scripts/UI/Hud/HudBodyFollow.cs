using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 창이 몸을 따라가게 하는 기준(머리 위치·방향)을 계산합니다(2026-11-19, 설정 창·상태 창 공용).
    /// - 계산은 리그 루트 안 좌표로 합니다. 스틱 이동·텔레포트·스냅 회전으로 리그가 움직이면 창도 바로 같이 움직입니다.
    /// - 실제로 몸을 크게 돌리거나(기본 30도) 자리를 옮기면(기본 25cm) 따라오기를 시작합니다.
    ///   고개를 살짝 돌리거나 누르려고 몸을 기울이는 정도로는 움직이지 않아 창을 보거나 누르기 편합니다.
    /// - 고개가 멈춘 뒤에 따라옵니다(2026-11-27): 고개를 돌리거나 움직이는 동안에는 창이 그 자리에 있고,
    ///   고개가 잠깐(0.25초) 멈추면 그때 앞으로 미끄러져 옵니다. 미끄러져 오는 중에 다시 고개를 돌리면 멈췄다가,
    ///   고개가 멈추면 이어서 옵니다. 예전에는 따라오기가 시작되면 다 따라잡을 때까지 멈추지 않아,
    ///   고개를 계속 돌리면 창이 고개에 붙어 계속 따라왔습니다.
    /// 사용: 매 프레임 Update 를 부르고, 창은 리그 루트의 자식으로 두어 AnchorPosition·AnchorRotation 기준으로 놓습니다.
    /// </summary>
    public sealed class HudBodyFollow
    {
        public float YawDeadZone = 30f;
        public float MoveDeadZone = 0.25f;
        public float Speed = 4f;
        /// <summary>고개가 이보다 느리게 돌 때(도/초)·느리게 움직일 때(m/초) '멈춤'으로 봅니다.</summary>
        public float StillTurnSpeed = 30f;
        public float StillMoveSpeed = 0.15f;
        /// <summary>이만큼(초) 멈춰 있어야 따라오기 시작(또는 이어서) 합니다.</summary>
        public float StillTime = 0.25f;

        private float anchorYaw;
        private Vector3 anchorPosition;
        private bool turning;
        private bool moving;
        private bool hasAnchor;
        private float lastHeadYaw;
        private Vector3 lastHeadPosition;
        private float stillFor;

        /// <summary>리그 루트 안 좌표의 기준 머리 위치입니다.</summary>
        public Vector3 AnchorPosition => anchorPosition;

        /// <summary>리그 루트 안 좌표의 기준 방향(좌우만)입니다.</summary>
        public Quaternion AnchorRotation => Quaternion.Euler(0f, anchorYaw, 0f);

        /// <summary>기준을 갱신합니다. snap 이면 지금 머리 자리·방향으로 바로 맞춥니다(창을 처음 열 때).</summary>
        public void Update(Transform rigRoot, Transform head, bool snap)
        {
            Vector3 headLocal = rigRoot.InverseTransformPoint(head.position);
            Vector3 forwardLocal = rigRoot.InverseTransformDirection(head.forward);
            forwardLocal.y = 0f;
            float headYaw = forwardLocal.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(forwardLocal.x, forwardLocal.z) * Mathf.Rad2Deg
                : anchorYaw;

            if (snap || !hasAnchor)
            {
                anchorYaw = headYaw;
                anchorPosition = headLocal;
                turning = moving = false;
                hasAnchor = true;
                lastHeadYaw = headYaw;
                lastHeadPosition = headLocal;
                stillFor = 0f;
                return;
            }

            // 고개가 멈춰 있는 시간: 도는 속도·움직이는 속도가 둘 다 느리면 쌓이고, 아니면 0 으로.
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            float turnSpeed = Mathf.Abs(Mathf.DeltaAngle(lastHeadYaw, headYaw)) / dt;
            float moveSpeed = Vector3.Distance(lastHeadPosition, headLocal) / dt;
            lastHeadYaw = headYaw;
            lastHeadPosition = headLocal;
            stillFor = turnSpeed < StillTurnSpeed && moveSpeed < StillMoveSpeed ? stillFor + dt : 0f;
            bool settled = stillFor >= StillTime;

            float blend = 1f - Mathf.Exp(-Speed * Time.deltaTime);

            if (Mathf.Abs(Mathf.DeltaAngle(anchorYaw, headYaw)) > YawDeadZone) turning = true;
            if (turning && settled)
            {
                anchorYaw = Mathf.LerpAngle(anchorYaw, headYaw, blend);
                if (Mathf.Abs(Mathf.DeltaAngle(anchorYaw, headYaw)) < 2f) turning = false;
            }

            if (Vector3.Distance(anchorPosition, headLocal) > MoveDeadZone) moving = true;
            if (moving && settled)
            {
                anchorPosition = Vector3.Lerp(anchorPosition, headLocal, blend);
                if (Vector3.Distance(anchorPosition, headLocal) < 0.02f) moving = false;
            }
        }
    }
}

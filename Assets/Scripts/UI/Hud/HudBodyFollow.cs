using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 창이 몸을 따라가게 하는 기준(머리 위치·방향)을 계산합니다(2026-11-19, 설정 창·상태 창 공용).
    /// - 계산은 리그 루트 안 좌표로 합니다. 스틱 이동·텔레포트·스냅 회전으로 리그가 움직이면 창도 바로 같이 움직입니다.
    /// - 실제로 몸을 크게 돌리거나(기본 30도) 자리를 옮기면(기본 25cm) 그때만 천천히 다시 앞으로 옵니다.
    ///   고개를 살짝 돌리거나 누르려고 몸을 기울이는 정도로는 움직이지 않아 창을 보거나 누르기 편합니다.
    /// 사용: 매 프레임 Update 를 부르고, 창은 리그 루트의 자식으로 두어 AnchorPosition·AnchorRotation 기준으로 놓습니다.
    /// </summary>
    public sealed class HudBodyFollow
    {
        public float YawDeadZone = 30f;
        public float MoveDeadZone = 0.25f;
        public float Speed = 4f;

        private float anchorYaw;
        private Vector3 anchorPosition;
        private bool turning;
        private bool moving;
        private bool hasAnchor;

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
                return;
            }

            float blend = 1f - Mathf.Exp(-Speed * Time.deltaTime);

            if (Mathf.Abs(Mathf.DeltaAngle(anchorYaw, headYaw)) > YawDeadZone) turning = true;
            if (turning)
            {
                anchorYaw = Mathf.LerpAngle(anchorYaw, headYaw, blend);
                if (Mathf.Abs(Mathf.DeltaAngle(anchorYaw, headYaw)) < 2f) turning = false;
            }

            if (Vector3.Distance(anchorPosition, headLocal) > MoveDeadZone) moving = true;
            if (moving)
            {
                anchorPosition = Vector3.Lerp(anchorPosition, headLocal, blend);
                if (Vector3.Distance(anchorPosition, headLocal) < 0.02f) moving = false;
            }
        }
    }
}

using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 정문 자동문: 입장·퇴장 중인 손님(TestGuest)이 가까이 오면 문짝들을 옆으로 밀어 열고, 아무도 없으면 닫습니다.
    /// 문짝마다 월드 기준 이동 방향/거리를 지정합니다(왼쪽 문짝은 -X, 오른쪽 문짝은 +X 등).
    /// </summary>
    public class AutoSlidingDoor : MonoBehaviour
    {
        [System.Serializable]
        public class Leaf
        {
            public Transform leaf;
            [Tooltip("열렸을 때 이동할 월드 방향과 거리(m)")]
            public Vector3 openOffset = new Vector3(-1.9f, 0f, 0f);

            [System.NonSerialized] public Vector3 closedPosition;
        }

        public Leaf[] leaves = new Leaf[0];

        [Header("감지")]
        [Tooltip("문 중심에서 이 거리 안에 입장·퇴장 중인 손님이 있으면 엽니다.")]
        [Min(0.5f)] public float triggerRadius = 4f;
        [Min(0.05f)] public float scanInterval = 0.15f;
        [Tooltip("문 중심(비워두면 이 오브젝트 위치)")]
        public Transform centerOverride;

        [Header("속도")]
        [Tooltip("완전히 열리거나 닫히는 데 걸리는 시간(초)")]
        [Min(0.1f)] public float openDuration = 0.8f;

        private float openAmount;   // 0 = 닫힘, 1 = 열림
        private float targetAmount;
        private float nextScanTime;

        public bool IsOpen => openAmount > 0.95f;

        private Vector3 Center => centerOverride != null ? centerOverride.position : transform.position;

        private void Awake()
        {
            foreach (Leaf l in leaves)
            {
                if (l != null && l.leaf != null) l.closedPosition = l.leaf.position;
            }
        }

        private void Update()
        {
            if (Time.time >= nextScanTime)
            {
                nextScanTime = Time.time + scanInterval;
                targetAmount = AnyGuestNearby() ? 1f : 0f;
            }

            if (Mathf.Approximately(openAmount, targetAmount)) return;

            openAmount = Mathf.MoveTowards(openAmount, targetAmount, Time.deltaTime / openDuration);
            float eased = Mathf.SmoothStep(0f, 1f, openAmount);
            foreach (Leaf l in leaves)
            {
                if (l == null || l.leaf == null) continue;
                l.leaf.position = l.closedPosition + l.openOffset * eased;
            }
        }

        private bool AnyGuestNearby()
        {
            Vector3 center = Center;
            float radiusSqr = triggerRadius * triggerRadius;
            foreach (TestGuest guest in FindObjectsByType<TestGuest>(FindObjectsSortMode.None))
            {
                // 대기 중이거나 문 근처 테이블에 앉은 손님 때문에 문이 계속 열려 있지 않게 합니다.
                if (guest == null || !guest.IsUsingFrontDoor) continue;

                // 팀이 입장하는 동안에는 줄 뒤쪽 손님 차례에도 문을 닫지 않습니다.
                if (guest.KeepsFrontDoorOpen) return true;

                Vector3 delta = guest.transform.position - center;
                delta.y = 0f;
                if (delta.sqrMagnitude <= radiusSqr) return true;
            }

            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(Center, triggerRadius);
        }
    }
}

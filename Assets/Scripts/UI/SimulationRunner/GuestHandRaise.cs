using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 손님이 직원을 부를 때 한 손(오른손)을 잠깐 들어 올리는 동작입니다.
    /// 애니메이터가 자세를 정한 뒤(LateUpdate) 팔 뼈만 위로 돌려서, 앉기·식사 애니메이션과 함께 씁니다.
    /// Humanoid 아바타가 아니면 아무것도 하지 않습니다.
    /// </summary>
    public sealed class GuestHandRaise : MonoBehaviour
    {
        private const float BlendSeconds = 0.3f;

        private Animator animator;
        private Transform upperArm;
        private Transform lowerArm;
        private Transform hand;
        private float holdUntil;
        private float weight;

        /// <summary>손님에게 손 들기 동작을 seconds 동안 붙입니다. 이미 들고 있으면 시간만 늘립니다.</summary>
        public static void Raise(Component guest, float seconds)
        {
            if (guest == null) return;

            GuestHandRaise raise = guest.GetComponent<GuestHandRaise>();
            if (raise == null) raise = guest.gameObject.AddComponent<GuestHandRaise>();
            raise.holdUntil = Mathf.Max(raise.holdUntil, Time.time + Mathf.Max(0.5f, seconds));
        }

        private bool ResolveBones()
        {
            if (upperArm != null && lowerArm != null && hand != null) return true;

            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return false;

            upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            return upperArm != null && lowerArm != null && hand != null;
        }

        private void LateUpdate()
        {
            float target = Time.time < holdUntil ? 1f : 0f;
            weight = Mathf.MoveTowards(weight, target, Time.deltaTime / BlendSeconds);

            if (weight <= 0f && target <= 0f)
            {
                Destroy(this);
                return;
            }

            if (!ResolveBones()) return;

            Transform body = animator.transform;
            // 위팔: 거의 수직, 살짝 앞·바깥쪽으로. 아래팔: 곧게 위로.
            Vector3 upperTarget = (body.up * 0.9f + body.forward * 0.2f + body.right * 0.25f).normalized;
            Vector3 lowerTarget = (body.up + body.forward * 0.12f).normalized;

            Bend(upperArm, lowerArm, upperTarget);
            Bend(lowerArm, hand, lowerTarget);
        }

        private void Bend(Transform bone, Transform child, Vector3 targetDirection)
        {
            Vector3 current = child.position - bone.position;
            if (current.sqrMagnitude < 1e-6f) return;

            Vector3 desired = Vector3.Slerp(current.normalized, targetDirection, weight);
            bone.rotation = Quaternion.FromToRotation(current.normalized, desired) * bone.rotation;
        }
    }
}

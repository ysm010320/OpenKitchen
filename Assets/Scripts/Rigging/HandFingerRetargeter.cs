using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 맨손으로 추적된 손가락 관절 각도를 리깅된 아바타 손가락에 하나하나 적용합니다.
///
/// 동작 원리
/// - 추적된 뼈 위치에서 관절별 굽힘 각도를 계산합니다. (뼈 방향 규격과 무관)
/// - 시작할 때 아바타의 애니메이션으로 '편 손'과 '쥔 손' 자세를 한 번씩 만들어 보고,
///   각 마디가 어느 축으로 얼마나 접히는지 자동으로 알아냅니다.
/// - 맨손이 추적되는 동안 각 마디를 '편 자세 + 추적된 각도만큼 접기'로 덮어씁니다.
///   컨트롤러 모드이거나 추적이 끊기면 아무것도 하지 않아 기존 주먹/핀치 애니메이션이 그대로 쓰입니다.
///
/// 아바타 손가락은 마디가 2개(근위·중간)라서, 추적된 3번째 관절(끝마디)은 중간 마디에 일부 합칩니다.
/// useFingerTracking 을 끄면 기존 방식으로 돌아갑니다.
/// </summary>
[DefaultExecutionOrder(300)]
public class HandFingerRetargeter : MonoBehaviour
{
    [Tooltip("끄면 손가락 개별 추적을 쓰지 않고 기존 주먹/핀치 애니메이션만 사용합니다.")]
    public bool useFingerTracking = true;

    [Tooltip("비워 두면 같은 오브젝트의 Animator 를 씁니다. 휴머노이드 아바타여야 합니다.")]
    public Animator animator;

    [Header("튜닝")]
    [Tooltip("추적된 관절이 이 각도(도)까지 접히면 아바타 근위 마디가 완전히 접힙니다. 작을수록 덜 쥐어도 다 접힙니다.")]
    public float fullAngleProximal = 70f;
    [Tooltip("같은 기준의 중간 마디입니다. (중간 관절 + 끝 관절 일부)")]
    public float fullAngleIntermediate = 95f;
    [Tooltip("결과 접힘 정도에 곱하는 값입니다. 1이면 쥔 손 자세와 정확히 같아지고, 더 크면 더 접힙니다.")]
    public float flexScale = 1f;
    [Tooltip("아바타 마디가 애니메이션의 '완전히 쥔 각도'를 넘을 수 있는 배율입니다.")]
    public float overshoot = 1.15f;
    [Tooltip("끝마디(DIP)를 중간 마디에 합치는 비율입니다.")]
    [Range(0f, 1f)] public float distalBlend = 0.5f;
    [Tooltip("엄지를 '접는 각도'가 아니라 추적된 엄지 방향 그대로 따라가게 합니다. 엄지를 벌리고 돌리는 동작까지 반영됩니다.")]
    public bool thumbDirectionMode = true;
    [Tooltip("검지~소지도 '접는 각도'가 아니라 추적된 손가락 방향 그대로 따라가게 합니다. 손가락 사이 벌어짐까지 반영되고 손가락마다 독립적으로 움직입니다.")]
    public bool fingerDirectionMode = true;
    [Tooltip("손가락별 '완전히 접힘' 기준 각도 배율입니다. 순서: 엄지, 검지, 중지, 약지, 소지. 1보다 작으면 덜 접어도 완전히 접힙니다.")]
    public float[] fullAngleMultiplier = { 1f, 1f, 1f, 1f, 1f };
    [Tooltip("값 변화의 부드러움입니다. 클수록 빠르게 따라갑니다.")]
    public float smoothing = 25f;

    [Header("Debug")]
    public bool verboseLogging;
    public float logIntervalSeconds = 1f;

    private enum Finger { Thumb, Index, Middle, Ring, Little }

    private static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Little" };

    private sealed class JointRig
    {
        public Transform bone;
        public Quaternion openLocal = Quaternion.identity;
        public Vector3 axis = Vector3.right;
        public float closedAngle;
        public bool valid;
        public float current;
    }

    private sealed class FingerRig
    {
        public readonly JointRig proximal = new JointRig();
        public readonly JointRig intermediate = new JointRig();
        public Vector3 dirA;
        public Vector3 dirB;
    }

    private sealed class AvatarThumb
    {
        public Transform bone1;
        public Transform bone2;
        public Transform nub;
        public Transform wrist;
        public Transform indexBase;
        public Transform middleBase;
        public Transform littleBase;
        public Vector3 dirA;
        public Vector3 dirB;
        public bool valid;
    }

    private readonly FingerRig[,] rigs = new FingerRig[2, 5];
    private readonly AvatarThumb[] thumbs = new AvatarThumb[2];
    private readonly bool[] wasTracked = new bool[2];
    private bool calibrated;
    private float nextLogTime;

    private IEnumerator Start()
    {
        // 애니메이터가 첫 평가를 마칠 때까지 기다린 뒤 보정합니다.
        yield return null;
        yield return null;
        Calibrate();
    }

    private void Calibrate()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null || !animator.isHuman)
        {
            Debug.LogWarning("[HandFinger] 휴머노이드 Animator 가 없어 손가락 추적을 끕니다.");
            return;
        }

        for (int hand = 0; hand < 2; hand++)
        {
            string side = hand == 0 ? "Left" : "Right";
            for (int finger = 0; finger < 5; finger++)
            {
                var rig = new FingerRig();
                rigs[hand, finger] = rig;
                rig.proximal.bone = animator.GetBoneTransform(ParseBone(side, FingerNames[finger], "Proximal"));
                rig.intermediate.bone = animator.GetBoneTransform(ParseBone(side, FingerNames[finger], "Intermediate"));
            }
        }

        for (int hand = 0; hand < 2; hand++)
        {
            string side = hand == 0 ? "Left" : "Right";
            var thumb = new AvatarThumb
            {
                bone1 = animator.GetBoneTransform(ParseBone(side, "Thumb", "Proximal")),
                bone2 = animator.GetBoneTransform(ParseBone(side, "Thumb", "Intermediate")),
                wrist = animator.GetBoneTransform(hand == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand),
                indexBase = animator.GetBoneTransform(ParseBone(side, "Index", "Proximal")),
                middleBase = animator.GetBoneTransform(ParseBone(side, "Middle", "Proximal")),
                littleBase = animator.GetBoneTransform(ParseBone(side, "Little", "Proximal")),
            };
            if (thumb.bone2 != null && thumb.bone2.childCount > 0) thumb.nub = thumb.bone2.GetChild(0);
            thumb.valid = thumb.bone1 != null && thumb.bone2 != null && thumb.nub != null &&
                          thumb.wrist != null && thumb.indexBase != null &&
                          thumb.middleBase != null && thumb.littleBase != null;
            thumbs[hand] = thumb;
        }

        // 편 손 자세
        SetGestureParameters(0f);
        animator.Update(0f);
        ForEachJoint(joint => joint.openLocal = joint.bone.localRotation);

        // 쥔 손 자세
        SetGestureParameters(1f);
        animator.Update(0f);
        ForEachJoint(joint =>
        {
            Quaternion delta = Quaternion.Inverse(joint.openLocal) * joint.bone.localRotation;
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
            {
                angle = 360f - angle;
                axis = -axis;
            }

            joint.closedAngle = angle;
            joint.axis = axis.sqrMagnitude > 0.0001f ? axis.normalized : Vector3.right;
            joint.valid = angle > 3f;
        });

        SetGestureParameters(0f);
        animator.Update(0f);

        calibrated = true;
        Debug.Log("[HandFinger] 아바타 손가락 보정 완료. 맨손이 추적되면 손가락별로 따라갑니다.");

        if (verboseLogging)
        {
            ForEachJointNamed((label, joint) =>
                Debug.Log($"[HandFinger] {label} bone={joint.bone.name} closedAngle={joint.closedAngle:0} valid={joint.valid}"));
        }
    }

    private static HumanBodyBones ParseBone(string side, string finger, string joint)
    {
        return (HumanBodyBones)System.Enum.Parse(typeof(HumanBodyBones), side + finger + joint);
    }

    private void SetGestureParameters(float value)
    {
        animator.SetFloat("Left Grip", value);
        animator.SetFloat("Left Trigger", value);
        animator.SetFloat("Right Grip", value);
        animator.SetFloat("Right Trigger", value);
    }

    private void ForEachJoint(System.Action<JointRig> action)
    {
        for (int hand = 0; hand < 2; hand++)
        {
            for (int finger = 0; finger < 5; finger++)
            {
                FingerRig rig = rigs[hand, finger];
                if (rig.proximal.bone != null) action(rig.proximal);
                if (rig.intermediate.bone != null) action(rig.intermediate);
            }
        }
    }

    private void ForEachJointNamed(System.Action<string, JointRig> action)
    {
        for (int hand = 0; hand < 2; hand++)
        {
            for (int finger = 0; finger < 5; finger++)
            {
                FingerRig rig = rigs[hand, finger];
                string prefix = (hand == 0 ? "L" : "R") + "-" + FingerNames[finger];
                if (rig.proximal.bone != null) action(prefix + "-근위", rig.proximal);
                if (rig.intermediate.bone != null) action(prefix + "-중간", rig.intermediate);
            }
        }
    }

    private void LateUpdate()
    {
        if (!useFingerTracking || !calibrated) return;

        float blend = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
        bool shouldLog = verboseLogging && Time.time >= nextLogTime;
        if (shouldLog) nextLogTime = Time.time + logIntervalSeconds;

        for (int hand = 0; hand < 2; hand++)
        {
            bool isLeft = hand == 0;
            if (!HandTrackingBridge.TryGetBones(isLeft, out var bones, out bool isXr))
            {
                wasTracked[hand] = false;
                continue;
            }

            bool firstFrame = !wasTracked[hand];
            wasTracked[hand] = true;

            // 손바닥 기준 좌표계로 추적 손 → 아바타 손 방향 변환을 한 번만 계산합니다.
            bool haveFrame = TryGetToAvatar(hand, bones, isXr, out Quaternion toAvatar);

            for (int finger = 0; finger < 5; finger++)
            {
                if (haveFrame)
                {
                    bool done = finger == (int)Finger.Thumb
                        ? thumbDirectionMode && TryApplyThumbDirection(hand, bones, isXr, toAvatar, blend, firstFrame)
                        : fingerDirectionMode && TryApplyFingerDirection(hand, finger, bones, isXr, toAvatar, blend, firstFrame);
                    if (done)
                    {
                        if (shouldLog) Debug.Log($"[HandFinger] {(isLeft ? "L" : "R")}-{(Finger)finger} 방향 추적 적용");
                        continue;
                    }
                }

                if (!TryComputeAngles((Finger)finger, bones, isXr, out float proximalAngle, out float intermediateAngle))
                {
                    continue;
                }

                float multiplier = finger < fullAngleMultiplier.Length ? Mathf.Max(0.1f, fullAngleMultiplier[finger]) : 1f;
                FingerRig rig = rigs[hand, finger];
                Apply(rig.proximal, proximalAngle, fullAngleProximal * multiplier, blend, firstFrame);
                Apply(rig.intermediate, intermediateAngle, fullAngleIntermediate * multiplier, blend, firstFrame);

                if (shouldLog)
                {
                    Debug.Log($"[HandFinger] {(isLeft ? "L" : "R")}-{(Finger)finger} 근위={proximalAngle:0}° 중간={intermediateAngle:0}°");
                }
            }
        }
    }

    private void Apply(JointRig joint, float trackedAngle, float fullAngle, float blend, bool snap)
    {
        if (!joint.valid || joint.bone == null) return;

        // 추적된 각도를 '완전히 접힌 각도 대비 비율'로 바꿔, 아바타가 애니메이션의 쥔 자세까지 정확히 접히게 합니다.
        float fraction = Mathf.Clamp01(trackedAngle / Mathf.Max(1f, fullAngle));
        float target = Mathf.Clamp(
            fraction * joint.closedAngle * flexScale, 0f, joint.closedAngle * overshoot);
        joint.current = snap ? target : Mathf.Lerp(joint.current, target, blend);
        joint.bone.localRotation = joint.openLocal * Quaternion.AngleAxis(joint.current, joint.axis);
    }

    /// <summary>추적된 뼈에서 아바타 근위/중간 마디에 대응하는 굽힘 각도(도)를 계산합니다.</summary>
    private bool TryComputeAngles(
        Finger finger,
        IReadOnlyDictionary<OVRSkeleton.BoneId, Transform> bones,
        bool isXr,
        out float proximalAngle,
        out float intermediateAngle)
    {
        proximalAngle = 0f;
        intermediateAngle = 0f;

        OVRSkeleton.BoneId[] ids = GetBoneIds(finger, isXr);
        var points = new Vector3[ids.Length];
        bool hasTip = true;
        for (int i = 0; i < ids.Length; i++)
        {
            if (bones.TryGetValue(ids[i], out Transform bone) && bone != null)
            {
                points[i] = bone.position;
                continue;
            }

            if (i == ids.Length - 1)
            {
                // 끝 뼈(Tip)가 없으면 끝 관절 각도는 추정합니다.
                hasTip = false;
            }
            else if (i == 0 && TryGetWristPosition(bones, isXr, out Vector3 wristPosition))
            {
                // 중수골 뼈가 없으면 손목을 기준점으로 대신 씁니다.
                points[0] = wristPosition;
            }
            else
            {
                WarnMissingBone(finger, ids[i]);
                return false;
            }
        }

        if (ids.Length == 5)
        {
            // [중수골, 근위, 중간, 말단, 끝]
            float mcp = JointAngle(points[0], points[1], points[2]);
            float pip = JointAngle(points[1], points[2], points[3]);
            float dip = hasTip ? JointAngle(points[2], points[3], points[4]) : pip * 0.66f;
            proximalAngle = mcp;
            intermediateAngle = pip + dip * distalBlend;
        }
        else
        {
            // 엄지: [중수골, 근위, 말단, 끝]
            float first = JointAngle(points[0], points[1], points[2]);
            float second = hasTip ? JointAngle(points[1], points[2], points[3]) : first * 0.66f;
            proximalAngle = first;
            intermediateAngle = second;
        }

        return true;
    }

    /// <summary>
    /// 엄지는 접는 동작 외에 벌리고 돌리는 동작이 있어 각도 하나로는 표현이 안 됩니다.
    /// 손바닥 기준 좌표계에서 추적된 엄지 뼈 방향을 아바타 엄지 뼈가 그대로 바라보게 합니다.
    /// 필요한 뼈가 없으면 false 를 반환해 각도 방식으로 대신합니다.
    /// </summary>
    /// <summary>추적된 손의 방향을 아바타 손의 방향으로 옮기는 회전(손바닥 좌표계 기준)을 구합니다.</summary>
    private bool TryGetToAvatar(
        int hand,
        IReadOnlyDictionary<OVRSkeleton.BoneId, Transform> bones,
        bool isXr,
        out Quaternion toAvatar)
    {
        toAvatar = Quaternion.identity;
        AvatarThumb avatar = thumbs[hand];
        if (avatar == null || avatar.wrist == null || avatar.indexBase == null ||
            avatar.middleBase == null || avatar.littleBase == null)
        {
            return false;
        }

        OVRSkeleton.BoneId wristId = isXr ? OVRSkeleton.BoneId.XRHand_Wrist : OVRSkeleton.BoneId.Hand_WristRoot;
        OVRSkeleton.BoneId indexId = isXr ? OVRSkeleton.BoneId.XRHand_IndexProximal : OVRSkeleton.BoneId.Hand_Index1;
        OVRSkeleton.BoneId middleId = isXr ? OVRSkeleton.BoneId.XRHand_MiddleProximal : OVRSkeleton.BoneId.Hand_Middle1;
        OVRSkeleton.BoneId littleId = isXr ? OVRSkeleton.BoneId.XRHand_LittleProximal : OVRSkeleton.BoneId.Hand_Pinky1;

        if (!bones.TryGetValue(wristId, out Transform trackedWrist) ||
            !bones.TryGetValue(indexId, out Transform trackedIndex) ||
            !bones.TryGetValue(middleId, out Transform trackedMiddle) ||
            !bones.TryGetValue(littleId, out Transform trackedLittle))
        {
            return false;
        }

        if (!BuildPalmFrame(trackedWrist.position, trackedMiddle.position, trackedIndex.position,
                trackedLittle.position, out Quaternion trackedFrame) ||
            !BuildPalmFrame(avatar.wrist.position, avatar.middleBase.position, avatar.indexBase.position,
                avatar.littleBase.position, out Quaternion avatarFrame))
        {
            return false;
        }

        toAvatar = avatarFrame * Quaternion.Inverse(trackedFrame);
        return true;
    }

    /// <summary>검지~소지: 추적된 근위→중간, 중간→끝 방향을 아바타 두 마디가 그대로 바라보게 합니다.</summary>
    private bool TryApplyFingerDirection(
        int hand,
        int fingerIndex,
        IReadOnlyDictionary<OVRSkeleton.BoneId, Transform> bones,
        bool isXr,
        Quaternion toAvatar,
        float blend,
        bool snap)
    {
        FingerRig rig = rigs[hand, fingerIndex];
        Transform proximalBone = rig.proximal.bone;
        Transform intermediateBone = rig.intermediate.bone;
        if (proximalBone == null || intermediateBone == null || intermediateBone.childCount == 0) return false;
        Transform nub = intermediateBone.GetChild(0);

        OVRSkeleton.BoneId[] ids = GetBoneIds((Finger)fingerIndex, isXr); // [중수골, 근위, 중간, 말단, 끝]
        if (ids.Length < 4 ||
            !bones.TryGetValue(ids[1], out Transform proximal) ||
            !bones.TryGetValue(ids[2], out Transform intermediate) ||
            !bones.TryGetValue(ids[3], out Transform distal))
        {
            return false;
        }

        Vector3 endPosition = ids.Length > 4 && bones.TryGetValue(ids[4], out Transform tip) && tip != null
            ? tip.position
            : distal.position;

        Vector3 segmentA = intermediate.position - proximal.position;
        Vector3 segmentB = endPosition - intermediate.position;
        if (segmentA.sqrMagnitude < 1e-8f || segmentB.sqrMagnitude < 1e-8f) return false;

        Vector3 targetA = (toAvatar * segmentA).normalized;
        Vector3 targetB = (toAvatar * segmentB).normalized;

        rig.dirA = snap || rig.dirA == Vector3.zero ? targetA : Vector3.Slerp(rig.dirA, targetA, blend);
        rig.dirB = snap || rig.dirB == Vector3.zero ? targetB : Vector3.Slerp(rig.dirB, targetB, blend);

        AimBone(proximalBone, intermediateBone, rig.dirA);
        AimBone(intermediateBone, nub, rig.dirB);
        return true;
    }

    private bool TryApplyThumbDirection(
        int hand,
        IReadOnlyDictionary<OVRSkeleton.BoneId, Transform> bones,
        bool isXr,
        Quaternion toAvatar,
        float blend,
        bool snap)
    {
        AvatarThumb avatar = thumbs[hand];
        if (avatar == null || !avatar.valid) return false;

        OVRSkeleton.BoneId[] thumbIds = GetBoneIds(Finger.Thumb, isXr); // [중수골, 근위, 말단, 끝]
        if (!bones.TryGetValue(thumbIds[0], out Transform meta) ||
            !bones.TryGetValue(thumbIds[1], out Transform proximal) ||
            !bones.TryGetValue(thumbIds[2], out Transform distal))
        {
            return false;
        }

        bones.TryGetValue(thumbIds[3], out Transform tip);
        Vector3 tipPosition = tip != null ? tip.position : distal.position;

        Vector3 segmentA = proximal.position - meta.position;
        Vector3 segmentB = tipPosition - proximal.position;
        if (segmentA.sqrMagnitude < 1e-8f || segmentB.sqrMagnitude < 1e-8f) return false;

        Vector3 targetA = (toAvatar * segmentA).normalized;
        Vector3 targetB = (toAvatar * segmentB).normalized;

        avatar.dirA = snap || avatar.dirA == Vector3.zero ? targetA : Vector3.Slerp(avatar.dirA, targetA, blend);
        avatar.dirB = snap || avatar.dirB == Vector3.zero ? targetB : Vector3.Slerp(avatar.dirB, targetB, blend);

        AimBone(avatar.bone1, avatar.bone2, avatar.dirA);
        AimBone(avatar.bone2, avatar.nub, avatar.dirB);
        return true;
    }

    private static bool BuildPalmFrame(Vector3 wrist, Vector3 middle, Vector3 index, Vector3 little, out Quaternion frame)
    {
        frame = Quaternion.identity;
        Vector3 forward = middle - wrist;
        Vector3 side = index - little;
        Vector3 normal = Vector3.Cross(forward, side);
        if (forward.sqrMagnitude < 1e-8f || normal.sqrMagnitude < 1e-10f) return false;

        frame = Quaternion.LookRotation(forward.normalized, normal.normalized);
        return true;
    }

    private static void AimBone(Transform bone, Transform child, Vector3 desiredDirection)
    {
        Vector3 current = child.position - bone.position;
        if (current.sqrMagnitude < 1e-8f) return;
        bone.rotation = Quaternion.FromToRotation(current, desiredDirection) * bone.rotation;
    }

    private static bool TryGetWristPosition(
        IReadOnlyDictionary<OVRSkeleton.BoneId, Transform> bones, bool isXr, out Vector3 position)
    {
        OVRSkeleton.BoneId wristId = isXr ? OVRSkeleton.BoneId.XRHand_Wrist : OVRSkeleton.BoneId.Hand_WristRoot;
        if (bones.TryGetValue(wristId, out Transform wrist) && wrist != null)
        {
            position = wrist.position;
            return true;
        }

        position = Vector3.zero;
        return false;
    }

    private readonly HashSet<string> warnedMissing = new HashSet<string>();

    /// <summary>필요한 뼈가 없어서 그 손가락을 개별 추적하지 못할 때 한 번만 알려 줍니다.</summary>
    private void WarnMissingBone(Finger finger, OVRSkeleton.BoneId missing)
    {
        string key = finger + "/" + missing;
        if (warnedMissing.Add(key))
        {
            Debug.LogWarning($"[HandFinger] {finger} 손가락 추적에 필요한 뼈 '{missing}' 가 없어 이 손가락은 기존 주먹 애니메이션을 따릅니다.");
        }
    }

    private static float JointAngle(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 before = b - a;
        Vector3 after = c - b;
        if (before.sqrMagnitude < 1e-8f || after.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.Angle(before, after);
    }

    private static OVRSkeleton.BoneId[] GetBoneIds(Finger finger, bool isXr)
    {
        if (isXr)
        {
            switch (finger)
            {
                case Finger.Thumb:
                    return new[]
                    {
                        OVRSkeleton.BoneId.XRHand_ThumbMetacarpal, OVRSkeleton.BoneId.XRHand_ThumbProximal,
                        OVRSkeleton.BoneId.XRHand_ThumbDistal, OVRSkeleton.BoneId.XRHand_ThumbTip
                    };
                case Finger.Index:
                    return new[]
                    {
                        OVRSkeleton.BoneId.XRHand_IndexMetacarpal, OVRSkeleton.BoneId.XRHand_IndexProximal,
                        OVRSkeleton.BoneId.XRHand_IndexIntermediate, OVRSkeleton.BoneId.XRHand_IndexDistal,
                        OVRSkeleton.BoneId.XRHand_IndexTip
                    };
                case Finger.Middle:
                    return new[]
                    {
                        OVRSkeleton.BoneId.XRHand_MiddleMetacarpal, OVRSkeleton.BoneId.XRHand_MiddleProximal,
                        OVRSkeleton.BoneId.XRHand_MiddleIntermediate, OVRSkeleton.BoneId.XRHand_MiddleDistal,
                        OVRSkeleton.BoneId.XRHand_MiddleTip
                    };
                case Finger.Ring:
                    return new[]
                    {
                        OVRSkeleton.BoneId.XRHand_RingMetacarpal, OVRSkeleton.BoneId.XRHand_RingProximal,
                        OVRSkeleton.BoneId.XRHand_RingIntermediate, OVRSkeleton.BoneId.XRHand_RingDistal,
                        OVRSkeleton.BoneId.XRHand_RingTip
                    };
                default:
                    return new[]
                    {
                        OVRSkeleton.BoneId.XRHand_LittleMetacarpal, OVRSkeleton.BoneId.XRHand_LittleProximal,
                        OVRSkeleton.BoneId.XRHand_LittleIntermediate, OVRSkeleton.BoneId.XRHand_LittleDistal,
                        OVRSkeleton.BoneId.XRHand_LittleTip
                    };
            }
        }

        switch (finger)
        {
            case Finger.Thumb:
                return new[]
                {
                    OVRSkeleton.BoneId.Hand_Thumb1, OVRSkeleton.BoneId.Hand_Thumb2,
                    OVRSkeleton.BoneId.Hand_Thumb3, OVRSkeleton.BoneId.Hand_ThumbTip
                };
            case Finger.Index:
                return new[]
                {
                    OVRSkeleton.BoneId.Hand_WristRoot, OVRSkeleton.BoneId.Hand_Index1,
                    OVRSkeleton.BoneId.Hand_Index2, OVRSkeleton.BoneId.Hand_Index3,
                    OVRSkeleton.BoneId.Hand_IndexTip
                };
            case Finger.Middle:
                return new[]
                {
                    OVRSkeleton.BoneId.Hand_WristRoot, OVRSkeleton.BoneId.Hand_Middle1,
                    OVRSkeleton.BoneId.Hand_Middle2, OVRSkeleton.BoneId.Hand_Middle3,
                    OVRSkeleton.BoneId.Hand_MiddleTip
                };
            case Finger.Ring:
                return new[]
                {
                    OVRSkeleton.BoneId.Hand_WristRoot, OVRSkeleton.BoneId.Hand_Ring1,
                    OVRSkeleton.BoneId.Hand_Ring2, OVRSkeleton.BoneId.Hand_Ring3,
                    OVRSkeleton.BoneId.Hand_RingTip
                };
            default:
                return new[]
                {
                    OVRSkeleton.BoneId.Hand_Pinky0, OVRSkeleton.BoneId.Hand_Pinky1,
                    OVRSkeleton.BoneId.Hand_Pinky2, OVRSkeleton.BoneId.Hand_Pinky3,
                    OVRSkeleton.BoneId.Hand_PinkyTip
                };
        }
    }
}

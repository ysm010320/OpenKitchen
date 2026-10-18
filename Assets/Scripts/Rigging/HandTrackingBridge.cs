using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 맨손(핸드 트래킹) 입력을 컨트롤러 입력과 같은 형태(grip / pinch, 0~1)로 제공합니다.
///
/// - 핀치(trigger 대응): OVRHand 의 검지 핀치 강도
/// - 주먹(grip 대응): 중지·약지·소지의 끝마디가 손목 쪽으로 접힌 정도를 뼈 위치로 계산
/// - 컨트롤러를 들고 있으면 OVRHand 가 추적되지 않으므로 자동으로 컨트롤러 입력이 쓰입니다.
///
/// useHandTracking 을 끄면 이 컴포넌트는 아무 값도 내보내지 않아 기존 컨트롤러 방식만 동작합니다.
/// </summary>
[DefaultExecutionOrder(100)]
public class HandTrackingBridge : MonoBehaviour
{
    public static HandTrackingBridge Instance { get; private set; }

    [Tooltip("끄면 맨손 입력을 쓰지 않고 기존 컨트롤러 방식으로만 동작합니다.")]
    public bool useHandTracking = true;

    [Tooltip("컨트롤러를 손에 쥐고 있으면 그 손의 맨손 입력을 끄고 컨트롤러 입력만 씁니다.")]
    public bool ignoreWhenControllerInHand = true;

    [Tooltip("손 추적이 순간적으로 끊겨도 이 시간(초) 동안은 마지막 값을 유지합니다.")]
    public float trackingGraceSeconds = 0.2f;

    [Header("추적 대상 (씬에서 연결)")]
    public OVRHand leftHand;
    public OVRHand rightHand;
    public OVRSkeleton leftSkeleton;
    public OVRSkeleton rightSkeleton;

    [Header("주먹 판정 (실제 기기에서 튜닝)")]
    [Tooltip("손을 폈을 때 '끝마디-손목 거리 / 시작마디-손목 거리' 비율입니다.")]
    public float openRatio = 1.6f;
    [Tooltip("주먹을 쥐었을 때의 같은 비율입니다.")]
    public float closedRatio = 0.9f;
    [Tooltip("켜면 지금까지 가장 꽉 쥐었던 손 모양을 '완전한 주먹'으로 보고 기준을 자동으로 맞춥니다.")]
    public bool autoCalibrateClosed = true;
    [Tooltip("자동 보정 시 가장 접힌 비율에 더하는 여유값입니다. 클수록 덜 쥐어도 grip 이 1이 됩니다.")]
    public float autoClosedMargin = 0.08f;
    [Tooltip("값 변화의 부드러움입니다. 클수록 빠르게 따라갑니다.")]
    public float smoothing = 15f;
    [Range(0f, 1f)] public float gripPressThreshold = 0.7f;
    [Range(0f, 1f)] public float gripReleaseThreshold = 0.5f;

    [Header("Debug")]
    public bool verboseLogging;
    public float logIntervalSeconds = 1f;

    private sealed class HandState
    {
        public bool tracked;
        public float grip;
        public float pinch;
        public bool gripPressed;
        public float lastTrackedTime = -100f;
        public float lastRatio;
        public float minRatio = 99f;
        public float closedEffective;
        public Dictionary<OVRSkeleton.BoneId, Transform> bones =
            new Dictionary<OVRSkeleton.BoneId, Transform>();
        public int skeletonVersion = -1;
    }

    // 프로젝트의 Hand Skeleton Version 설정에 따라 뼈 ID 규격이 다릅니다. 둘 다 지원합니다.
    private static readonly (OVRSkeleton.BoneId baseBone, OVRSkeleton.BoneId endBone)[] OvrFingerBones =
    {
        (OVRSkeleton.BoneId.Hand_Middle1, OVRSkeleton.BoneId.Hand_Middle3),
        (OVRSkeleton.BoneId.Hand_Ring1, OVRSkeleton.BoneId.Hand_Ring3),
        (OVRSkeleton.BoneId.Hand_Pinky1, OVRSkeleton.BoneId.Hand_Pinky3),
    };

    private static readonly (OVRSkeleton.BoneId baseBone, OVRSkeleton.BoneId endBone)[] XrFingerBones =
    {
        (OVRSkeleton.BoneId.XRHand_MiddleProximal, OVRSkeleton.BoneId.XRHand_MiddleDistal),
        (OVRSkeleton.BoneId.XRHand_RingProximal, OVRSkeleton.BoneId.XRHand_RingDistal),
        (OVRSkeleton.BoneId.XRHand_LittleProximal, OVRSkeleton.BoneId.XRHand_LittleDistal),
    };

    private readonly HandState left = new HandState();
    private readonly HandState right = new HandState();
    private float nextLogTime;

    private void OnEnable()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!useHandTracking)
        {
            left.tracked = false;
            right.tracked = false;
            left.gripPressed = false;
            right.gripPressed = false;
            return;
        }

        float dt = Time.deltaTime;
        UpdateHand(left, leftHand, leftSkeleton, true, dt);
        UpdateHand(right, rightHand, rightSkeleton, false, dt);

        if (verboseLogging && Time.time >= nextLogTime)
        {
            nextLogTime = Time.time + logIntervalSeconds;
            Debug.Log(
                $"[HandTracking] L tracked={left.tracked} grip={left.grip:0.00} pinch={left.pinch:0.00} " +
                $"ratio={left.lastRatio:0.00} (가장 접힘 {left.minRatio:0.00}, 기준 {left.closedEffective:0.00}) | " +
                $"R tracked={right.tracked} grip={right.grip:0.00} pinch={right.pinch:0.00} " +
                $"ratio={right.lastRatio:0.00} (가장 접힘 {right.minRatio:0.00}, 기준 {right.closedEffective:0.00})");
        }
    }

    private void UpdateHand(HandState state, OVRHand hand, OVRSkeleton skeleton, bool isLeft, float dt)
    {
        bool rawTracked = hand != null && hand.IsTracked && hand.IsDataValid;
        bool controllerInHand = false;

        // 컨트롤러를 손에 쥐고 있으면 맨손 입력은 쓰지 않습니다. (컨트롤러 우선)
        if (rawTracked && ignoreWhenControllerInHand)
        {
            var handSide = isLeft ? OVRInput.Hand.HandLeft : OVRInput.Hand.HandRight;
            if (OVRInput.GetControllerIsInHandState(handSide) == OVRInput.ControllerInHandState.ControllerInHand)
            {
                rawTracked = false;
                controllerInHand = true;
            }
        }

        if (rawTracked) state.lastTrackedTime = Time.time;

        // 추적이 순간적으로 끊겨도(손이 빠르게 움직이거나 잠깐 가려질 때) 잠시는 마지막 값을 유지합니다.
        // 레이와 손가락이 깜빡이거나 끊기는 것을 막습니다.
        if (!rawTracked && !controllerInHand && state.tracked &&
            Time.time - state.lastTrackedTime <= trackingGraceSeconds)
        {
            return;
        }

        bool tracked = rawTracked;
        state.tracked = tracked;

        if (!tracked)
        {
            state.grip = 0f;
            state.pinch = 0f;
            state.gripPressed = false;
            return;
        }

        float blend = 1f - Mathf.Exp(-smoothing * dt);

        float targetPinch = hand.GetFingerPinchStrength(OVRHand.HandFinger.Index);
        state.pinch = Mathf.Lerp(state.pinch, targetPinch, blend);

        float targetGrip = ComputeGrip(state, skeleton);
        if (targetGrip >= 0f)
        {
            state.grip = Mathf.Lerp(state.grip, targetGrip, blend);
        }

        if (state.gripPressed)
        {
            if (state.grip <= gripReleaseThreshold) state.gripPressed = false;
        }
        else if (state.grip >= gripPressThreshold)
        {
            state.gripPressed = true;
        }
    }

    /// <summary>스켈레톤의 뼈 Transform 목록을 갱신합니다. 사용할 수 없으면 false.</summary>
    private static bool RefreshBones(HandState state, OVRSkeleton skeleton)
    {
        if (skeleton == null || !skeleton.IsInitialized || !skeleton.IsDataValid)
        {
            return false;
        }

        if (state.skeletonVersion != skeleton.SkeletonChangedCount || state.bones.Count == 0)
        {
            state.bones.Clear();
            foreach (OVRBone bone in skeleton.Bones)
            {
                if (bone != null && bone.Transform != null)
                {
                    state.bones[bone.Id] = bone.Transform;
                }
            }
            state.skeletonVersion = skeleton.SkeletonChangedCount;
        }

        return state.bones.Count > 0;
    }

    /// <summary>
    /// 해당 손이 맨손으로 추적 중이면 뼈 Transform 목록을 돌려줍니다.
    /// isXrSkeleton 이 true 면 XRHand_* 뼈 ID, false 면 Hand_* 뼈 ID 규격입니다.
    /// </summary>
    public static bool TryGetBones(
        bool isLeft,
        out IReadOnlyDictionary<OVRSkeleton.BoneId, Transform> bones,
        out bool isXrSkeleton)
    {
        bones = null;
        isXrSkeleton = false;

        HandTrackingBridge bridge = Instance;
        if (bridge == null || !bridge.useHandTracking) return false;

        HandState state = isLeft ? bridge.left : bridge.right;
        if (!state.tracked) return false;

        OVRSkeleton skeleton = isLeft ? bridge.leftSkeleton : bridge.rightSkeleton;
        if (!RefreshBones(state, skeleton)) return false;

        bones = state.bones;
        isXrSkeleton = state.bones.ContainsKey(OVRSkeleton.BoneId.XRHand_Wrist);
        return true;
    }

    /// <summary>주먹 정도 0~1. 뼈 정보를 아직 못 구했으면 -1 을 반환합니다.</summary>
    private float ComputeGrip(HandState state, OVRSkeleton skeleton)
    {
        if (!RefreshBones(state, skeleton))
        {
            return -1f;
        }

        var fingerBones = OvrFingerBones;
        if (!state.bones.TryGetValue(OVRSkeleton.BoneId.Hand_WristRoot, out Transform wrist))
        {
            fingerBones = XrFingerBones;
            if (!state.bones.TryGetValue(OVRSkeleton.BoneId.XRHand_Wrist, out wrist))
            {
                return -1f;
            }
        }

        float sum = 0f;
        int count = 0;
        foreach (var finger in fingerBones)
        {
            if (!state.bones.TryGetValue(finger.baseBone, out Transform baseTransform) ||
                !state.bones.TryGetValue(finger.endBone, out Transform endTransform))
            {
                continue;
            }

            float baseDistance = Vector3.Distance(baseTransform.position, wrist.position);
            if (baseDistance < 0.001f) continue;

            sum += Vector3.Distance(endTransform.position, wrist.position) / baseDistance;
            count++;
        }

        if (count == 0) return -1f;

        float ratio = sum / count;
        state.lastRatio = ratio;

        // 사용자가 실제로 쥐어 본 가장 접힌 비율을 기억해 '완전히 쥔 상태'의 기준을 자동으로 맞춥니다.
        // 손 크기나 손가락 길이가 달라도 주먹을 꽉 쥐면 grip 이 1에 닿습니다.
        if (autoCalibrateClosed)
        {
            state.minRatio = Mathf.Min(state.minRatio, ratio);
            float adaptiveClosed = state.minRatio + autoClosedMargin;
            state.closedEffective = Mathf.Clamp(
                Mathf.Max(closedRatio, adaptiveClosed), closedRatio, openRatio - 0.25f);
        }
        else
        {
            state.closedEffective = closedRatio;
        }

        return Mathf.InverseLerp(openRatio, state.closedEffective, ratio);
    }

    /// <summary>해당 손이 지금 맨손으로 추적 중이면 true 와 함께 grip / pinch 값을 돌려줍니다.</summary>
    public static bool TryGet(bool isLeft, out float grip, out float pinch)
    {
        grip = 0f;
        pinch = 0f;

        HandTrackingBridge bridge = Instance;
        if (bridge == null || !bridge.useHandTracking) return false;

        HandState state = isLeft ? bridge.left : bridge.right;
        if (!state.tracked) return false;

        grip = state.grip;
        pinch = state.pinch;
        return true;
    }

    /// <summary>
    /// Meta 가 계산한 포인터 포즈(원거리 상호작용용으로 안정화된 레이)를 돌려줍니다.
    /// 맨손이 추적 중이고 포즈가 유효할 때만 true 입니다.
    /// </summary>
    public static bool TryGetPointerPose(bool isLeft, out Vector3 origin, out Vector3 direction)
    {
        origin = Vector3.zero;
        direction = Vector3.forward;

        HandTrackingBridge bridge = Instance;
        if (bridge == null || !bridge.useHandTracking) return false;

        HandState state = isLeft ? bridge.left : bridge.right;
        OVRHand hand = isLeft ? bridge.leftHand : bridge.rightHand;
        if (!state.tracked || hand == null || !hand.IsPointerPoseValid || hand.PointerPose == null) return false;

        origin = hand.PointerPose.position;
        direction = hand.PointerPose.forward;
        return true;
    }

    /// <summary>맨손 추적 중이고 주먹을 쥔 상태면 true (그립 버튼 대용).</summary>
    public static bool IsGripPressed(bool isLeft)
    {
        HandTrackingBridge bridge = Instance;
        if (bridge == null || !bridge.useHandTracking) return false;

        HandState state = isLeft ? bridge.left : bridge.right;
        return state.tracked && state.gripPressed;
    }
}

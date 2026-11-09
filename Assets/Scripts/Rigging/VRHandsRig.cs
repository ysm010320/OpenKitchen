using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 양손이 한 메시로 된 VR 손 모델을 컨트롤러 또는 맨손 추적에 맞춰 움직입니다.
///
/// - 맨손: 추적된 관절의 위치를 그대로 따라갑니다.
/// - 컨트롤러: 손목은 컨트롤러를 따라가고, 손가락은 Grip/Trigger 값만큼 접습니다.
/// 뼈의 좌우 축 방향이 달라도 위치만으로 계산하므로 왼손, 오른손에 같은 코드를 씁니다.
/// </summary>
[DefaultExecutionOrder(300)]
public class VRHandsRig : MonoBehaviour
{
    private static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
    private const int ThumbIndex = 0;
    private const int TriggerFingerIndex = 1;
    private const float MinArmLength = 0.005f;

    private static readonly OVRSkeleton.BoneId[][] OvrChains =
    {
        new[] { OVRSkeleton.BoneId.Hand_Thumb1, OVRSkeleton.BoneId.Hand_Thumb2, OVRSkeleton.BoneId.Hand_Thumb3, OVRSkeleton.BoneId.Hand_ThumbTip },
        new[] { OVRSkeleton.BoneId.Hand_Index1, OVRSkeleton.BoneId.Hand_Index2, OVRSkeleton.BoneId.Hand_Index3, OVRSkeleton.BoneId.Hand_IndexTip },
        new[] { OVRSkeleton.BoneId.Hand_Middle1, OVRSkeleton.BoneId.Hand_Middle2, OVRSkeleton.BoneId.Hand_Middle3, OVRSkeleton.BoneId.Hand_MiddleTip },
        new[] { OVRSkeleton.BoneId.Hand_Ring1, OVRSkeleton.BoneId.Hand_Ring2, OVRSkeleton.BoneId.Hand_Ring3, OVRSkeleton.BoneId.Hand_RingTip },
        new[] { OVRSkeleton.BoneId.Hand_Pinky1, OVRSkeleton.BoneId.Hand_Pinky2, OVRSkeleton.BoneId.Hand_Pinky3, OVRSkeleton.BoneId.Hand_PinkyTip },
    };

    private static readonly OVRSkeleton.BoneId[][] XrChains =
    {
        new[] { OVRSkeleton.BoneId.XRHand_ThumbMetacarpal, OVRSkeleton.BoneId.XRHand_ThumbProximal, OVRSkeleton.BoneId.XRHand_ThumbDistal, OVRSkeleton.BoneId.XRHand_ThumbTip },
        new[] { OVRSkeleton.BoneId.XRHand_IndexProximal, OVRSkeleton.BoneId.XRHand_IndexIntermediate, OVRSkeleton.BoneId.XRHand_IndexDistal, OVRSkeleton.BoneId.XRHand_IndexTip },
        new[] { OVRSkeleton.BoneId.XRHand_MiddleProximal, OVRSkeleton.BoneId.XRHand_MiddleIntermediate, OVRSkeleton.BoneId.XRHand_MiddleDistal, OVRSkeleton.BoneId.XRHand_MiddleTip },
        new[] { OVRSkeleton.BoneId.XRHand_RingProximal, OVRSkeleton.BoneId.XRHand_RingIntermediate, OVRSkeleton.BoneId.XRHand_RingDistal, OVRSkeleton.BoneId.XRHand_RingTip },
        new[] { OVRSkeleton.BoneId.XRHand_LittleProximal, OVRSkeleton.BoneId.XRHand_LittleIntermediate, OVRSkeleton.BoneId.XRHand_LittleDistal, OVRSkeleton.BoneId.XRHand_LittleTip },
    };

    private readonly Vector3[][] trackedPositions =
    {
        new Vector3[4], new Vector3[4], new Vector3[4], new Vector3[4], new Vector3[4]
    };

    [Header("컨트롤러 앵커")]
    public Transform leftController;
    public Transform rightController;

    [Header("컨트롤러 입력")]
    public InputActionProperty leftPinch;
    public InputActionProperty leftGrip;
    public InputActionProperty rightPinch;
    public InputActionProperty rightGrip;

    [Header("컨트롤러 기준 손목 위치·각도 보정")]
    public Vector3 leftPositionOffset = new Vector3(0f, -0.02f, -0.1f);
    public Vector3 rightPositionOffset = new Vector3(0f, -0.02f, -0.1f);
    public Vector3 leftRotationOffset;
    public Vector3 rightRotationOffset;

    [Header("맨손 추적 추가 보정")]
    public Vector3 leftHandTrackingPosition;
    public Vector3 rightHandTrackingPosition;
    public Vector3 leftHandTrackingRotation;
    public Vector3 rightHandTrackingRotation;

    [Header("손목")]
    [Tooltip("손 모델의 손목 뒤쪽 길이(m)입니다. 모델 원래 길이는 약 0.057이고, 작을수록 소매 안으로 접혀 들어갑니다.")]
    public float armLength = 0.02f;

    [Header("손가락 접힘 (근위, 중간, 끝 마디 각도)")]
    public Vector3 fingerCurlAngles = new Vector3(60f, 85f, 55f);
    public Vector3 thumbCurlAngles = new Vector3(15f, 35f, 30f);
    [Range(0f, 1f)] public float relaxedCurl = 0.1f;
    [Tooltip("컨트롤러 입력에 손가락이 따라가는 속도입니다. 클수록 빠릅니다.")]
    public float curlSmoothing = 20f;

    [Tooltip("켜면 PC 모드(XR 꺼짐)에서 손을 숨깁니다.")]
    public bool hideInDesktopMode = true;

    private sealed class Joint
    {
        public Transform bone;
        public Transform child;
        public Quaternion restLocal;
    }

    private sealed class Finger
    {
        public readonly Joint[] joints = new Joint[3];
        public Vector3 foldAxisInWrist;
    }

    private sealed class Hand
    {
        public bool isLeft;
        public Transform arm;
        public Vector3 armRestPosition;
        public Transform wrist;
        public Vector3 wristLocalPosition;
        public Quaternion wristLocalRotation;
        public Quaternion basisInWrist;
        public readonly Finger[] fingers = new Finger[5];
        public float grip;
        public float trigger;
    }

    private Hand left;
    private Hand right;
    private Transform skeletonRoot;
    private Vector3 skeletonRootRest;
    private Renderer[] cachedRenderers;
    private bool? renderersVisible;

    private void Awake()
    {
        Prepare();
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
    }

    private void OnEnable()
    {
        leftPinch.action?.Enable();
        leftGrip.action?.Enable();
        rightPinch.action?.Enable();
        rightGrip.action?.Enable();
    }

    /// <summary>뼈를 찾고 기본 자세를 기록합니다. 모델이 기본 자세일 때 호출해야 합니다.</summary>
    public bool Prepare()
    {
        if (left != null && right != null) return true;

        Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            bones[t.name] = t;

        left = BuildHand(bones, true);
        right = BuildHand(bones, false);
        if (bones.TryGetValue("Root", out skeletonRoot))
            skeletonRootRest = skeletonRoot.position;

        if (left != null && right != null) return true;

        Debug.LogWarning("[VRHandsRig] 손 모델의 뼈를 찾지 못했습니다.");
        return false;
    }

    private static Hand BuildHand(Dictionary<string, Transform> bones, bool isLeft)
    {
        string side = isLeft ? "Left" : "Right";
        if (!bones.TryGetValue("J_" + side, out Transform arm) ||
            !bones.TryGetValue("J_" + side + "_Hand", out Transform wrist) ||
            !bones.TryGetValue("J_" + side + "_HandMiddle1", out Transform middle) ||
            !bones.TryGetValue("J_" + side + "_HandIndex1", out Transform index) ||
            !bones.TryGetValue("J_" + side + "_HandPinky1", out Transform pinky))
        {
            return null;
        }

        Vector3 forward = wrist.InverseTransformDirection(middle.position - wrist.position);
        Vector3 across = wrist.InverseTransformDirection(index.position - pinky.position);
        Vector3 palm = Vector3.Cross(forward, across).normalized * (isLeft ? -1f : 1f);

        Hand hand = new Hand
        {
            isLeft = isLeft,
            arm = arm,
            armRestPosition = arm.position,
            wrist = wrist,
            wristLocalPosition = wrist.localPosition,
            wristLocalRotation = wrist.localRotation,
            basisInWrist = HandBasis(forward, across)
        };

        for (int f = 0; f < FingerNames.Length; f++)
        {
            Finger finger = new Finger();
            for (int j = 0; j < finger.joints.Length; j++)
            {
                string prefix = "J_" + side + "_Hand" + FingerNames[f];
                if (!bones.TryGetValue(prefix + (j + 1), out Transform bone) ||
                    !bones.TryGetValue(prefix + (j + 2), out Transform child))
                {
                    return null;
                }

                finger.joints[j] = new Joint { bone = bone, child = child, restLocal = bone.localRotation };
            }

            Vector3 direction = wrist.InverseTransformDirection(
                finger.joints[0].child.position - finger.joints[0].bone.position);
            finger.foldAxisInWrist = Vector3.Cross(direction, palm).normalized;
            hand.fingers[f] = finger;
        }

        return hand;
    }

    private static Quaternion HandBasis(Vector3 forward, Vector3 across)
    {
        return Quaternion.LookRotation(forward, Vector3.Cross(forward, across));
    }

    private void LateUpdate()
    {
        if (left == null || right == null) return;

        UpdateDesktopVisibility();
        UpdateHand(left, leftPinch, leftGrip);
        UpdateHand(right, rightPinch, rightGrip);
        SyncRootToHands();
    }

    /// <summary>
    /// 손목 끝 일부 정점이 Root 뼈에도 약하게 묶여 있어, Root가 원점에 남으면
    /// 손이 멀어질수록 팔이 원점 쪽으로 끌립니다. Root를 양손 이동량의 평균만큼 옮깁니다.
    /// </summary>
    public void SyncRootToHands()
    {
        if (left == null || right == null || skeletonRoot == null) return;

        Vector3 leftPosition = left.arm.position;
        Quaternion leftRotation = left.arm.rotation;
        Vector3 rightPosition = right.arm.position;
        Quaternion rightRotation = right.arm.rotation;

        skeletonRoot.position = skeletonRootRest +
            ((leftPosition - left.armRestPosition) + (rightPosition - right.armRestPosition)) * 0.5f;

        left.arm.SetPositionAndRotation(leftPosition, leftRotation);
        right.arm.SetPositionAndRotation(rightPosition, rightRotation);
    }

    private void UpdateHand(Hand hand, InputActionProperty pinch, InputActionProperty grip)
    {
        if (HandTrackingBridge.TryGetBones(hand.isLeft, out var bones, out bool isXr) &&
            ApplyTrackedPose(hand.isLeft, bones, isXr))
        {
            return;
        }

        float blend = 1f - Mathf.Exp(-curlSmoothing * Time.deltaTime);
        hand.grip = Mathf.Lerp(hand.grip, ReadValue(grip), blend);
        hand.trigger = Mathf.Lerp(hand.trigger, ReadValue(pinch), blend);
        ApplyControllerPose(hand.isLeft, hand.grip, hand.trigger);
    }

    private static float ReadValue(InputActionProperty property)
    {
        return property.action != null ? property.action.ReadValue<float>() : 0f;
    }

    /// <summary>손을 컨트롤러 위치에 두고 Grip/Trigger(0~1)만큼 손가락을 접습니다.</summary>
    public void ApplyControllerPose(bool isLeft, float grip, float trigger)
    {
        Hand hand = isLeft ? left : right;
        Transform controller = isLeft ? leftController : rightController;
        if (hand == null || controller == null) return;

        Vector3 positionOffset = isLeft ? leftPositionOffset : rightPositionOffset;
        Vector3 rotationOffset = isLeft ? leftRotationOffset : rightRotationOffset;

        // 컨트롤러를 쥐면 손가락은 앞(+Z), 소지에서 검지 방향은 위(+Y)를 향합니다.
        Quaternion heldBasis = HandBasis(Vector3.forward, Vector3.up);
        PlaceWrist(
            hand,
            controller.TransformPoint(positionOffset),
            controller.rotation * Quaternion.Euler(rotationOffset) * heldBasis * Quaternion.Inverse(hand.basisInWrist));

        for (int f = 0; f < hand.fingers.Length; f++)
        {
            float value = f == ThumbIndex ? Mathf.Max(grip, trigger * 0.5f)
                : f == TriggerFingerIndex ? trigger
                : grip;
            CurlFinger(hand, hand.fingers[f], f == ThumbIndex ? thumbCurlAngles : fingerCurlAngles,
                Mathf.Lerp(relaxedCurl, 1f, Mathf.Clamp01(value)));
        }
    }

    private static void CurlFinger(Hand hand, Finger finger, Vector3 angles, float amount)
    {
        Vector3 axis = hand.wrist.TransformDirection(finger.foldAxisInWrist);
        for (int j = 0; j < finger.joints.Length; j++)
        {
            Joint joint = finger.joints[j];
            joint.bone.localRotation = joint.restLocal;
            joint.bone.rotation = Quaternion.AngleAxis(angles[j] * amount, axis) * joint.bone.rotation;
        }
    }

    /// <summary>손을 추적된 관절 위치에 맞춥니다. 필요한 관절이 없으면 false.</summary>
    public bool ApplyTrackedPose(bool isLeft, IReadOnlyDictionary<OVRSkeleton.BoneId, Transform> bones, bool isXr)
    {
        Hand hand = isLeft ? left : right;
        if (hand == null || bones == null) return false;

        if (!bones.TryGetValue(isXr ? OVRSkeleton.BoneId.XRHand_Wrist : OVRSkeleton.BoneId.Hand_WristRoot, out Transform wrist) ||
            !bones.TryGetValue(isXr ? OVRSkeleton.BoneId.XRHand_MiddleProximal : OVRSkeleton.BoneId.Hand_Middle1, out Transform middle) ||
            !bones.TryGetValue(isXr ? OVRSkeleton.BoneId.XRHand_IndexProximal : OVRSkeleton.BoneId.Hand_Index1, out Transform index) ||
            !bones.TryGetValue(isXr ? OVRSkeleton.BoneId.XRHand_LittleProximal : OVRSkeleton.BoneId.Hand_Pinky1, out Transform pinky))
        {
            return false;
        }

        OVRSkeleton.BoneId[][] chains = isXr ? XrChains : OvrChains;
        for (int f = 0; f < chains.Length; f++)
        {
            for (int j = 0; j < chains[f].Length; j++)
            {
                if (!bones.TryGetValue(chains[f][j], out Transform joint)) return false;
                trackedPositions[f][j] = joint.position;
            }
        }

        ApplyTrackedJoints(isLeft, wrist.position, middle.position, index.position, pinky.position, trackedPositions);
        return true;
    }

    /// <summary>손목과 손가락 관절 위치(손가락 5개 × 관절 4개)에 손 모델을 맞춥니다.</summary>
    public void ApplyTrackedJoints(bool isLeft, Vector3 wrist, Vector3 middle, Vector3 index, Vector3 pinky, Vector3[][] fingerJoints)
    {
        Hand hand = isLeft ? left : right;
        if (hand == null) return;

        Vector3 positionOffset = isLeft ? leftHandTrackingPosition : rightHandTrackingPosition;
        Vector3 rotationOffset = isLeft ? leftHandTrackingRotation : rightHandTrackingRotation;
        Quaternion trackedBasis = HandBasis(middle - wrist, index - pinky);
        PlaceWrist(
            hand,
            wrist + trackedBasis * positionOffset,
            trackedBasis * Quaternion.Euler(rotationOffset) * Quaternion.Inverse(hand.basisInWrist));

        for (int f = 0; f < hand.fingers.Length; f++)
        {
            for (int j = 0; j < hand.fingers[f].joints.Length; j++)
            {
                // 부모 마디부터 차례로 추적된 방향을 향하게 돌립니다.
                Joint joint = hand.fingers[f].joints[j];
                joint.bone.localRotation = joint.restLocal;
                Vector3 current = joint.child.position - joint.bone.position;
                joint.bone.rotation = Quaternion.FromToRotation(current, fingerJoints[f][j + 1] - fingerJoints[f][j]) * joint.bone.rotation;
            }
        }
    }

    private void PlaceWrist(Hand hand, Vector3 position, Quaternion rotation)
    {
        // 손목 뒤쪽 뼈까지의 거리로 짧은 손목 메시의 길이를 정합니다.
        Vector3 wristLocal = hand.wristLocalPosition.normalized * Mathf.Max(armLength, MinArmLength);
        hand.wrist.localPosition = wristLocal;

        Quaternion armRotation = rotation * Quaternion.Inverse(hand.wristLocalRotation);
        hand.arm.rotation = armRotation;
        hand.arm.position = position - armRotation * Vector3.Scale(wristLocal, hand.arm.lossyScale);
    }

    private void UpdateDesktopVisibility()
    {
        if (cachedRenderers == null) return;

        bool visible = !hideInDesktopMode || UnityEngine.XR.XRSettings.isDeviceActive;
        if (renderersVisible == visible) return;

        renderersVisible = visible;
        foreach (Renderer r in cachedRenderers)
        {
            if (r != null) r.enabled = visible;
        }
    }
}

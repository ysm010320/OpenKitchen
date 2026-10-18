using UnityEngine;

public class Rigging : MonoBehaviour
{
    public Transform leftHandIK;
    public Transform rightHandIK;
    public Transform headIK;

    public Transform leftHandController;
    public Transform rightHandController;
    public Transform hmd;

    public Vector3[] leftOffset; // 0 : Position , 1 : Rotation
    public Vector3[] rightOffset;
    public Vector3[] headOffset;

    [Header("맨손(핸드 트래킹) 보정 - 맨손 추적 중에만 추가로 적용됩니다.")]
    [Tooltip("손목 기준 자세가 컨트롤러와 달라 손이 틀어져 보이면 이 값으로 맞춥니다. (오일러 각도)")]
    public Vector3 leftHandTrackingRotation;
    public Vector3 rightHandTrackingRotation;
    public Vector3 leftHandTrackingPosition;
    public Vector3 rightHandTrackingPosition;

    public float smoothValue = 0.1f;
    public float modelHight = 1.67f;

    private static readonly Vector3[] DefaultOffset =
    {
        Vector3.zero,
        Vector3.zero
    };

    private void Awake()
    {
        leftOffset = EnsureOffset(leftOffset);
        rightOffset = EnsureOffset(rightOffset);
        headOffset = EnsureOffset(headOffset);

    }

    // Unity 애니메이션 후처리 단계에서 호출 (VR 리깅 매뉴얼 기준)
    private void LateUpdate()
    {
        MappingHandTransform(leftHandIK, leftHandController, true);
        MappingHandTransform(rightHandIK, rightHandController, false);
        MappingBodyTransform(hmd);
        MappingHeadTransform(headIK, hmd);
    }

    private void MappingHandTransform(Transform ik, Transform controller, bool isLeft)
    {
        if (ik == null || controller == null) return;

        var offset = isLeft ? leftOffset : rightOffset;

        // 맨손이 추적 중이면 보정값을 추가로 적용합니다. 보정값이 0이면 컨트롤러와 동일하게 동작합니다.
        bool handTracked = HandTrackingBridge.TryGet(isLeft, out _, out _);
        Vector3 extraPosition = handTracked
            ? (isLeft ? leftHandTrackingPosition : rightHandTrackingPosition)
            : Vector3.zero;
        Quaternion extraRotation = handTracked
            ? Quaternion.Euler(isLeft ? leftHandTrackingRotation : rightHandTrackingRotation)
            : Quaternion.identity;

        ik.position = controller.TransformPoint(offset[0] + extraPosition);
        ik.rotation = controller.rotation * extraRotation * Quaternion.Euler(offset[1]);
    }

    private void MappingBodyTransform(Transform hmdTransform)
    {
        if (hmdTransform == null) return;

        this.transform.position = new Vector3(
            hmdTransform.position.x,
            hmdTransform.position.y - modelHight,
            hmdTransform.position.z
        );

        float yaw = hmdTransform.eulerAngles.y;
        var targetRotation = new Vector3(this.transform.eulerAngles.x, yaw, this.transform.eulerAngles.z);
        this.transform.rotation = Quaternion.Lerp(this.transform.rotation, Quaternion.Euler(targetRotation), smoothValue);
    }


    private void MappingHeadTransform(Transform ik, Transform hmd)
    {
        if (ik == null || hmd == null) return;

        ik.position = hmd.TransformPoint(headOffset[0]);
        ik.rotation = hmd.rotation * Quaternion.Euler(headOffset[1]);
    }

    private static Vector3[] EnsureOffset(Vector3[] offset)
    {
        if (offset != null && offset.Length >= 2)
        {
            return offset;
        }

        return (Vector3[])DefaultOffset.Clone();
    }

}

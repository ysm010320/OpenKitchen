using UnityEngine;

// 실제 손이 패스스루 윈도우 영역(Passthrough Window) 안으로 들어오면,
// 그 손에 해당하는 리깅된 아바타 손 뼈대를 스케일 0으로 접어 숨긴다.
[DefaultExecutionOrder(15000)]
public class PassthroughHandHider : MonoBehaviour
{
    [Header("Passthrough Window 영역")]
    public Transform passthroughWindow;
    public Vector3 zoneSize = new Vector3(1f, 1f, 0.5f);

    [Header("실제 손 위치 (컨트롤러 앵커)")]
    public Transform leftHandTrackedPoint;
    public Transform rightHandTrackedPoint;

    [Header("리깅된 아바타 손 뼈대")]
    public Transform leftHandBone;
    public Transform rightHandBone;

    [Header("Debug")]
    public bool verboseLogging = true;
    public float logIntervalSeconds = 1f;

    private Vector3 _leftHandOriginalScale = Vector3.one;
    private Vector3 _rightHandOriginalScale = Vector3.one;
    private bool _leftHidden;
    private bool _rightHidden;
    private bool _initialized;
    private float _nextLogTime;

    private static string NameOf(Transform t)
    {
        return t != null ? t.name : "NULL";
    }

    private void Start()
    {
        Debug.Log("[PassthroughHandHider] Start. passthroughWindow=" + NameOf(passthroughWindow) +
            ", leftHandTrackedPoint=" + NameOf(leftHandTrackedPoint) +
            ", rightHandTrackedPoint=" + NameOf(rightHandTrackedPoint) +
            ", leftHandBone=" + NameOf(leftHandBone) +
            ", rightHandBone=" + NameOf(rightHandBone) +
            ", zoneSize=" + zoneSize);
    }

    private void LateUpdate()
    {
        if (!_initialized)
        {
            if (leftHandBone != null) _leftHandOriginalScale = leftHandBone.localScale;
            if (rightHandBone != null) _rightHandOriginalScale = rightHandBone.localScale;
            _initialized = true;
        }

        bool shouldLog = verboseLogging && Time.time >= _nextLogTime;
        if (shouldLog) _nextLogTime = Time.time + logIntervalSeconds;

        UpdateHand("LEFT", leftHandTrackedPoint, leftHandBone, _leftHandOriginalScale, ref _leftHidden, shouldLog);
        UpdateHand("RIGHT", rightHandTrackedPoint, rightHandBone, _rightHandOriginalScale, ref _rightHidden, shouldLog);
    }

    private void UpdateHand(string label, Transform trackedPoint, Transform handBone, Vector3 originalScale, ref bool hidden, bool shouldLog)
    {
        if (trackedPoint == null || handBone == null || passthroughWindow == null)
        {
            if (shouldLog)
            {
                Debug.Log("[PassthroughHandHider] " + label + ": missing reference - trackedPoint=" + (trackedPoint != null) +
                    ", handBone=" + (handBone != null) + ", passthroughWindow=" + (passthroughWindow != null));
            }
            return;
        }

        Vector3 local = passthroughWindow.InverseTransformPoint(trackedPoint.position);
        bool inside = IsInsideZone(local);

        if (shouldLog)
        {
            Debug.Log("[PassthroughHandHider] " + label + ": worldPos=" + trackedPoint.position +
                ", localPos=" + local + ", inside=" + inside + ", boneScale=" + handBone.localScale);
        }

        if (inside && !hidden)
        {
            handBone.localScale = new Vector3(0.001f, 0.001f, 0.001f);
            hidden = true;
            Debug.Log("[PassthroughHandHider] " + label + ": HIDING hand bone '" + handBone.name + "'");
        }
        else if (!inside && hidden)
        {
            handBone.localScale = originalScale;
            hidden = false;
            Debug.Log("[PassthroughHandHider] " + label + ": RESTORING hand bone '" + handBone.name + "' to " + originalScale);
        }
    }

    /// <summary>해당 손이 지금 패스스루 영역 안에 있는지 반환합니다. (다른 스크립트가 레이를 끌 때 사용)</summary>
    public bool IsHandInsideZone(bool isLeft)
    {
        Transform trackedPoint = isLeft ? leftHandTrackedPoint : rightHandTrackedPoint;
        if (trackedPoint == null || passthroughWindow == null) return false;

        return IsInsideZone(passthroughWindow.InverseTransformPoint(trackedPoint.position));
    }

    private bool IsInsideZone(Vector3 local)
    {
        Vector3 half = zoneSize * 0.5f;
        return Mathf.Abs(local.x) <= half.x
            && Mathf.Abs(local.y) <= half.y
            && Mathf.Abs(local.z) <= half.z;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (passthroughWindow == null) return;
        Matrix4x4 prevMatrix = Gizmos.matrix;
        Color prevColor = Gizmos.color;
        Gizmos.matrix = passthroughWindow.localToWorldMatrix;
        Gizmos.color = new Color(0f, 1f, 1f, 0.35f);
        Gizmos.DrawCube(Vector3.zero, zoneSize);
        Gizmos.matrix = prevMatrix;
        Gizmos.color = prevColor;
    }
#endif
}

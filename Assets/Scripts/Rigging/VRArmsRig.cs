using System;
using UnityEngine;

/// <summary>
/// 어깨부터 손목까지만 있는 팔 메시를 머리와 손 위치에 맞춰 움직입니다.
/// 어깨는 머리 위치로 추정하고, 팔꿈치는 두 뼈 IK로 구합니다.
/// 손이 팔 길이보다 멀어지면 어깨가 손 쪽으로 따라가 팔과 손이 떨어지지 않습니다.
/// </summary>
[DefaultExecutionOrder(310)]
public class VRArmsRig : MonoBehaviour
{
    [Serializable]
    public class Arm
    {
        public Transform upper;
        public Transform forearm;
        public Transform wrist;
        [Tooltip("팔이 이어질 손 쪽 지점입니다.")]
        public Transform target;

        [NonSerialized] public float upperLength;
        [NonSerialized] public float forearmLength;
        [NonSerialized] public Quaternion upperCorrection;
        [NonSerialized] public Quaternion forearmCorrection;
        [NonSerialized] public Quaternion wristCorrection;
    }

    public Transform hmd;
    public Arm left = new Arm();
    public Arm right = new Arm();

    [Tooltip("머리 기준 오른쪽 어깨 위치입니다. 왼쪽은 X가 반대로 적용됩니다.")]
    public Vector3 shoulderOffset = new Vector3(0.18f, -0.2f, -0.06f);

    [Tooltip("몸 기준 오른쪽 팔꿈치가 향하는 방향입니다. 왼쪽은 X가 반대로 적용됩니다.")]
    public Vector3 elbowDirection = new Vector3(0.45f, -1f, -0.35f);

    [Tooltip("켜면 PC 모드(XR 꺼짐)에서 팔을 숨깁니다.")]
    public bool hideInDesktopMode = true;

    private Renderer[] cachedRenderers;
    private bool? renderersVisible;
    private bool prepared;

    private void Awake()
    {
        Prepare();
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
    }

    /// <summary>뼈 길이와 기본 자세를 기록합니다. 팔이 기본 자세일 때 호출해야 합니다.</summary>
    public void Prepare()
    {
        if (prepared || !IsValid(left) || !IsValid(right)) return;

        PrepareArm(left);
        PrepareArm(right);
        prepared = true;
    }

    private static bool IsValid(Arm arm)
    {
        return arm != null && arm.upper != null && arm.forearm != null && arm.wrist != null && arm.target != null;
    }

    private static void PrepareArm(Arm arm)
    {
        Vector3 upperDirection = arm.forearm.position - arm.upper.position;
        Vector3 forearmDirection = arm.wrist.position - arm.forearm.position;
        arm.upperLength = upperDirection.magnitude;
        arm.forearmLength = forearmDirection.magnitude;

        // 기본 자세(T자)에서 팔꿈치는 몸 뒤쪽을 향합니다.
        Quaternion upperBasis = Quaternion.LookRotation(upperDirection, Vector3.back);
        Quaternion forearmBasis = Quaternion.LookRotation(forearmDirection, Vector3.back);
        arm.upperCorrection = Quaternion.Inverse(upperBasis) * arm.upper.rotation;
        arm.forearmCorrection = Quaternion.Inverse(forearmBasis) * arm.forearm.rotation;
        arm.wristCorrection = Quaternion.Inverse(forearmBasis) * arm.wrist.rotation;
    }

    private void LateUpdate()
    {
        UpdateDesktopVisibility();
        Solve();
    }

    /// <summary>현재 머리와 손 위치에 맞춰 양팔 자세를 계산합니다.</summary>
    public void Solve()
    {
        if (!prepared || hmd == null) return;

        Vector3 forward = Vector3.ProjectOnPlane(hmd.forward, Vector3.up);
        Quaternion body = forward.sqrMagnitude > 1e-4f
            ? Quaternion.LookRotation(forward, Vector3.up)
            : Quaternion.Euler(0f, hmd.eulerAngles.y, 0f);

        SolveArm(left, -1f, body);
        SolveArm(right, 1f, body);
    }

    private void SolveArm(Arm arm, float side, Quaternion body)
    {
        Vector3 shoulder = hmd.position + body * Vector3.Scale(shoulderOffset, new Vector3(side, 1f, 1f));
        Vector3 target = arm.target.position;

        float reach = (arm.upperLength + arm.forearmLength) * 0.999f;
        float minimum = Mathf.Abs(arm.upperLength - arm.forearmLength) + 0.01f;
        Vector3 toTarget = target - shoulder;
        float distance = toTarget.magnitude;
        Vector3 direction = distance > 1e-4f ? toTarget / distance : body * Vector3.down;

        if (distance > reach)
        {
            shoulder = target - direction * reach;
            distance = reach;
        }
        else if (distance < minimum)
        {
            shoulder = target - direction * minimum;
            distance = minimum;
        }

        float along = (arm.upperLength * arm.upperLength - arm.forearmLength * arm.forearmLength + distance * distance)
                      / (2f * distance);
        float height = Mathf.Sqrt(Mathf.Max(arm.upperLength * arm.upperLength - along * along, 0f));

        Vector3 hint = body * Vector3.Scale(elbowDirection, new Vector3(side, 1f, 1f));
        Vector3 pole = Vector3.ProjectOnPlane(hint, direction);
        pole = pole.sqrMagnitude > 1e-4f ? pole.normalized : body * Vector3.down;

        Vector3 elbow = shoulder + direction * along + pole * height;

        Quaternion upperBasis = Quaternion.LookRotation(elbow - shoulder, pole);
        Quaternion forearmBasis = Quaternion.LookRotation(target - elbow, pole);
        arm.upper.SetPositionAndRotation(shoulder, upperBasis * arm.upperCorrection);
        arm.forearm.SetPositionAndRotation(elbow, forearmBasis * arm.forearmCorrection);
        arm.wrist.SetPositionAndRotation(target, forearmBasis * arm.wristCorrection);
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

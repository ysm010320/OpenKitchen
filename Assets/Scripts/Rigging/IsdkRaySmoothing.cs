using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 맨손 레이의 시작 위치·방향을 보정합니다(2026-11-19).
///
/// 1. 떨림 보정: One Euro 필터로 크게 빨리 움직이면 바로 따라오고, 손 떨림 같은 작은 움직임은 거릅니다.
///    값은 Meta 손 필터 기본값의 "Medium Smoothing"(최소 차단 1Hz, 베타 8)과 같습니다.
/// 2. 핀치 보정: 엄지·검지를 모으는 순간 Meta 원본 레이가 위로 약 1도(60cm 앞에서 1~2cm) 튑니다(헤드셋 기록으로 확인).
///    Horizon OS 처럼 핀치하는 동안 레이를 꽉 붙잡아 버튼이 엉뚱한 곳에 눌리지 않게 합니다.
///    - 핀치 세기가 오르기 시작하면(약 0.1) 손가락이 움직이기 전인 0.1초 전 레이 자리로 붙잡습니다.
///    - 붙잡은 동안 2도·1.5cm 안의 흔들림은 무시하고, 그보다 크게 움직이면(끌기 등) 그만큼만 따라갑니다.
///    - 손가락을 떼면 0.2초 동안 원래 레이로 부드럽게 돌아갑니다(뗄 때도 원본 레이가 튀기 때문).
/// 3. 커서 크기: 손가락이 가까워질수록 커서가 점점 작아집니다(Meta 평소 0.48 → 누름 0.40, Horizon OS 와 같은 느낌).
///
/// - Meta 손 레이(HandRayInteractor)는 Model/PointerPose(HandPointerPose)를 레이 시작점으로 씁니다.
///   그 옆에 보정한 시작점(SmoothedPointerPose)을 만들고 레이가 이것을 쓰도록 바꿉니다.
///   원래 PointerPose 는 그대로 두므로 레이가 켜지고 꺼지는 판정은 바뀌지 않습니다.
/// - 계산은 리그 안 좌표로 해서, 스틱 이동·텔레포트·스냅 회전 때 레이가 뒤처지지 않습니다.
/// - 컨트롤러 레이는 위치가 정확해서 손대지 않습니다.
/// 씬이 열릴 때마다 손 레이를 찾아 자동으로 붙습니다.
/// </summary>
public sealed class IsdkRaySmoothing : MonoBehaviour
{
    // Meta HandFilter "MediumSmoothing" 프리셋과 같은 값(2026-11-19 베타 10 을 써 보고 다시 8 로)
    private const float MinCutoff = 1f;
    private const float Beta = 8f;
    // 손이 이만큼(초) 넘게 끊겼다 돌아오면 필터를 새로 시작합니다.
    private const float ResetAfterGap = 0.3f;

    // 핀치 보정 (값은 2026-11-19 헤드셋 기록에서: 클릭 약 80~110ms 전에 세기가 0 → 0.1~0.35 로 오르며 레이가 튐)
    private const float PinchStartStrength = 0.1f;
    private const float PinchEndStrength = 0.05f;
    private const float PinchLookback = 0.1f;
    private const float HoldAngle = 2f;
    private const float HoldDistance = 0.015f;
    private const float HoldBlendIn = 0.04f;
    private const float HoldBlendOut = 0.2f;
    private const int HistorySize = 48;

    // 커서 크기: Horizon OS 처럼 손가락이 가까워질수록 평소 크기(Meta 0.48)에서 누른 크기(0.40)로 점점 줄입니다.
    private const float CursorShrinkFrom = 0.02f;
    private const float CursorShrinkTo = 0.7f;
    private const float CursorSizeSpeed = 25f;

    private struct PoseSample
    {
        public float time;
        public Vector3 position;
        public Quaternion rotation;
    }

    private HandPointerPose source;
    private IHand hand;
    private Transform smoothed;
    private IOneEuroFilter<Vector3> positionFilter;
    private IOneEuroFilter<Quaternion> rotationFilter;
    private bool hasValue;
    private float lastStepTime;
    private bool subscribed;

    private readonly PoseSample[] history = new PoseSample[HistorySize];
    private int historyCount;
    private int historyHead;
    private bool holding;
    private float holdWeight;
    private Vector3 heldPosition;
    private Quaternion heldRotation = Quaternion.identity;

    private RayInteractorCursorVisual cursorVisual;
    private float baseHoverSize;
    private float cursorSize;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        AttachAll();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachAll();
    }

    private static void AttachAll()
    {
        int count = 0;
        foreach (HandPointerPose pose in FindObjectsByType<HandPointerPose>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            RayInteractor ray = pose.GetComponentInParent<RayInteractor>(true);
            if (ray == null || pose.GetComponent<IsdkRaySmoothing>() != null) continue;

            pose.gameObject.AddComponent<IsdkRaySmoothing>().Setup(pose, ray);
            count++;
        }

        if (count > 0) Debug.Log($"[RaySmoothing] 맨손 레이 {count}개에 떨림·핀치 보정을 붙였습니다.");
    }

    private void Setup(HandPointerPose pointerPose, RayInteractor ray)
    {
        source = pointerPose;

        GameObject smoothedObject = new GameObject("SmoothedPointerPose");
        smoothedObject.layer = pointerPose.gameObject.layer;
        smoothed = smoothedObject.transform;
        smoothed.SetParent(pointerPose.transform.parent, false);
        smoothed.SetPositionAndRotation(pointerPose.transform.position, pointerPose.transform.rotation);

        positionFilter = OneEuroFilter.CreateVector3();
        rotationFilter = OneEuroFilter.CreateQuaternion();
        OneEuroFilterPropertyBlock properties = new OneEuroFilterPropertyBlock(MinCutoff, Beta);
        positionFilter.SetProperties(properties);
        rotationFilter.SetProperties(properties);

        ray.InjectRayOrigin(smoothed);

        // 같은 레이의 커서 표시(평소 크기는 Meta 기본값을 그대로 기준으로 씀)
        cursorVisual = ray.GetComponentInChildren<RayInteractorCursorVisual>(true);
        if (cursorVisual != null)
        {
            baseHoverSize = cursorVisual.HoverSize;
            cursorSize = baseHoverSize;
        }

        Subscribe();
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        if (subscribed && hand != null) hand.WhenHandUpdated -= HandleHandUpdated;
        subscribed = false;
        hasValue = false;
    }

    private void OnDestroy()
    {
        if (smoothed != null) Destroy(smoothed.gameObject);
        if (cursorVisual != null) cursorVisual.HoverSize = baseHoverSize;
    }

    private void Subscribe()
    {
        if (subscribed || source == null) return;
        hand = source.Hand;
        if (hand == null) return;

        // 원래 PointerPose 와 같은 손 갱신 신호에 맞춰 계산해, 레이가 같은 프레임의 값을 씁니다.
        hand.WhenHandUpdated += HandleHandUpdated;
        subscribed = true;
    }

    private void HandleHandUpdated()
    {
        if (smoothed == null) return;
        if (!hand.GetPointerPose(out Pose raw))
        {
            hasValue = false;
            return;
        }

        // 리그 안 좌표(보정 시작점의 부모 기준)로 바꿔 거릅니다.
        Transform parent = smoothed.parent;
        Vector3 localPosition = parent != null ? parent.InverseTransformPoint(raw.position) : raw.position;
        Quaternion localRotation = parent != null ? Quaternion.Inverse(parent.rotation) * raw.rotation : raw.rotation;

        float now = Time.time;
        float dt = now - lastStepTime;
        if (!hasValue || dt > ResetAfterGap)
        {
            positionFilter.Reset();
            rotationFilter.Reset();
            positionFilter.Step(localPosition, 1f / 72f);
            rotationFilter.Step(localRotation, 1f / 72f);
            historyCount = 0;
            holding = false;
            holdWeight = 0f;
            Apply(localPosition, localRotation, now);
            hasValue = true;
            lastStepTime = now;
            return;
        }

        // 같은 프레임에 두 번 들어오면 이번 값은 건너뜁니다.
        if (dt <= 0f) return;
        lastStepTime = now;

        // q 와 -q 는 같은 방향이라 부호가 뒤집혀 들어오면 필터가 크게 튑니다. 직전 값 쪽으로 맞춥니다.
        if (Quaternion.Dot(rotationFilter.Value, localRotation) < 0f)
        {
            localRotation = new Quaternion(-localRotation.x, -localRotation.y, -localRotation.z, -localRotation.w);
        }

        Vector3 filteredPosition = positionFilter.Step(localPosition, dt);
        Quaternion filteredRotation = rotationFilter.Step(localRotation, dt);

        UpdatePinchHold(filteredPosition, filteredRotation, now, dt);

        Vector3 outPosition = filteredPosition;
        Quaternion outRotation = filteredRotation;
        if (holdWeight > 0f)
        {
            outPosition = Vector3.Lerp(filteredPosition, heldPosition, holdWeight);
            outRotation = Quaternion.Slerp(filteredRotation, heldRotation, holdWeight);
        }

        Apply(outPosition, outRotation, now);
    }

    /// <summary>핀치 세기를 보고 레이를 붙잡거나 놓습니다.</summary>
    private void UpdatePinchHold(Vector3 filteredPosition, Quaternion filteredRotation, float now, float dt)
    {
        float strength = hand.GetFingerPinchStrength(HandFinger.Index);
        bool pinching = hand.GetFingerIsPinching(HandFinger.Index);
        UpdateCursorSize(strength, pinching, dt);

        if (!holding && (strength >= PinchStartStrength || pinching))
        {
            // 손가락이 움직이기 시작하기 전 자리로 붙잡습니다.
            holding = true;
            FindHistoryPose(now - PinchLookback, filteredPosition, filteredRotation, out heldPosition, out heldRotation);
        }
        else if (holding && strength < PinchEndStrength && !pinching)
        {
            holding = false;
        }

        if (holding)
        {
            // 작은 흔들림은 무시하고, 크게 움직이면(끌기 등) 넘친 만큼만 따라갑니다.
            float angle = Quaternion.Angle(heldRotation, filteredRotation);
            if (angle > HoldAngle)
                heldRotation = Quaternion.RotateTowards(heldRotation, filteredRotation, angle - HoldAngle);

            Vector3 offset = filteredPosition - heldPosition;
            float distance = offset.magnitude;
            if (distance > HoldDistance)
                heldPosition += offset * ((distance - HoldDistance) / distance);

            holdWeight = Mathf.MoveTowards(holdWeight, 1f, dt / HoldBlendIn);
        }
        else
        {
            holdWeight = Mathf.MoveTowards(holdWeight, 0f, dt / HoldBlendOut);
        }
    }

    /// <summary>
    /// 핀치 세기에 맞춰 커서(평소 상태 크기)를 줄입니다. 손가락이 닿으면 Meta 커서가 누른 크기로 바꾸므로
    /// 그 크기까지 미리 줄여 두어 툭 바뀌지 않고 이어지게 합니다. 커서는 매 프레임 이 값을 읽어 그립니다.
    /// </summary>
    private void UpdateCursorSize(float strength, bool pinching, float dt)
    {
        if (cursorVisual == null) return;

        float t = pinching ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CursorShrinkFrom, CursorShrinkTo, strength));
        float target = Mathf.Lerp(baseHoverSize, cursorVisual.SelectSize, t);
        cursorSize = Mathf.Lerp(cursorSize, target, 1f - Mathf.Exp(-CursorSizeSpeed * dt));
        cursorVisual.HoverSize = cursorSize;
    }

    private void Apply(Vector3 position, Quaternion rotation, float now)
    {
        smoothed.localPosition = position;
        smoothed.localRotation = rotation;

        // 붙잡는 동안의 값이 아닌, 평소 레이(붙잡기 전 자리)를 기억합니다.
        if (holding) return;
        history[historyHead] = new PoseSample { time = now, position = position, rotation = rotation };
        historyHead = (historyHead + 1) % HistorySize;
        if (historyCount < HistorySize) historyCount++;
    }

    /// <summary>기억해 둔 레이 중 주어진 시각에 가장 가까운(그보다 앞선) 값을 찾습니다.</summary>
    private void FindHistoryPose(float time, Vector3 fallbackPosition, Quaternion fallbackRotation,
        out Vector3 position, out Quaternion rotation)
    {
        position = fallbackPosition;
        rotation = fallbackRotation;
        for (int i = 1; i <= historyCount; i++)
        {
            PoseSample sample = history[(historyHead - i + HistorySize) % HistorySize];
            position = sample.position;
            rotation = sample.rotation;
            if (sample.time <= time) return;
        }
    }
}

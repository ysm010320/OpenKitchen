using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 맨손으로 UI와 터치 오브젝트를 조작하게 합니다.
///
/// 1) 가까이: 검지 끝에 작은 트리거 콜라이더를 둡니다. 주문 버블, 대화 넘기기, 음식 집기처럼 이미 접촉으로
///    동작하는 오브젝트가 손 접촉에 반응하고, 월드 UI 버튼은 검지 끝이 UI 면을 앞에서 통과하면 눌립니다.
/// 2) 멀리: 검지를 펴서 가리키면 손가락 방향으로 레이가 나가고, 엄지와 검지를 맞대는 핀치로 클릭합니다.
///    - 레이는 손 떨림은 강하게 걸러내고 빠른 움직임은 바로 따라가도록 속도에 따라 부드러움을 조절합니다.
///    - 핀치하면 손가락이 움직여 빗나가기 쉬우므로, 클릭은 핀치하기 직전(약 0.15초 전)에 조준하던 곳으로 판정합니다.
///    - 버튼 위에서는 조금 벗어나도 같은 버튼을 계속 가리키는 것으로 봅니다.
///    핀치 순간의 레이는 XRControllerInputBootstrap.TryGetTriggerRayThisFrame 으로도 전달되어
///    대화 넘기기와 멀리 있는 음식 집기에도 쓰입니다.
///
/// 컨트롤러 모드에서는 아무 일도 하지 않습니다. usePoke 를 끄면 완전히 꺼집니다.
/// </summary>
[DefaultExecutionOrder(400)]
public class HandPokeInteractor : MonoBehaviour
{
    public enum PointerSource
    {
        [Tooltip("검지 손가락이 향한 방향으로 레이를 냅니다.")]
        IndexFinger,
        [Tooltip("Meta 가 계산한 안정화된 포인터 포즈를 씁니다. 더 부드럽지만 검지 방향과 조금 다를 수 있습니다.")]
        MetaPointerPose
    }

    [Tooltip("끄면 맨손 터치/포인터를 모두 쓰지 않습니다.")]
    public bool usePoke = true;

    [Header("가까이 터치")]
    [Tooltip("검지 끝 콜라이더 반지름(m)")]
    public float tipRadius = 0.012f;
    [Tooltip("UI 앞면에서 이 거리(m) 이내로 들어왔다가 통과하면 눌린 것으로 봅니다.")]
    public float pressTolerance = 0.15f;

    [Header("멀리 포인터 (검지로 가리키고 핀치로 클릭)")]
    public bool useFarPointer = true;
    public PointerSource pointerSource = PointerSource.IndexFinger;
    [Tooltip("레이가 닿는 최대 거리(m)")]
    public float maxDistance = 6f;
    [Tooltip("검지가 이 각도(도) 이하로 펴져 있어야 가리키는 것으로 봅니다.")]
    public float pointingMaxBend = 55f;
    [Tooltip("한 번 가리키기 시작하면 검지가 이만큼(도) 더 굽어도 레이를 유지합니다.")]
    public float pointingExitMargin = 30f;
    [Tooltip("가리키는 자세가 풀려도 이 시간(초) 동안은 레이를 유지합니다.")]
    public float pointingGraceSeconds = 0.5f;
    [Tooltip("손 추적이 순간적으로 끊겨도 이 시간(초) 동안은 레이를 유지합니다.")]
    public float trackingLostGraceSeconds = 0.5f;

    [Header("레이 부드러움 (속도에 따라 자동 조절)")]
    [Tooltip("손이 거의 가만히 있을 때의 따라가는 속도입니다. 작을수록 떨림이 줄지만 느려집니다.")]
    public float minFollowSpeed = 8f;
    [Tooltip("손이 빠르게 움직일 때의 따라가는 속도입니다.")]
    public float maxFollowSpeed = 45f;
    [Tooltip("레이가 이 각도(도) 이상 벌어지면 '빠른 움직임'으로 보고 최대 속도로 따라갑니다.")]
    public float fastAngleDegrees = 10f;

    [Header("클릭")]
    [Range(0f, 1f)] public float pinchPress = 0.7f;
    [Range(0f, 1f)] public float pinchRelease = 0.4f;
    [Tooltip("클릭은 핀치 이 시간(초) 전에 조준하던 곳으로 판정합니다. 핀치하며 손가락이 움직여 빗나가는 것을 막습니다.")]
    public float clickAimDelay = 0.15f;
    [Tooltip("버튼 가장자리에서 이만큼(m) 벗어나도 같은 버튼을 계속 가리키는 것으로 봅니다.")]
    public float hoverSlack = 0.02f;

    [Header("표시")]
    [Tooltip("검지 끝에 작은 점을 보여 줍니다. 아바타 손이 없는 화면(결과 보고서 등)에서 손 위치를 알 수 있게 합니다.")]
    public bool showFingertipDot = false;
    public float fingertipDotSize = 0.016f;
    [Tooltip("핸드 레이 굵기(m). 컨트롤러 레이 선처럼 가늘게 둡니다.")]
    public float rayWidth = 0.0018f;
    public bool showRay = true;
    [Tooltip("손이 패스스루 창 영역(PassthroughHandHider 의 영역) 안에 있는 동안은 맨손 레이를 끕니다.")]
    public bool hideRayInPassthrough = true;

    [Header("공통")]
    [Tooltip("같은 버튼이 연속으로 눌리는 것을 막는 시간(초)")]
    public float repeatDelay = 0.5f;

    [Header("Debug")]
    public bool verboseLogging;

    private struct RaySample
    {
        public float time;
        public Ray ray;
    }

    private sealed class FarState
    {
        public bool pinchDown;
        public bool pointing;
        public float lastPointingTime;
        public bool hasSmoothed;
        public Vector3 smoothedOrigin;
        public Vector3 smoothedDirection;
        public Selectable hoverSelectable;
        public Canvas hoverCanvas;
        public readonly List<RaySample> history = new List<RaySample>();
        public Transform rayObject;
        public Transform reticle;
        public Renderer rayRenderer;
        public Renderer reticleRenderer;
    }

    private sealed class SelectableCache
    {
        public Selectable[] items = new Selectable[0];
        public float time = -100f;
    }

    private static Ray pinchRay;
    private static int pinchRayFrame = -100;
    private static readonly Ray[] liveRays = new Ray[2];
    private static readonly int[] liveRayFrames = { -100, -100 };

    /// <summary>해당 손(0=왼손, 1=오른손)이 지금 가리키고 있는 레이를 돌려줍니다. 가리키는 중이 아니면 false.</summary>
    public static bool TryGetLiveRay(int hand, out Ray ray)
    {
        ray = default;
        if (hand < 0 || hand > 1) return false;

        ray = liveRays[hand];
        return Time.frameCount - liveRayFrames[hand] <= 2;
    }

    private readonly Transform[] pokers = new Transform[2];
    private readonly Collider[] pokerColliders = new Collider[2];
    private readonly GameObject[] fingertipDots = new GameObject[2];
    private readonly Dictionary<Canvas, float>[] previousDepth =
    {
        new Dictionary<Canvas, float>(),
        new Dictionary<Canvas, float>()
    };
    private readonly FarState[] far = { new FarState(), new FarState() };
    private readonly float[] lastTrackedTime = { -100f, -100f };
    private readonly List<Canvas> worldCanvases = new List<Canvas>();
    private readonly Dictionary<Canvas, SelectableCache> selectableCache = new Dictionary<Canvas, SelectableCache>();
    private readonly Dictionary<Selectable, float> lastPressTime = new Dictionary<Selectable, float>();
    private PassthroughHandHider passthroughHider;
    private float nextHiderSearch;
    private float nextCanvasRefresh;

    /// <summary>
    /// 핀치로 클릭한 직후 한 프레임 동안 그때의 레이를 돌려줍니다. (컨트롤러 트리거 레이 대용)
    /// 이 컴포넌트가 LateUpdate 에서 갱신하므로 다음 프레임에 읽히는 것을 허용합니다.
    /// </summary>
    public static bool TryGetPinchRayThisFrame(out Ray ray)
    {
        ray = pinchRay;
        return Time.frameCount - pinchRayFrame == 1;
    }

    private void Start()
    {
        for (int hand = 0; hand < 2; hand++)
        {
            GameObject poker = new GameObject(hand == 0 ? "FingertipPoker_Left" : "FingertipPoker_Right");
            poker.transform.SetParent(null);

            SphereCollider sphere = poker.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = tipRadius;
            sphere.enabled = false;

            Rigidbody body = poker.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            pokers[hand] = poker.transform;
            pokerColliders[hand] = sphere;

            if (showFingertipDot)
            {
                GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dot.name = "FingertipDot";
                StripPhysics(dot);
                dot.transform.SetParent(poker.transform, false);
                dot.transform.localScale = Vector3.one * fingertipDotSize;
                dot.GetComponent<Renderer>().material.color = new Color(1f, 0.9f, 0.3f);
                dot.SetActive(false);
                fingertipDots[hand] = dot;
            }

            CreatePointerVisual(far[hand], hand == 0 ? "Left" : "Right");
        }
    }

    private void OnDestroy()
    {
        for (int hand = 0; hand < 2; hand++)
        {
            if (pokers[hand] != null) Destroy(pokers[hand].gameObject);
            if (far[hand].rayObject != null) Destroy(far[hand].rayObject.gameObject);
            if (far[hand].reticle != null) Destroy(far[hand].reticle.gameObject);
        }
    }

    private void CreatePointerVisual(FarState state, string side)
    {
        GameObject ray = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ray.name = "HandPointerRay_" + side;
        StripPhysics(ray);
        state.rayObject = ray.transform;
        state.rayRenderer = ray.GetComponent<Renderer>();
        state.rayRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        UseFlatMaterial(state.rayRenderer);
        ray.SetActive(false);

        GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dot.name = "HandPointerDot_" + side;
        StripPhysics(dot);
        state.reticle = dot.transform;
        state.reticleRenderer = dot.GetComponent<Renderer>();
        state.reticleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        UseFlatMaterial(state.reticleRenderer);
        dot.SetActive(false);
    }

    /// <summary>조명 영향 없이 선명한 단색으로 그려서 컨트롤러 레이 선처럼 가늘고 또렷하게 보이게 합니다.</summary>
    private static void UseFlatMaterial(Renderer renderer)
    {
        Shader flat = Shader.Find("Sprites/Default");
        if (flat != null) renderer.material = new Material(flat);
    }

    private static void StripPhysics(GameObject go)
    {
        Collider collider = go.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
    }

    private void LateUpdate()
    {
        RefreshCanvases();

        for (int hand = 0; hand < 2; hand++)
        {
            if (pokers[hand] == null) continue;

            bool isLeft = hand == 0;
            Transform tip = null;
            Transform indexProximal = null;
            Transform indexIntermediate = null;

            if (usePoke && HandTrackingBridge.TryGetBones(isLeft, out var bones, out bool isXr))
            {
                OVRSkeleton.BoneId tipId = isXr ? OVRSkeleton.BoneId.XRHand_IndexTip : OVRSkeleton.BoneId.Hand_IndexTip;
                OVRSkeleton.BoneId distalId = isXr ? OVRSkeleton.BoneId.XRHand_IndexDistal : OVRSkeleton.BoneId.Hand_Index3;
                OVRSkeleton.BoneId proximalId = isXr ? OVRSkeleton.BoneId.XRHand_IndexProximal : OVRSkeleton.BoneId.Hand_Index1;
                OVRSkeleton.BoneId intermediateId = isXr ? OVRSkeleton.BoneId.XRHand_IndexIntermediate : OVRSkeleton.BoneId.Hand_Index2;

                if (!bones.TryGetValue(tipId, out tip)) bones.TryGetValue(distalId, out tip);
                bones.TryGetValue(proximalId, out indexProximal);
                bones.TryGetValue(intermediateId, out indexIntermediate);
            }

            if (tip == null)
            {
                // 손 추적이 순간적으로 끊긴 경우에는 잠시 상태를 유지해 레이가 깜빡이지 않게 합니다.
                if (Time.time - lastTrackedTime[hand] <= trackingLostGraceSeconds) continue;

                pokerColliders[hand].enabled = false;
                if (fingertipDots[hand] != null) fingertipDots[hand].SetActive(false);
                previousDepth[hand].Clear();
                ResetFar(far[hand]);
                continue;
            }

            lastTrackedTime[hand] = Time.time;
            pokers[hand].position = tip.position;
            pokerColliders[hand].enabled = true;
            if (fingertipDots[hand] != null) fingertipDots[hand].SetActive(true);
            UpdateCanvasPoke(hand, tip.position);

            if (IsHandInPassthrough(isLeft))
            {
                // 패스스루 창 안에서는 가상 레이가 현실 영상 위에 겹쳐 보이지 않게 끕니다.
                ResetFar(far[hand]);
            }
            else if (useFarPointer && indexProximal != null && indexIntermediate != null)
            {
                UpdateFarPointer(hand, isLeft, indexProximal.position, indexIntermediate.position, tip.position);
            }
            else
            {
                ResetFar(far[hand]);
            }
        }
    }

    private void ResetFar(FarState state)
    {
        HidePointer(state);
        state.pinchDown = false;
        state.pointing = false;
        state.hasSmoothed = false;
        state.hoverSelectable = null;
        state.hoverCanvas = null;
        state.history.Clear();
    }

    private bool IsHandInPassthrough(bool isLeft)
    {
        if (!hideRayInPassthrough) return false;

        if (passthroughHider == null && Time.time >= nextHiderSearch)
        {
            nextHiderSearch = Time.time + 2f;
            passthroughHider = FindFirstObjectByType<PassthroughHandHider>();
        }

        if (passthroughHider == null || !passthroughHider.enabled) return false;

        // 패스스루 창이 꺼져 있으면(주방 창문 제거, 전체 패스스루 사용) 그 영역은 더 이상 쓰지 않습니다.
        // 꺼진 창의 영역 안에서 레이가 막히던 문제를 막습니다.
        Transform window = passthroughHider.passthroughWindow;
        if (window == null || !window.gameObject.activeInHierarchy) return false;

        return passthroughHider.IsHandInsideZone(isLeft);
    }

    private void RefreshCanvases()
    {
        if (Time.time < nextCanvasRefresh) return;

        nextCanvasRefresh = Time.time + 0.5f;
        worldCanvases.Clear();
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            // Meta Interaction SDK 입력을 붙인 캔버스는 SDK 가 누르므로 여기서는 건너뜁니다(두 번 눌림 방지).
            if (canvas.isRootCanvas && canvas.renderMode == RenderMode.WorldSpace &&
                !IsdkCanvasInput.IsAttached(canvas))
            {
                worldCanvases.Add(canvas);
            }
        }

        // 사라진 캔버스의 캐시를 정리합니다.
        List<Canvas> stale = null;
        foreach (Canvas cached in selectableCache.Keys)
        {
            if (cached == null) (stale ??= new List<Canvas>()).Add(cached);
        }
        if (stale != null)
        {
            foreach (Canvas canvas in stale) selectableCache.Remove(canvas);
        }
    }

    // ───────────── 가까이 터치 ─────────────

    private void UpdateCanvasPoke(int hand, Vector3 tipPosition)
    {
        foreach (Canvas canvas in worldCanvases)
        {
            if (canvas == null || !canvas.gameObject.activeInHierarchy) continue;

            RectTransform rect = canvas.transform as RectTransform;
            if (rect == null) continue;

            // 캔버스는 -Z 쪽(보는 사람 쪽)이 앞면입니다. depth > 0 이면 앞쪽입니다.
            float depth = -Vector3.Dot(tipPosition - rect.position, rect.forward);
            bool hadPrevious = previousDepth[hand].TryGetValue(canvas, out float previous);
            previousDepth[hand][canvas] = depth;

            if (!hadPrevious) continue;

            bool crossed = previous > 0.003f && depth <= 0.003f && depth >= -pressTolerance;
            if (!crossed) continue;

            Vector3 local = rect.InverseTransformPoint(tipPosition);
            if (!rect.rect.Contains(new Vector2(local.x, local.y))) continue;

            Selectable hit = FindSelectableAt(canvas, tipPosition, 0f);
            if (hit != null) Press(hit, canvas, "터치");
        }
    }

    // ───────────── 멀리 포인터 ─────────────

    private void UpdateFarPointer(int hand, bool isLeft, Vector3 knuckle, Vector3 middleJoint, Vector3 tip)
    {
        FarState state = far[hand];

        // 검지를 곧게 폈을 때 가리키는 것으로 봅니다. 한 번 가리키기 시작하면 기준을 넓혀(히스테리시스)
        // 추적 값이 조금 흔들려도 레이가 끊기지 않게 하고, 자세가 풀려도 잠시는 유지합니다.
        Vector3 first = middleJoint - knuckle;
        Vector3 second = tip - middleJoint;
        float bend = first.sqrMagnitude > 1e-8f && second.sqrMagnitude > 1e-8f
            ? Vector3.Angle(first, second)
            : 180f;
        float limit = state.pointing ? pointingMaxBend + pointingExitMargin : pointingMaxBend;
        bool straight = bend <= limit;

        if (straight)
        {
            state.pointing = true;
            state.lastPointingTime = Time.time;
        }
        else if (Time.time - state.lastPointingTime > pointingGraceSeconds)
        {
            state.pointing = false;
        }

        HandTrackingBridge.TryGet(isLeft, out _, out float pinch);

        if (!state.pointing && !state.pinchDown)
        {
            ResetFar(state);
            return;
        }

        // 원본 레이 (검지 방향 또는 Meta 포인터 포즈)
        // 컨트롤러 레이처럼 손가락 끝에서 뻗어 나가게 시작점을 검지 끝으로 둡니다. (방향은 그대로)
        Vector3 rawOrigin = tip;
        Vector3 rawDirection = (tip - knuckle).normalized;
        if (pointerSource == PointerSource.MetaPointerPose &&
            HandTrackingBridge.TryGetPointerPose(isLeft, out Vector3 poseOrigin, out Vector3 poseDirection))
        {
            rawOrigin = poseOrigin;
            rawDirection = poseDirection.normalized;
        }

        // 속도에 따라 부드러움을 조절합니다. 가만히 있을 때는 떨림을 강하게 걸러내고,
        // 빠르게 움직이면 지연 없이 따라갑니다. 자세가 풀리는 유예 시간 동안에는 마지막 값을 씁니다.
        if (straight || !state.hasSmoothed)
        {
            if (!state.hasSmoothed)
            {
                state.smoothedOrigin = rawOrigin;
                state.smoothedDirection = rawDirection;
                state.hasSmoothed = true;
            }
            else
            {
                float angle = Vector3.Angle(state.smoothedDirection, rawDirection);
                float speed = Mathf.Lerp(minFollowSpeed, maxFollowSpeed, Mathf.Clamp01(angle / Mathf.Max(0.1f, fastAngleDegrees)));
                float follow = 1f - Mathf.Exp(-speed * Time.deltaTime);
                state.smoothedOrigin = Vector3.Lerp(state.smoothedOrigin, rawOrigin, follow);
                state.smoothedDirection = Vector3.Slerp(state.smoothedDirection, rawDirection, follow);
            }
        }

        Ray ray = new Ray(state.smoothedOrigin, state.smoothedDirection);

        // 최근 조준 기록 (클릭을 핀치 직전 조준으로 판정하기 위해)
        state.history.Add(new RaySample { time = Time.time, ray = ray });
        while (state.history.Count > 0 && Time.time - state.history[0].time > 0.6f)
        {
            state.history.RemoveAt(0);
        }

        FindRayHit(ray, out Canvas hitCanvas, out Selectable hitSelectable, out Vector3 hitPoint, out float hitDistance);
        bool hasHit = hitCanvas != null;

        // 버튼 위에서는 가장자리를 조금 벗어나도 같은 버튼을 가리키는 것으로 봅니다. (깜빡임 방지)
        if (state.hoverSelectable != null && hitSelectable != state.hoverSelectable &&
            hitCanvas == state.hoverCanvas && IsNearSelectable(state.hoverSelectable, hitPoint, hoverSlack))
        {
            hitSelectable = state.hoverSelectable;
        }

        state.hoverSelectable = hitSelectable;
        state.hoverCanvas = hitSelectable != null ? hitCanvas : null;

        // 클릭: 핀치가 충분히 강해지는 순간 한 번만
        if (!state.pinchDown && pinch >= pinchPress)
        {
            state.pinchDown = true;

            Ray clickRay = RayAt(state, Time.time - clickAimDelay, ray);
            pinchRay = clickRay;
            pinchRayFrame = Time.frameCount;

            FindRayHit(clickRay, out Canvas clickCanvas, out Selectable clickSelectable, out _, out _);
            Selectable target = clickSelectable != null ? clickSelectable : state.hoverSelectable;
            Canvas targetCanvas = clickSelectable != null ? clickCanvas : state.hoverCanvas;
            if (target != null && targetCanvas != null) Press(target, targetCanvas, "원거리 핀치");
        }
        else if (state.pinchDown && pinch <= pinchRelease)
        {
            state.pinchDown = false;
        }

        liveRays[hand] = ray;
        liveRayFrames[hand] = Time.frameCount;

        DrawPointer(state, ray, hasHit ? hitDistance : Mathf.Min(maxDistance, 2f), hasHit, hitSelectable != null, state.pinchDown);
    }

    private static Ray RayAt(FarState state, float time, Ray fallback)
    {
        foreach (RaySample sample in state.history)
        {
            if (sample.time >= time) return sample.ray;
        }

        return fallback;
    }

    private void FindRayHit(Ray ray, out Canvas bestCanvas, out Selectable bestSelectable, out Vector3 bestPoint, out float bestDistance)
    {
        bestCanvas = null;
        bestSelectable = null;
        bestPoint = Vector3.zero;
        bestDistance = float.MaxValue;

        foreach (Canvas canvas in worldCanvases)
        {
            if (canvas == null || !canvas.gameObject.activeInHierarchy) continue;

            RectTransform rect = canvas.transform as RectTransform;
            if (rect == null) continue;

            // 앞면(-Z 쪽)에서 들어오는 레이만 맞습니다.
            float denominator = Vector3.Dot(ray.direction, rect.forward);
            if (denominator < 1e-4f) continue;

            float distance = Vector3.Dot(rect.position - ray.origin, rect.forward) / denominator;
            if (distance < 0.02f || distance > maxDistance || distance >= bestDistance) continue;

            Vector3 point = ray.origin + ray.direction * distance;
            Vector3 local = rect.InverseTransformPoint(point);
            if (!rect.rect.Contains(new Vector2(local.x, local.y))) continue;

            bestCanvas = canvas;
            bestPoint = point;
            bestDistance = distance;
            bestSelectable = FindSelectableAt(canvas, point, 0f);
        }
    }

    private void DrawPointer(FarState state, Ray ray, float length, bool hasHit, bool overSelectable, bool pressed)
    {
        if (!showRay || state.rayObject == null)
        {
            HidePointer(state);
            return;
        }

        // 평소에는 컨트롤러 레이처럼 붉은 선, 버튼 위에서는 밝은 하늘색, 클릭하는 동안은 노란색입니다.
        Color color = pressed ? new Color(1f, 0.85f, 0.2f)
            : overSelectable ? new Color(0.3f, 0.9f, 1f)
            : new Color(1f, 0.25f, 0.2f);

        state.rayObject.gameObject.SetActive(true);
        state.rayObject.position = ray.origin + ray.direction * (length * 0.5f);
        state.rayObject.rotation = Quaternion.FromToRotation(Vector3.up, ray.direction);
        state.rayObject.localScale = new Vector3(rayWidth, length * 0.5f, rayWidth);
        state.rayRenderer.material.color = color;

        state.reticle.gameObject.SetActive(hasHit);
        if (hasHit)
        {
            state.reticle.position = ray.origin + ray.direction * length;
            state.reticle.localScale = Vector3.one * (pressed ? 0.018f : 0.012f);
            state.reticleRenderer.material.color = color;
        }
    }

    private static void HidePointer(FarState state)
    {
        if (state.rayObject != null) state.rayObject.gameObject.SetActive(false);
        if (state.reticle != null) state.reticle.gameObject.SetActive(false);
    }

    // ───────────── 공통 ─────────────

    private Selectable[] GetSelectables(Canvas canvas)
    {
        if (!selectableCache.TryGetValue(canvas, out SelectableCache cache))
        {
            cache = new SelectableCache();
            selectableCache[canvas] = cache;
        }

        // 프레임마다 배열을 새로 만들면 메모리 정리(GC)로 끊기므로 짧게 캐시합니다.
        if (Time.time - cache.time > 0.3f)
        {
            cache.items = canvas.GetComponentsInChildren<Selectable>(false);
            cache.time = Time.time;
        }

        return cache.items;
    }

    /// <summary>해당 지점(월드 좌표)에 있는 눌 수 있는 UI를 찾습니다. slack 은 가장자리 여유(m)입니다.</summary>
    private Selectable FindSelectableAt(Canvas canvas, Vector3 worldPoint, float slack)
    {
        Selectable hit = null;
        foreach (Selectable selectable in GetSelectables(canvas))
        {
            if (selectable == null || !selectable.isActiveAndEnabled || !selectable.IsInteractable()) continue;

            if (IsNearSelectable(selectable, worldPoint, slack))
            {
                hit = selectable; // 계층에서 나중에 있는 것이 위에 그려지므로 마지막 것을 씁니다.
            }
        }

        return hit;
    }

    private static bool IsNearSelectable(Selectable selectable, Vector3 worldPoint, float slackMeters)
    {
        RectTransform rect = selectable != null ? selectable.transform as RectTransform : null;
        if (rect == null) return false;

        Vector3 local = rect.InverseTransformPoint(worldPoint);
        Rect area = rect.rect;
        if (slackMeters > 0f)
        {
            float scale = Mathf.Max(0.0001f, Mathf.Abs(rect.lossyScale.x));
            float slack = slackMeters / scale;
            area.xMin -= slack;
            area.xMax += slack;
            area.yMin -= slack;
            area.yMax += slack;
        }

        return area.Contains(new Vector2(local.x, local.y));
    }

    private void Press(Selectable target, Canvas canvas, string source)
    {
        if (lastPressTime.TryGetValue(target, out float last) && Time.time - last < repeatDelay) return;
        lastPressTime[target] = Time.time;

        var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerClickHandler);

        if (verboseLogging)
        {
            Debug.Log($"[HandPoke] {source} 눌림: {target.name} (canvas={canvas.name})");
        }
    }
}

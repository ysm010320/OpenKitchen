using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 맨손 검지 끝으로 터치 오브젝트와 월드 UI를 직접 누르게 합니다.
///
/// 검지 끝에 작은 트리거 콜라이더를 둡니다. 주문 버블, 대화 넘기기, 음식 집기처럼 이미 접촉으로
/// 동작하는 오브젝트가 손 접촉에 반응하고, 월드 UI 버튼은 검지 끝이 UI 면을 앞에서 통과하면 눌립니다.
/// Meta Interaction SDK 입력을 붙인 캔버스(IsdkCanvasInput)는 SDK 가 누르므로 건너뜁니다.
///
/// 멀리서 가리키고 핀치로 누르는 손 레이는 Meta Interaction SDK 레이로 바꾸면서 지웠습니다(2026-11-17).
/// 컨트롤러 모드에서는 아무 일도 하지 않습니다. usePoke 를 끄면 완전히 꺼집니다.
/// </summary>
[DefaultExecutionOrder(400)]
public class HandPokeInteractor : MonoBehaviour
{
    [Tooltip("끄면 맨손 터치를 쓰지 않습니다.")]
    public bool usePoke = true;

    [Header("가까이 터치")]
    [Tooltip("검지 끝 콜라이더 반지름(m)")]
    public float tipRadius = 0.012f;
    [Tooltip("UI 앞면에서 이 거리(m) 이내로 들어왔다가 통과하면 눌린 것으로 봅니다.")]
    public float pressTolerance = 0.15f;
    [Tooltip("손 추적이 순간적으로 끊겨도 이 시간(초) 동안은 손끝 상태를 유지합니다.")]
    public float trackingLostGraceSeconds = 0.5f;

    [Header("표시")]
    [Tooltip("검지 끝에 작은 점을 보여 줍니다. 아바타 손이 없는 화면에서 손 위치를 알 수 있게 합니다.")]
    public bool showFingertipDot = false;
    public float fingertipDotSize = 0.016f;

    [Header("공통")]
    [Tooltip("같은 버튼이 연속으로 눌리는 것을 막는 시간(초)")]
    public float repeatDelay = 0.5f;

    [Header("Debug")]
    public bool verboseLogging;

    private sealed class SelectableCache
    {
        public Selectable[] items = new Selectable[0];
        public float time = -100f;
    }

    private readonly Transform[] pokers = new Transform[2];
    private readonly Collider[] pokerColliders = new Collider[2];
    private readonly GameObject[] fingertipDots = new GameObject[2];
    private readonly Dictionary<Canvas, float>[] previousDepth =
    {
        new Dictionary<Canvas, float>(),
        new Dictionary<Canvas, float>()
    };
    private readonly float[] lastTrackedTime = { -100f, -100f };
    private readonly List<Canvas> worldCanvases = new List<Canvas>();
    private readonly Dictionary<Canvas, SelectableCache> selectableCache = new Dictionary<Canvas, SelectableCache>();
    private readonly Dictionary<Selectable, float> lastPressTime = new Dictionary<Selectable, float>();
    private float nextCanvasRefresh;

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
        }
    }

    private void OnDestroy()
    {
        for (int hand = 0; hand < 2; hand++)
        {
            if (pokers[hand] != null) Destroy(pokers[hand].gameObject);
        }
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

            if (usePoke && HandTrackingBridge.TryGetBones(isLeft, out var bones, out bool isXr))
            {
                OVRSkeleton.BoneId tipId = isXr ? OVRSkeleton.BoneId.XRHand_IndexTip : OVRSkeleton.BoneId.Hand_IndexTip;
                OVRSkeleton.BoneId distalId = isXr ? OVRSkeleton.BoneId.XRHand_IndexDistal : OVRSkeleton.BoneId.Hand_Index3;

                if (!bones.TryGetValue(tipId, out tip)) bones.TryGetValue(distalId, out tip);
            }

            if (tip == null)
            {
                // 손 추적이 순간적으로 끊긴 경우에는 잠시 상태를 유지해 손끝이 깜빡이지 않게 합니다.
                if (Time.time - lastTrackedTime[hand] <= trackingLostGraceSeconds) continue;

                pokerColliders[hand].enabled = false;
                if (fingertipDots[hand] != null) fingertipDots[hand].SetActive(false);
                previousDepth[hand].Clear();
                continue;
            }

            lastTrackedTime[hand] = Time.time;
            pokers[hand].position = tip.position;
            pokerColliders[hand].enabled = true;
            if (fingertipDots[hand] != null) fingertipDots[hand].SetActive(true);
            UpdateCanvasPoke(hand, tip.position);
        }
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

            Selectable hit = FindSelectableAt(canvas, tipPosition);
            if (hit != null) Press(hit, canvas, "터치");
        }
    }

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

    /// <summary>해당 지점(월드 좌표)에 있는 눌 수 있는 UI를 찾습니다.</summary>
    private Selectable FindSelectableAt(Canvas canvas, Vector3 worldPoint)
    {
        Selectable hit = null;
        foreach (Selectable selectable in GetSelectables(canvas))
        {
            if (selectable == null || !selectable.isActiveAndEnabled || !selectable.IsInteractable()) continue;

            RectTransform rect = selectable.transform as RectTransform;
            if (rect == null) continue;

            Vector3 local = rect.InverseTransformPoint(worldPoint);
            if (rect.rect.Contains(new Vector2(local.x, local.y)))
            {
                hit = selectable; // 계층에서 나중에 있는 것이 위에 그려지므로 마지막 것을 씁니다.
            }
        }

        return hit;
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

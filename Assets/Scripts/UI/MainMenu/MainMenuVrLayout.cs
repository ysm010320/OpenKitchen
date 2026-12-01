using Simulation;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 메인메뉴 VR 배치(2026-11-29). 헤드셋을 쓰면 메뉴 캔버스를 공간 창으로 띄우고, 벗으면 PC 화면(모니터용 카메라)으로 되돌립니다.
/// 위저드(WizardVrLayout)와 같은 방식입니다.
/// - 창: 메뉴 화면 전체(원래 식당 배경 그림 포함)를 16:9 한 장의 창으로(메뉴 기준 해상도 1920×1080px, 0.8m 폭), 다른 창처럼 모서리를 둥글게 자릅니다.
///   창 바깥 공간만 패스스루(현실)입니다.
/// - 자리: 손으로 누르기 편한 곳(앞 0.4m, 눈 아래 0.13m)에 독서대처럼 눈을 향해 비스듬히 놓습니다(HudWindowPlacement.FaceHead).
///   가까이 두는 창이라 거리에 따라 크기를 바꾸지 않습니다. 창 아래 이동 막대 하나로 옮기고, 화면 다시 맞추기(리센터)를 하면
///   지금 보는 방향의 독서대 자리로 돌아옵니다. 창에서 너무 멀어지면(놓아 둔 거리보다 0.6m 넘게) 지금 앞의 독서대 자리로 미끄러져 따라옵니다.
/// - 인트로(MainMenuIntro, 첫 실행): 창은 정면(0.9m)에 똑바로 서 있고 둘레가 인트로 배경색입니다. PC 에서 인트로 배경이 걷히는 것과
///   같은 순간·속도로 창 둘레부터 바깥으로 안개가 걷히듯 현실이 드러나고(FogSphere), 다 걷히는 순간 창이 독서대 자리로 내려오며 기울어집니다.
/// - 레이·손가락 입력: IsdkCanvasInput
/// - 카메라: PC 는 씬의 Main Camera, VR 은 Meta 리그의 눈 카메라(CenterEyeAnchor). 소리 듣는 곳(AudioListener)도 같이 바꿉니다.
///   PC 에서는 리그를 꺼 둡니다(리그가 눈 카메라를 스스로 다시 켜 모니터 화면을 덮기 때문).
/// HybridVRUIBootstrap 이 메인메뉴에서 헤드셋 상태를 보고 Apply / ToPc 를 부릅니다.
/// </summary>
public sealed class MainMenuVrLayout : MonoBehaviour
{
    /// <summary>VR 창 크기(px): 메뉴를 설계한 기준 해상도(캔버스 스케일러 1920×1080) 그대로.</summary>
    private static readonly Vector2 WindowSize = new Vector2(1920f, 1080f);
    /// <summary>캔버스 1px 의 공간 크기(m). 창(1920×1080px)이 0.8m × 0.45m 가 됩니다.</summary>
    private const float MetersPerPixel = 0.8f / 1920f;
    /// <summary>
    /// 독서대 자리: 앞 0.4m, 눈 아래 0.13m(사용자가 헤드셋에서 직접 옮겨 둔 자리를 재서 정함, 2026-11-30). 눈을 향해 약 18도 기울어집니다.
    /// </summary>
    private static readonly Vector3 LecternOffset = new Vector3(0f, -0.13f, 0.4f);
    /// <summary>인트로 동안의 자리: 눈높이 정면 0.9m 에 똑바로.</summary>
    private static readonly Vector3 IntroOffset = new Vector3(0f, -0.05f, 0.9f);
    /// <summary>인트로가 다 걷힌 뒤 독서대 자리로 옮겨 가는 시간(초).</summary>
    private const float SettleSeconds = 0.9f;
    /// <summary>놓아 둔 거리보다 이만큼(m) 넘게 멀어지면 창이 따라옵니다.</summary>
    private const float FollowSlack = 0.6f;
    /// <summary>따라올 때 미끄러져 오는 시간(초).</summary>
    private const float FollowSeconds = 0.8f;
    /// <summary>
    /// 안개가 다 걷히는 시간(초). PC 인트로 배경이 걷히기 시작하는 순간 같이 시작하지만, PC(0.9초)보다 느리게 걷혀
    /// 현실이 스르륵 드러나는 게 눈에 보이게 합니다. 창 안 인트로 판은 PC 와 같은 속도로 걷힙니다.
    /// </summary>
    private const float RevealSeconds = 3f;
    /// <summary>인트로 동안 창 크기 배율. 정면에 크게 띄웠다가 독서대 자리로 내려가며 원래 크기(1배)로 줄어듭니다.</summary>
    private const float IntroScale = 1.5f;

    // 창 모서리: HUD 창과 같은 실제 둥글기(24mm)
    private const int CornerRadiusPixels = (int)(24f * 0.001f / MetersPerPixel);

    // 이동 막대·잡기 판정: HUD 창(1px = 1mm)과 같은 실제 크기. 막대 끝은 높이의 절반만큼 둥글게(알약 모양).
    private const float BarWidth = 80f * 0.001f / MetersPerPixel;
    private const float BarHeight = 8f * 0.001f / MetersPerPixel;
    private const float BarGap = 14f * 0.001f / MetersPerPixel;
    private const float BarHitWidth = 160f * 0.001f / MetersPerPixel;
    private const float BarHitHeight = 40f * 0.001f / MetersPerPixel;

    /// <summary>
    /// 인트로가 현실을 가리는 진하기(0~1). 인트로가 시작할 때 1, PC 에서 인트로 배경이 걷히는 만큼 0 으로 내립니다(MainMenuIntro).
    /// VR 이 아닐 때는 쓰지 않습니다.
    /// </summary>
    public static float IntroDarkness { get; set; }

    /// <summary>현실을 가리는 안개 색. 인트로 배경색과 같게 둡니다(MainMenuIntro 가 넣음).</summary>
    public static Color IntroColor { get; set; } = Color.black;

    private Canvas canvas;
    private Transform group;
    private HudWindowPlacement placement;
    private Canvas barCanvas;
    private Image roundMaskImage;
    private Mask roundMask;
    private Camera pcCamera;
    private Camera vrCamera;
    private GameObject rigObject;
    private readonly PassthroughBackdrop backdrop = new PassthroughBackdrop();
    private FogSphere fog;
    private float lastDarkness;
    // 안개가 걷히기 시작한 시각(-1: 아직). PC 인트로 배경이 걷히기 시작하는 순간 시작해, 그보다 느리게(RevealSeconds) 걷힙니다.
    private float revealStart = -1f;
    // 창 크기 배율(인트로 동안 IntroScale, 독서대로 내려가며 1 로)과 줄어들기 시작한 시각(-1: 줄어드는 중 아님)
    private float windowScale = 1f;
    private float shrinkStart = -1f;
    private bool vr;

    // 따라오기: 창을 놓아 둔(옮기기·미끄러지기를 마친) 때의 머리~창 거리
    private float settledDistance = -1f;
    private bool wasBusy;

    // PC 화면으로 되돌릴 원래 상태
    private Transform pcParent;
    private Vector3 pcPosition;
    private Quaternion pcRotation;
    private Vector3 pcScale;
    private Vector2 pcSize;

    /// <summary>헤드셋을 쓰면 VR 배치로 바꿉니다. 처음이면 만들고, PC 로 되돌렸던 것이면 다시 VR 로 바꿉니다.</summary>
    public static void Apply()
    {
        MainMenuVrLayout existing = FindFirstObjectByType<MainMenuVrLayout>();
        if (existing != null)
        {
            existing.SetVr(true);
            return;
        }

        MainMenuManager manager = FindFirstObjectByType<MainMenuManager>(FindObjectsInactive.Include);
        Canvas menuCanvas = manager != null ? manager.GetComponentInParent<Canvas>(true) : null;
        if (menuCanvas != null) menuCanvas = menuCanvas.rootCanvas;
        OVRCameraRig rig = FindFirstObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        if (menuCanvas == null || rig == null || rig.centerEyeAnchor == null)
        {
            Debug.LogWarning("[MainMenuVrLayout] 메뉴 캔버스나 Meta 리그(OVRCameraRig)를 찾지 못했습니다.");
            return;
        }

        new GameObject("MainMenuVrLayout").AddComponent<MainMenuVrLayout>().Build(menuCanvas, rig);
    }

    /// <summary>헤드셋을 벗으면 PC 화면으로 되돌립니다.</summary>
    public static void ToPc()
    {
        MainMenuVrLayout existing = FindFirstObjectByType<MainMenuVrLayout>();
        if (existing != null) existing.SetVr(false);
    }

    private void Build(Canvas menuCanvas, OVRCameraRig rig)
    {
        canvas = menuCanvas;
        pcCamera = canvas.worldCamera != null && !canvas.worldCamera.transform.IsChildOf(rig.transform)
            ? canvas.worldCamera
            : FindPcCamera(rig);
        vrCamera = rig.centerEyeAnchor.GetComponent<Camera>();
        rigObject = rig.gameObject;

        RectTransform t = (RectTransform)canvas.transform;
        pcParent = t.parent;
        pcPosition = t.localPosition;
        pcRotation = t.localRotation;
        pcScale = t.localScale;
        pcSize = t.sizeDelta;

        group = new GameObject("MainMenuWindowGroup").transform;
        fog = new FogSphere();
        CreateRoundMask();
        Image barImage;
        RectTransform barHit;
        barCanvas = CreateBarCanvas(canvas.gameObject.layer, out barImage, out barHit);

        // 인트로 중이면 창을 크게, 이동바는 숨깁니다(창이 독서대 자리에 내려앉은 뒤 나타남).
        bool intro = IntroDarkness > 0f;
        windowScale = intro ? IntroScale : 1f;
        barCanvas.gameObject.SetActive(!intro);

        MoveToVr();
        IsdkCanvasInput.Attach(canvas, 24f, enablePoke: true);
        IsdkCanvasInput.Attach(barCanvas, 8f, enablePoke: true);

        // 인트로 중이면 정면에 똑바로, 아니면 바로 독서대 자리에.
        placement = HudWindowPlacement.AttachGroup(group.gameObject, intro ? IntroOffset : LecternOffset, barHit.gameObject, barImage);
        placement.FaceHead = true;
        placement.ScaleWithDistance = false;
        lastDarkness = IntroDarkness;
        vr = true;
    }

    private static Camera FindPcCamera(OVRCameraRig rig)
    {
        foreach (Camera camera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!camera.transform.IsChildOf(rig.transform) && camera.CompareTag("MainCamera")) return camera;
        return null;
    }

    private void SetVr(bool toVr)
    {
        if (vr == toVr) return;
        vr = toVr;
        if (toVr)
        {
            MoveToVr();
            if (placement != null) placement.RequestRecenter();
            settledDistance = -1f;
        }
        else
        {
            MoveToPc();
        }
    }

    private void MoveToVr()
    {
        RectTransform t = (RectTransform)canvas.transform;
        t.SetParent(group, false);
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one * (MetersPerPixel * windowScale);
        t.sizeDelta = WindowSize;

        roundMaskImage.enabled = true;
        roundMask.enabled = true;

        // PC 에서는 꺼 둔 Meta 리그(HybridVRUIBootstrap)를 켭니다.
        if (rigObject != null) rigObject.SetActive(true);
        UseCamera(vrCamera, pcCamera);
        canvas.worldCamera = vrCamera;
        barCanvas.worldCamera = vrCamera;
        backdrop.Enable(vrCamera);

        SetInputActive(canvas.transform, true);
        group.gameObject.SetActive(true);
        PlaceBarCanvas();
    }

    private void MoveToPc()
    {
        RectTransform t = (RectTransform)canvas.transform;
        t.SetParent(pcParent, false);
        t.localPosition = pcPosition;
        t.localRotation = pcRotation;
        t.localScale = pcScale;
        t.sizeDelta = pcSize;

        roundMask.enabled = false;
        roundMaskImage.enabled = false;
        fog.Hide();
        backdrop.Disable();
        UseCamera(pcCamera, vrCamera);
        canvas.worldCamera = pcCamera;
        // 리그는 눈 카메라를 스스로 다시 켜서 모니터 화면을 덮으므로 PC 화면에서는 통째로 끕니다.
        if (rigObject != null) rigObject.SetActive(false);

        SetInputActive(canvas.transform, false);
        group.gameObject.SetActive(false);
    }

    /// <summary>그릴 카메라를 바꾸고, 소리 듣는 곳(AudioListener)도 같이 옮깁니다(둘 다 켜져 있으면 경고가 납니다).</summary>
    private static void UseCamera(Camera on, Camera off)
    {
        if (off != null)
        {
            off.enabled = false;
            AudioListener listener = off.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = false;
        }
        if (on != null)
        {
            on.enabled = true;
            AudioListener listener = on.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = true;
        }
    }

    private static void SetInputActive(Transform canvasTransform, bool active)
    {
        Transform input = canvasTransform.Find("ISDK Input");
        if (input != null) input.gameObject.SetActive(active);
    }

    private void LateUpdate()
    {
        if (!vr) return;
        float darkness = FogDarkness();
        // 인트로 배경 판(IntroBackground)은 PC 처럼 캔버스보다 넓게 깔린 그대로 두고, 둥근 마스크가 창 모양으로 자릅니다.
        // 창 크기에 딱 맞게 줄이면 판의 대각선(사각형을 이루는 삼각형 두 개의 경계)이 뒤의 식당 배경 그림 대각선과 정확히 겹쳐,
        // 헤드셋 화면에서 그 선을 따라 배경이 새어 대각선 실선이 보였습니다(2026-11-30 헤드셋에서 확인).

        // 창 둘레부터 바깥으로 안개가 걷히듯 현실이 드러납니다(PC 인트로 배경이 걷히는 것과 같은 순간·속도, 같은 색).
        Camera head = vrCamera;
        if (head != null && group != null)
            fog.Update(head.transform.position, group.position - head.transform.position, darkness, IntroColor);

        // 다 걷히는 순간 창이 독서대 자리로 내려오며 기울어집니다.
        if (lastDarkness > 0f && darkness <= 0f && placement != null)
        {
            placement.MoveDefaultTo(LecternOffset, SettleSeconds);
            shrinkStart = Time.unscaledTime;
        }
        lastDarkness = darkness;
        ShrinkToLectern();

        FollowIfTooFar(head, darkness);

        // 위저드로 넘어갈 때 위저드 창이 처음 이 자리·각도에서 뜨도록 지금 자리를 기억합니다(2026-12-01).
        if (placement != null && placement.Placed && darkness <= 0f && shrinkStart < 0f && !placement.IsGliding)
            LastWindowOffset = placement.Offset;
    }

    /// <summary>
    /// 메인메뉴 창이 마지막으로 놓여 있던 자리(머리 기준: x 오른쪽, y 위, z 앞, m). 아직 없으면 null.
    /// 위저드(WizardVrLayout)가 처음 이 자리·각도·크기로 떠서 화면 전환이 자연스럽게 이어지게 씁니다(2026-12-01).
    /// </summary>
    public static Vector3? LastWindowOffset { get; private set; }

    /// <summary>메인메뉴 창 캔버스 1px 의 공간 크기(m). 위저드 창을 같은 크기로 띄울 때 씁니다.</summary>
    public const float WindowMetersPerPixel = MetersPerPixel;

    /// <summary>독서대 자리로 내려가는 동안(SettleSeconds) 창을 인트로 크기에서 원래 크기로 줄이고, 다 줄면 이동바를 보입니다.</summary>
    private void ShrinkToLectern()
    {
        if (shrinkStart < 0f) return;
        float t = Mathf.Clamp01((Time.unscaledTime - shrinkStart) / SettleSeconds);
        windowScale = Mathf.Lerp(IntroScale, 1f, Mathf.SmoothStep(0f, 1f, t));
        canvas.transform.localScale = Vector3.one * (MetersPerPixel * windowScale);
        if (t < 1f) return;
        shrinkStart = -1f;
        barCanvas.gameObject.SetActive(true);
    }

    /// <summary>
    /// 안개 진하기(0~1). 인트로 배경이 걷히기 전에는 1, 걷히기 시작하면(IntroDarkness 가 1 아래로) 그때부터 RevealSeconds 동안
    /// 부드럽게 0 으로. 인트로가 없거나 이미 끝났으면 0.
    /// </summary>
    private float FogDarkness()
    {
        float intro = IntroDarkness;
        if (revealStart < 0f)
        {
            if (intro >= 1f) return 1f;
            if (intro <= 0f && lastDarkness <= 0f) return 0f;
            revealStart = Time.unscaledTime;
        }
        float t = (Time.unscaledTime - revealStart) / RevealSeconds;
        return 1f - Mathf.SmoothStep(0f, 1f, t);
    }

    /// <summary>창을 놓아 둔 거리보다 0.6m 넘게 멀어지면 지금 앞의 독서대 자리로 미끄러져 따라옵니다(인트로 중에는 안 함).</summary>
    private void FollowIfTooFar(Camera head, float darkness)
    {
        if (placement == null || head == null || darkness > 0f || !placement.Placed) return;
        bool busy = placement.IsManipulated || placement.IsGliding;
        float distance = Vector3.Distance(head.transform.position, group.position);
        if (busy)
        {
            wasBusy = true;
            return;
        }
        // 옮기기·미끄러지기를 막 마쳤거나 처음이면 지금 거리를 '놓아 둔 거리'로 삼습니다.
        if (wasBusy || settledDistance < 0f)
        {
            wasBusy = false;
            settledDistance = distance;
            return;
        }
        if (distance > settledDistance + FollowSlack) placement.GlideToDefault(FollowSeconds);
    }


    private void OnDestroy()
    {
        backdrop.Destroy();
        if (fog != null) fog.Destroy();
        if (group != null) Destroy(group.gameObject);
    }

    /// <summary>
    /// 메뉴 캔버스 맨 위(뿌리)에 둥근 판 + 마스크를 붙여, 안의 그림(식당 배경 등)을 둥근 모서리로 자릅니다(VR 에서만 켬).
    /// 판 자체는 그리지 않고 모양만 씁니다.
    /// </summary>
    private void CreateRoundMask()
    {
        roundMaskImage = canvas.GetComponent<Image>();
        if (roundMaskImage == null) roundMaskImage = canvas.gameObject.AddComponent<Image>();
        WizardSkin.MakeRounded(roundMaskImage, CornerRadiusPixels);
        roundMaskImage.color = Color.white;
        roundMaskImage.raycastTarget = false;
        roundMask = canvas.GetComponent<Mask>();
        if (roundMask == null) roundMask = canvas.gameObject.AddComponent<Mask>();
        roundMask.showMaskGraphic = false;
        roundMaskImage.enabled = false;
        roundMask.enabled = false;
    }

    /// <summary>
    /// 이동 막대는 메뉴 창의 둥근 마스크 밖(창 아래)에 있어야 해서 따로 작은 캔버스로 만들어 묶음에 넣습니다.
    /// </summary>
    private Canvas CreateBarCanvas(int layer, out Image barImage, out RectTransform barHit)
    {
        GameObject canvasObject = new GameObject("MainMenuMoveBar", typeof(RectTransform));
        canvasObject.layer = layer;
        Canvas barCanvasComponent = canvasObject.AddComponent<Canvas>();
        barCanvasComponent.renderMode = RenderMode.WorldSpace;
        canvasObject.AddComponent<GraphicRaycaster>();
        RectTransform rect = (RectTransform)canvasObject.transform;
        rect.SetParent(group, false);
        rect.sizeDelta = new Vector2(BarHitWidth, BarHitHeight);
        rect.localScale = Vector3.one * MetersPerPixel;

        GameObject hitObject = new GameObject("MoveBarHit", typeof(RectTransform), typeof(Image));
        hitObject.layer = layer;
        barHit = (RectTransform)hitObject.transform;
        barHit.SetParent(rect, false);
        barHit.anchorMin = Vector2.zero;
        barHit.anchorMax = Vector2.one;
        barHit.offsetMin = barHit.offsetMax = Vector2.zero;
        Image hitImage = hitObject.GetComponent<Image>();
        hitImage.color = new Color(1f, 1f, 1f, 0f);
        hitImage.raycastTarget = true;

        GameObject barObject = new GameObject("MoveBar", typeof(RectTransform), typeof(Image));
        barObject.layer = layer;
        RectTransform barRect = (RectTransform)barObject.transform;
        barRect.SetParent(rect, false);
        barRect.anchorMin = barRect.anchorMax = new Vector2(0.5f, 1f);
        barRect.pivot = new Vector2(0.5f, 1f);
        barRect.anchoredPosition = Vector2.zero;
        barRect.sizeDelta = new Vector2(BarWidth, BarHeight);
        barImage = barObject.GetComponent<Image>();
        WizardSkin.MakeRounded(barImage, Mathf.RoundToInt(BarHeight * 0.5f));
        barImage.color = HudTheme.Get(HudTheme.Role.Bar);
        barImage.raycastTarget = false;
        return barCanvasComponent;
    }

    /// <summary>막대 캔버스를 창 아래 가운데(HUD 창과 같은 간격)에 둡니다.</summary>
    private void PlaceBarCanvas()
    {
        Transform t = barCanvas.transform;
        float windowBottom = -WindowSize.y * 0.5f * MetersPerPixel;
        t.localPosition = new Vector3(0f, windowBottom - (BarGap + BarHitHeight * 0.5f) * MetersPerPixel, 0f);
        t.localRotation = Quaternion.identity;
    }

    /// <summary>
    /// 머리를 둘러싼 안쪽 구(반지름 5m). 꼭짓점마다 진하기를 정해, 창 방향부터 바깥으로 둥글게 걷히게 합니다.
    /// 셰이더를 새로 만들지 않고 꼭짓점 색(UI/Default 가 지원)으로 그려 안드로이드에서도 가볍습니다(꼭짓점 약 560개).
    /// 창(투명 순서 3000)보다 먼저 그려지도록 순서를 2500 으로 둡니다.
    /// </summary>
    private sealed class FogSphere
    {
        private const float Radius = 5f;
        private const int Rings = 16;
        private const int Segments = 32;
        // 걷히는 경계의 부드러운 폭(도)
        private const float Soft = 50f;

        private GameObject sphere;
        private Mesh mesh;
        private Material material;
        private Vector3[] directions;
        private Color32[] colors;
        private float shownDarkness = -1f;
        private Vector3 shownWindowDirection;
        private Color shownColor;

        public void Update(Vector3 headPosition, Vector3 windowDirection, float darkness, Color color)
        {
            if (darkness <= 0f)
            {
                Hide();
                return;
            }
            if (sphere == null) Create();
            if (!sphere.activeSelf) sphere.SetActive(true);
            sphere.transform.position = headPosition;

            Vector3 forward = windowDirection.sqrMagnitude > 0.0001f ? windowDirection.normalized : Vector3.forward;
            if (Mathf.Approximately(darkness, shownDarkness) && Vector3.Angle(forward, shownWindowDirection) < 0.5f &&
                color == shownColor) return;
            shownDarkness = darkness;
            shownWindowDirection = forward;
            shownColor = color;

            // 색은 재질 색(_Color)으로 칠하되, 인트로 판(UI)이 실제로 그려지는 색과 똑같이 맞춥니다.
            // 리니어 색 공간에서 UI 캔버스는 꼭짓점 색을 리니어로 바꾼 뒤 8비트로 담기 때문에, 아주 어두운 인트로 배경색
            // (0.04, 0.05, 0.07 → 화면 #0A0D12)이 반올림되어 화면에 #0D0D16 으로 그려집니다. 재질 색은 그런 반올림이 없어
            // 그대로 칠하면 창 안(#0D0D16)과 바깥(#0A0D12)이 달라 보였습니다. 그래서 같은 반올림을 거친 색으로 칠합니다.
            material.color = AsCanvasDraws(color);
            // 걷힌 반경(도): 진하기 1 이면 0(전부 가림), 0 이면 180+부드러운 폭(전부 걷힘). 꼭짓점에는 투명도만 담습니다.
            float reveal = (1f - darkness) * (180f + Soft);
            for (int i = 0; i < directions.Length; i++)
            {
                float angle = Vector3.Angle(forward, directions[i]);
                float alpha = Mathf.Clamp01((angle - (reveal - Soft)) / Soft);
                colors[i] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            mesh.colors32 = colors;
        }

        /// <summary>UI 캔버스가 이 색을 실제로 그리는 색(리니어로 바꿔 8비트로 반올림한 값). 감마 색 공간이면 그대로입니다.</summary>
        private static Color AsCanvasDraws(Color color)
        {
            if (QualitySettings.activeColorSpace != ColorSpace.Linear) return new Color(color.r, color.g, color.b, 1f);
            return new Color(Quantized(color.r), Quantized(color.g), Quantized(color.b), 1f);
        }

        private static float Quantized(float gamma)
        {
            float linear = Mathf.Round(Mathf.GammaToLinearSpace(gamma) * 255f) / 255f;
            return Mathf.LinearToGammaSpace(linear);
        }

        public void Hide()
        {
            if (sphere != null && sphere.activeSelf) sphere.SetActive(false);
            shownDarkness = -1f;
        }

        public void Destroy()
        {
            if (sphere != null) Object.Destroy(sphere);
            if (mesh != null) Object.Destroy(mesh);
            if (material != null) Object.Destroy(material);
        }

        private void Create()
        {
            sphere = new GameObject("IntroFogSphere");
            mesh = new Mesh { name = "IntroFogSphere" };
            int count = (Rings + 1) * (Segments + 1);
            Vector3[] vertices = new Vector3[count];
            directions = new Vector3[count];
            colors = new Color32[count];
            int v = 0;
            for (int ring = 0; ring <= Rings; ring++)
            {
                float polar = Mathf.PI * ring / Rings;
                for (int s = 0; s <= Segments; s++)
                {
                    float azimuth = 2f * Mathf.PI * s / Segments;
                    Vector3 direction = new Vector3(Mathf.Sin(polar) * Mathf.Cos(azimuth), Mathf.Cos(polar),
                        Mathf.Sin(polar) * Mathf.Sin(azimuth));
                    directions[v] = direction;
                    vertices[v] = direction * Radius;
                    colors[v] = new Color32(0, 0, 0, 255);
                    v++;
                }
            }

            int[] triangles = new int[Rings * Segments * 6];
            int t = 0;
            for (int ring = 0; ring < Rings; ring++)
            {
                for (int s = 0; s < Segments; s++)
                {
                    int a = ring * (Segments + 1) + s;
                    int b = a + Segments + 1;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                    triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
                }
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.colors32 = colors;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * Radius * 2f);

            sphere.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = sphere.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // UI/Default: 꼭짓점 색·투명도를 쓰고 양면을 그립니다(구 안쪽에서 보임). 앞뒤 그리기 순서는 창보다 먼저.
            material = new Material(Shader.Find("UI/Default")) { renderQueue = 2500 };
            renderer.sharedMaterial = material;
        }
    }
}

using Simulation;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 위저드(설정 화면) VR 배치(2026-11-23, 시안: 왼쪽 '우리 가게' 창은 안쪽으로 꺾고, 오른쪽 '운영 설정' 창은 정면).
/// PC 화면용 캔버스(NodeCanvas, 1920×1080 화면 전체)를 그대로 쓰고, 헤드셋이 켜져 있을 때만
/// 월드 공간 캔버스로 나눕니다. 안의 배치(앵커)는 1920×1080 기준 그대로라 PC 와 같은 모양입니다.
/// - 오른쪽 창: NodeCanvas 자체(보이는 카드는 Right_Panel/WizardSettingsRoot)
/// - 왼쪽 창: 새 캔버스로 Left_Panel 을 옮기고 안쪽으로 꺾음
/// - 재료 창: 재료 패널(Ingred_box)·가림막(Ingred_Blocker)은 오른쪽 창 바로 앞(4cm) 캔버스로 옮김.
///   PC 에서는 왼쪽 패널 오른쪽에 겹쳐 뜨는데, 꺾인 왼쪽 창에 두면 오른쪽 창 뒤로 들어가 가려지기 때문입니다.
/// - 레이·손가락 입력: IsdkCanvasInput
/// - 창 옮기기(2026-11-28): 세 창을 한 묶음(WizardWindowGroup)에 넣어 오른쪽 창 아래 이동 막대 하나로 함께 옮깁니다.
///   왼쪽 창·재료 창은 꺾인 모양 그대로 오른쪽 창에 붙어 다닙니다. 옮기는 방식은 결과 보고서·상태 창과 같습니다
///   (HudWindowPlacement: 셀카봉처럼 잡아 옮기기, 밀고 당기기, 늘 나를 바라봄). 위저드에는 배치 방식 설정이 없어
///   늘 직접 놓기(월드 고정)입니다. 처음 자리는 헤드셋을 쓰고 앞을 볼 때 머리 정면이고,
///   화면 다시 맞추기(리센터)를 하면 지금 보는 방향의 처음 자리로 돌아옵니다.
/// - PC ↔ VR 전환(2026-11-28): 헤드셋을 쓰면 VR(Apply), 벗으면 PC 화면(ToPc)으로 바꿉니다. 처음 VR 로 바꿀 때 원래(PC) 상태를
///   기억해 두었다가 되돌리고, 다시 쓰면 지금 보는 방향의 처음 자리에 공간 창을 놓습니다.
/// - 뒤 배경(2026-11-29): VR 일 때는 창 뒤로 현실(패스스루)이 보입니다. PC 화면에서는 원래 배경입니다.
/// HybridVRUIBootstrap 이 위저드에서 헤드셋 상태를 보고 부릅니다.
/// </summary>
public sealed class WizardVrLayout : MonoBehaviour
{
    /// <summary>
    /// 캔버스 1px 의 공간 크기(m). 오른쪽 카드(1376px)가 약 1.4m 가 됩니다.
    /// 2026-11-30 퀘스트에서 드롭다운을 손가락으로 누르기 어려워 0.0008 → 0.001 로 25% 키움.
    /// </summary>
    private const float MetersPerPixel = 0.001f;
    /// <summary>오른쪽 창까지의 거리(m).</summary>
    private const float Distance = 1.3f;
    /// <summary>창 가운데를 눈높이보다 이만큼 아래에 둡니다(m).</summary>
    private const float Drop = 0.12f;
    /// <summary>왼쪽 창을 안쪽으로 꺾는 각도(도).</summary>
    private const float LeftFoldDegrees = 28f;
    /// <summary>두 창 사이 틈(m). 오른쪽 카드에 원래 22px(약 1.8cm) 여백이 있어 조금만 더 띄웁니다.</summary>
    private const float Gap = 0.01f;
    /// <summary>재료 창을 오른쪽 창보다 이만큼 앞(눈 쪽)에 둡니다(m).</summary>
    private const float IngredientForward = 0.04f;

    // 이동 막대(처음 뜬 크기 기준 실제 mm). HUD 창의 80×8mm 는 위저드처럼 큰 창 아래에서 너무 작아 키움(2026-12-01).
    private const float BarWidthMm = 200f;
    private const float BarHeightMm = 12f;
    private const float BarGapMm = 16f;
    // 막대 둘레의 잡기 판정
    private const float BarHitWidthMm = 320f;
    private const float BarHitHeightMm = 60f;
    // 모서리 크기 손잡이(2026-12-01): 카드 네 모서리 바깥의 짧은 곡선. 평소에는 숨고 포인터가 둘레 판정에 들어오면 보입니다.
    private const int CardCornerRadiusPx = 24;   // 카드(WizardSettingsRoot) 모서리 둥글기(BlockEditorWizardPanel 과 같음)
    private const float CornerThicknessMm = 10f;
    private const float CornerGapMm = 14f;
    private const float CornerHitMm = 120f;      // 모서리 둘레 잡기·보이기 판정(정사각형)
    private const float CornerHitInsetMm = 16f;  // 판정이 카드 안쪽으로 들어오는 만큼(카드 내용 클릭을 막지 않게 작게)

    // 실제 mm → 캔버스 px. 처음 뜬 크기(배율) 기준으로 정합니다.
    private float pxPerMm = 1f;
    private float BarWidth => BarWidthMm * pxPerMm;
    private float BarHeight => BarHeightMm * pxPerMm;
    private float BarGap => BarGapMm * pxPerMm;
    private readonly RectTransform[] cornerHits = new RectTransform[4];
    private readonly RectTransform[] cornerArcs = new RectTransform[4];

    private static readonly Vector2 CanvasSize = new Vector2(1920f, 1080f);
    private static readonly Vector3[] Corners = new Vector3[4];

    private Transform group;
    private HudWindowPlacement placement;
    private Canvas rightCanvas;
    private Canvas leftCanvas;
    private Canvas ingredientCanvas;
    private RectTransform rightPanelObject;
    private RectTransform leftPanel;
    private RectTransform rightBar;
    private RectTransform rightBarHit;
    private Transform ingredientInput;
    private Transform ingredientBlocker;
    private bool vr;
    // VR 로 바꾼 직후 몇 프레임은 카드 크기가 잡히는 중일 수 있어 묶음 안 배치를 다시 맞춥니다.
    private int arrangeFrames;

    // PC 화면으로 되돌릴 때 쓰는 원래 상태(2026-11-28)
    private static readonly string[] IngredientChildren = { "Ingred_Blocker", "Ingred_box" };
    private Transform pcParent;
    private RenderMode pcRenderMode;
    private Camera pcWorldCamera;
    private Vector2 pcSizeDelta;
    private Vector2 pcPivot;
    private Vector3 pcScale;
    private bool pcScalerEnabled;
    private bool pcLayoutEnabled;
    private bool pcPageBackgroundEnabled;
    private int leftSiblingIndex;
    private readonly int[] ingredientSiblingIndex = new int[2];
    private readonly Transform[] ingredientChildren = new Transform[2];
    private Sprite pcLeftSprite;
    private Image.Type pcLeftType;
    private float pcLeftPixelsPerUnit;
    private HorizontalLayoutGroup layout;
    private CanvasScaler scaler;
    private Image pageBackground;
    private Image leftImage;

    /// <summary>헤드셋을 쓰면 VR 배치(공간 창)로 바꿉니다. 처음이면 만들고, PC 로 되돌렸던 것이면 다시 VR 로 바꿉니다.</summary>
    public static void Apply()
    {
        WizardVrLayout existing = FindFirstObjectByType<WizardVrLayout>();
        if (existing != null)
        {
            existing.SetVr(true);
            return;
        }

        Canvas nodeCanvas = null;
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (canvas.isRootCanvas && canvas.transform.Find("Right_Panel") != null)
            {
                nodeCanvas = canvas;
                break;
            }
        }

        if (nodeCanvas == null)
        {
            Debug.LogWarning("[WizardVrLayout] 위저드 캔버스(Right_Panel 이 있는 캔버스)를 찾지 못했습니다.");
            return;
        }

        new GameObject("WizardVrLayout").AddComponent<WizardVrLayout>().Build(nodeCanvas);
    }

    /// <summary>헤드셋을 벗으면(헤드셋 꺼짐) PC 화면(화면 전체 캔버스)으로 되돌립니다(2026-11-28).</summary>
    public static void ToPc()
    {
        WizardVrLayout existing = FindFirstObjectByType<WizardVrLayout>();
        if (existing != null) existing.SetVr(false);
    }

    /// <summary>처음 한 번: 원래(PC) 상태를 기억하고, 공간 창용 캔버스·묶음·이동 막대·레이 입력을 만든 뒤 VR 로 바꿉니다.</summary>
    private void Build(Canvas nodeCanvas)
    {
        rightCanvas = nodeCanvas;
        layout = nodeCanvas.GetComponent<HorizontalLayoutGroup>();
        scaler = nodeCanvas.GetComponent<CanvasScaler>();
        rightPanelObject = (RectTransform)nodeCanvas.transform.Find("Right_Panel");
        pageBackground = rightPanelObject != null ? rightPanelObject.GetComponent<Image>() : null;
        leftPanel = (RectTransform)nodeCanvas.transform.Find("Left_Panel");
        leftImage = leftPanel != null ? leftPanel.GetComponent<Image>() : null;
        for (int i = 0; i < IngredientChildren.Length; i++)
            ingredientChildren[i] = nodeCanvas.transform.Find(IngredientChildren[i]);

        RememberPcState();

        leftCanvas = NewWindowCanvas("WizardLeftWindow", nodeCanvas.gameObject.layer, 0);
        ingredientCanvas = NewWindowCanvas("WizardIngredientWindow", nodeCanvas.gameObject.layer, 10);
        group = new GameObject("WizardWindowGroup").transform;
        leftCanvas.transform.SetParent(group, false);
        ingredientCanvas.transform.SetParent(group, false);

        // 처음 자리·크기(2026-12-01): 메인메뉴에서 넘어왔으면 메인메뉴 창이 있던 자리·각도·크기 그대로 띄워 전환이 자연스럽게 이어지게 합니다.
        // (메인메뉴 창처럼 눈을 향해 비스듬히 = FaceHead. 캔버스 1px 이 메인메뉴 창과 같은 실제 크기가 되도록 배율을 맞춤)
        // 위저드를 바로 연 경우(에디터 등)는 원래대로 정면 1.3m.
        Vector3 startOffset = new Vector3(0f, -Drop, Distance);
        float startScale = 1f;
        bool fromMenu = MainMenuVrLayout.LastWindowOffset.HasValue;
        if (fromMenu)
        {
            startOffset = MainMenuVrLayout.LastWindowOffset.Value;
            float distance = Mathf.Max(0.1f, startOffset.magnitude);
            // HudWindowPlacement 는 거리에 따라 키우므로(0.7~2.5m), 그 배율을 나눠 처음 크기가 메인메뉴 창과 같게 합니다.
            float distanceFactor = Mathf.Clamp(distance, HudWindowPlacement.ScaleNear, HudWindowPlacement.ScaleFar) / distance;
            startScale = MainMenuVrLayout.WindowMetersPerPixel / MetersPerPixel / distanceFactor;
        }
        float startMetersPerPixel = MetersPerPixel * (fromMenu ? MainMenuVrLayout.WindowMetersPerPixel / MetersPerPixel : 1f);
        pxPerMm = 0.001f / startMetersPerPixel;

        // 이동 막대(하나, 오른쪽 카드 아래). Right_Panel 안에 두면 위저드가 지워 버리므로(EnforceWizardOnly) 캔버스 바로 아래에 둡니다.
        rightBar = AddMoveBar(rightCanvas.transform);
        rightBarHit = AddMoveBarHit(rightCanvas.transform);
        AddCornerHandles();

        MoveToVr();

        // 레이 입력은 월드 공간 캔버스에만 붙으므로 VR 로 옮긴 뒤 붙입니다.
        IsdkCanvasInput.Attach(rightCanvas, 40f, enablePoke: true);
        IsdkCanvasInput.Attach(leftCanvas, 40f, enablePoke: true);
        IsdkCanvasInput.Attach(ingredientCanvas, 40f, enablePoke: true);

        placement = HudWindowPlacement.AttachGroup(group.gameObject, startOffset,
            rightBarHit.gameObject, rightBar.GetComponent<Image>(), startScale);
        placement.FaceHead = fromMenu;
        for (int i = 0; i < 4; i++)
            placement.AddGroupResizeHandle(cornerHits[i].gameObject, cornerArcs[i].GetComponent<Image>(), true);
        vr = true;
    }

    /// <summary>카드 네 모서리 바깥에 크기 손잡이(곡선 그림 + 둘레 잡기 판정)를 만듭니다. 자리는 PlaceBars 가 매 프레임 맞춥니다.</summary>
    private void AddCornerHandles()
    {
        int gap = Mathf.RoundToInt(CornerGapMm * pxPerMm);
        int thickness = Mathf.Max(2, Mathf.RoundToInt(CornerThicknessMm * pxPerMm));
        int radius = CardCornerRadiusPx + gap;
        Sprite arc = HudWindow.CornerArc(radius, thickness);
        float arcSize = radius + thickness + 2f;
        float hitSize = CornerHitMm * pxPerMm;
        for (int i = 0; i < 4; i++)
        {
            GameObject hit = new GameObject("CornerHandleHit" + i, typeof(RectTransform), typeof(Image));
            hit.layer = rightCanvas.gameObject.layer;
            RectTransform hitRect = (RectTransform)hit.transform;
            hitRect.SetParent(rightCanvas.transform, false);
            hitRect.anchorMin = hitRect.anchorMax = new Vector2(0.5f, 0.5f);
            hitRect.sizeDelta = new Vector2(hitSize, hitSize);
            hit.AddComponent<LayoutElement>().ignoreLayout = true;
            Image hitImage = hit.GetComponent<Image>();
            hitImage.color = new Color(1f, 1f, 1f, 0f);
            hitImage.raycastTarget = true;
            cornerHits[i] = hitRect;

            GameObject handle = new GameObject("CornerHandle" + i, typeof(RectTransform), typeof(Image));
            handle.layer = rightCanvas.gameObject.layer;
            RectTransform rect = (RectTransform)handle.transform;
            rect.SetParent(rightCanvas.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            // 그림의 오른쪽 아래가 곡선 중심입니다(HudWindow.AddCornerHandles 와 같음). 그 점을 기준으로 돌려 네 모서리에 맞춥니다.
            rect.pivot = new Vector2(1f, 0f);
            rect.sizeDelta = new Vector2(arcSize, arcSize);
            rect.localEulerAngles = new Vector3(0f, 0f, -90f * i);
            handle.AddComponent<LayoutElement>().ignoreLayout = true;
            Image image = handle.GetComponent<Image>();
            image.sprite = arc;
            image.raycastTarget = false;
            image.color = HudTheme.Get(HudTheme.Role.Bar);
            image.canvasRenderer.SetAlpha(0f);
            cornerArcs[i] = rect;
        }
    }

    /// <summary>
    /// 모서리 손잡이를 카드 모서리에 맞춥니다. 순서: 왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래.
    /// 판정은 카드 모서리에서 바깥쪽으로 펼치고 안쪽으로는 조금만 들어옵니다(카드 내용 클릭을 막지 않게).
    /// </summary>
    private void PlaceCornerHandles(RectTransform card)
    {
        Transform canvas = rightCanvas.transform;
        card.GetWorldCorners(Corners);
        // GetWorldCorners 순서: 왼쪽 아래, 왼쪽 위, 오른쪽 위, 오른쪽 아래 → 손잡이 순서(왼위, 오위, 오아, 왼아)로
        Vector2[] points =
        {
            canvas.InverseTransformPoint(Corners[1]),
            canvas.InverseTransformPoint(Corners[2]),
            canvas.InverseTransformPoint(Corners[3]),
            canvas.InverseTransformPoint(Corners[0])
        };
        // 각 모서리에서 카드 안쪽 방향(x, y)
        Vector2[] inward = { new Vector2(1f, -1f), new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) };
        float inset = CornerHitInsetMm * pxPerMm;
        for (int i = 0; i < 4; i++)
        {
            if (cornerHits[i] == null) continue;
            cornerArcs[i].anchoredPosition = points[i] + inward[i] * CardCornerRadiusPx;
            // 판정 사각형: 안쪽 모서리가 카드 모서리에서 inset 만큼 안쪽, 나머지는 바깥으로
            cornerHits[i].pivot = new Vector2(inward[i].x > 0f ? 1f : 0f, inward[i].y > 0f ? 1f : 0f);
            cornerHits[i].anchoredPosition = points[i] + inward[i] * inset;
        }
    }

    private void RememberPcState()
    {
        RectTransform rect = (RectTransform)rightCanvas.transform;
        pcParent = rect.parent;
        pcRenderMode = rightCanvas.renderMode;
        pcWorldCamera = rightCanvas.worldCamera;
        pcSizeDelta = rect.sizeDelta;
        pcPivot = rect.pivot;
        pcScale = rect.localScale;
        pcScalerEnabled = scaler != null && scaler.enabled;
        pcLayoutEnabled = layout != null && layout.enabled;
        pcPageBackgroundEnabled = pageBackground != null && pageBackground.enabled;
        if (leftPanel != null) leftSiblingIndex = leftPanel.GetSiblingIndex();
        for (int i = 0; i < ingredientChildren.Length; i++)
            if (ingredientChildren[i] != null) ingredientSiblingIndex[i] = ingredientChildren[i].GetSiblingIndex();
        if (leftImage != null)
        {
            pcLeftSprite = leftImage.sprite;
            pcLeftType = leftImage.type;
            pcLeftPixelsPerUnit = leftImage.pixelsPerUnitMultiplier;
        }
    }

    /// <summary>PC 화면 ↔ VR 공간 창. 같은 상태로 다시 부르면 아무것도 하지 않습니다.</summary>
    private void SetVr(bool toVr)
    {
        if (vr == toVr) return;
        vr = toVr;
        if (toVr)
        {
            MoveToVr();
            // 지금 보는 방향의 처음 자리에 다시 놓습니다.
            if (placement != null) placement.RequestRecenter();
        }
        else
        {
            MoveToPc();
        }
    }

    /// <summary>화면 전체 캔버스를 공간 창 세 개(오른쪽·왼쪽·재료)로 나눠 묶음에 넣습니다.</summary>
    private void MoveToVr()
    {
        // Right_Panel 의 바탕(페이지 색)은 공간에서 왼쪽 창을 가리므로 끕니다. 보이는 카드는 그 안의 WizardSettingsRoot 입니다.
        if (pageBackground != null) pageBackground.enabled = false;

        // NodeCanvas 의 가로 배치(HorizontalLayoutGroup)가 왼쪽 패널 500px + 오른쪽 패널 나머지로 나눕니다.
        // PC 화면에서는 이 배치가 화면 픽셀 폭으로 계산돼 있어(퀘스트 단독 실행이면 헤드셋 화면 폭 4128px → 오른쪽 3628px),
        // 그대로 굳히면 공간 창에서 카드가 옆으로 길게 늘어났습니다(2026-11-30 퀘스트 빌드에서 확인).
        // 그래서 먼저 공간 창 크기(1920×1080)로 바꾸고 가로 배치를 한 번 다시 계산한 뒤(왼쪽 500 + 오른쪽 1420) 고정합니다.
        // 고정하는 이유: 왼쪽 패널을 다른 캔버스로 옮기면 오른쪽 패널을 창 전체로 다시 늘리기 때문입니다.
        ToWorldSpace(rightCanvas);
        if (layout != null)
        {
            layout.enabled = true;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)rightCanvas.transform);
            layout.enabled = false;
        }
        rightCanvas.transform.SetParent(group, false);
        if (leftPanel != null) leftPanel.SetParent(leftCanvas.transform, false);
        foreach (Transform child in ingredientChildren)
            if (child != null) child.SetParent(ingredientCanvas.transform, false);

        // PC 에서는 화면 가장자리에 붙은 옆 막대라 각진 모서리지만, 공간에서는 떠 있는 창이라 HUD 창처럼 둥글게(24) 그립니다.
        if (leftImage != null) WizardSkin.MakeRounded(leftImage, 24);

        SetVrOnlyActive(true);
        group.gameObject.SetActive(true);
        SetPassthrough(true);
        PlaceBars();
        Arrange();
        arrangeFrames = 10;
    }

    /// <summary>공간 창을 원래 화면 전체 캔버스(PC 화면)로 되돌립니다.</summary>
    private void MoveToPc()
    {
        RectTransform rect = (RectTransform)rightCanvas.transform;
        rect.SetParent(pcParent, false);
        rightCanvas.renderMode = pcRenderMode;
        rightCanvas.worldCamera = pcWorldCamera;
        rect.sizeDelta = pcSizeDelta;
        rect.pivot = pcPivot;
        rect.localScale = pcScale;
        rect.localPosition = Vector3.zero;
        rect.localRotation = Quaternion.identity;
        if (scaler != null) scaler.enabled = pcScalerEnabled;

        // 왼쪽 패널·재료 창을 원래 자리(순서)로. 가로 배치는 순서대로 나누므로 순서를 맞춘 뒤 켭니다.
        if (leftPanel != null)
        {
            leftPanel.SetParent(rect, false);
            leftPanel.SetSiblingIndex(leftSiblingIndex);
        }
        for (int i = 0; i < ingredientChildren.Length; i++)
        {
            if (ingredientChildren[i] == null) continue;
            ingredientChildren[i].SetParent(rect, false);
            ingredientChildren[i].SetSiblingIndex(ingredientSiblingIndex[i]);
        }

        if (leftImage != null)
        {
            leftImage.sprite = pcLeftSprite;
            leftImage.type = pcLeftType;
            leftImage.pixelsPerUnitMultiplier = pcLeftPixelsPerUnit;
        }
        if (pageBackground != null) pageBackground.enabled = pcPageBackgroundEnabled;
        if (layout != null) layout.enabled = pcLayoutEnabled;

        SetVrOnlyActive(false);
        group.gameObject.SetActive(false);
        SetPassthrough(false);
    }

    // ───────────── 뒤 배경: 패스스루(2026-11-29) ─────────────
    // VR 위저드 창 뒤에는 현실(패스스루)이 보입니다(PassthroughBackdrop, 메인메뉴와 같이 씀). PC 화면으로 돌아가면 원래 하늘.
    private readonly PassthroughBackdrop backdrop = new PassthroughBackdrop();

    private void SetPassthrough(bool on)
    {
        if (!on)
        {
            backdrop.Disable();
            return;
        }

        // 헤드셋 눈 카메라(Meta 리그 CenterEyeAnchor)에 겁니다. Camera.main 은 MainCamera 태그가 붙은 왼쪽 눈 카메라를
        // 돌려줄 수 있어 쓰지 않습니다(메인메뉴 MainMenuVrLayout 과 같음).
        OVRCameraRig rig = FindFirstObjectByType<OVRCameraRig>();
        Camera eye = rig != null && rig.centerEyeAnchor != null ? rig.centerEyeAnchor.GetComponent<Camera>() : null;
        if (eye == null) eye = Camera.main;
        backdrop.Enable(eye);
        // 헤드셋 기록(logcat)에서 위저드 패스스루를 확인하기 위한 한 줄(2026-11-30).
        Debug.Log($"[WizardVrLayout] 패스스루 켬: 카메라={(eye != null ? eye.name : "없음")}, 켜짐={(eye != null && eye.enabled)}, 배경={(eye != null ? eye.clearFlags.ToString() : "-")}");
    }
    /// <summary>오른쪽 캔버스에 붙인 VR 전용(이동 막대·잡기 판정·레이 입력면)을 켜고 끕니다.</summary>
    private void SetVrOnlyActive(bool active)
    {
        if (rightBar != null) rightBar.gameObject.SetActive(active);
        if (rightBarHit != null) rightBarHit.gameObject.SetActive(active);
        for (int i = 0; i < 4; i++)
        {
            if (cornerHits[i] != null) cornerHits[i].gameObject.SetActive(active);
            if (cornerArcs[i] != null) cornerArcs[i].gameObject.SetActive(active);
        }
        Transform input = rightCanvas.transform.Find("ISDK Input");
        if (input != null) input.gameObject.SetActive(active);
    }

    private void OnDestroy()
    {
        if (group != null) Destroy(group.gameObject);
        backdrop.Destroy();
    }

    private void LateUpdate()
    {
        if (!vr) return;

        // 재료 창의 레이 입력면은 캔버스 전체 크기라, 켜 두면 재료 패널이 닫혀 있어도 바로 뒤 오른쪽 창을 앞에서 가려
        // 레이가 오른쪽 창에 닿지 않습니다(2026-11-23 헤드셋 확인). 재료 패널이 열려 있을 때(가림막이 켜졌을 때)만 켭니다.
        if (ingredientInput == null) ingredientInput = ingredientCanvas.transform.Find("ISDK Input");
        if (ingredientBlocker == null) ingredientBlocker = ingredientCanvas.transform.Find("Ingred_Blocker");
        bool ingredientOpen = ingredientBlocker != null && ingredientBlocker.gameObject.activeSelf;
        if (ingredientInput != null && ingredientInput.gameObject.activeSelf != ingredientOpen)
            ingredientInput.gameObject.SetActive(ingredientOpen);

        // 막대는 카드(위저드가 단계마다 다시 만들 수 있음) 바로 아래로 맞춥니다.
        PlaceBars();
        FitPointerSurface();

        // 처음 자리가 정해지기 전에는 카드 크기가 아직 잡히는 중일 수 있어 묶음 안 배치를 매 프레임 다시 맞춥니다.
        if (placement == null || !placement.Placed || arrangeFrames > 0)
        {
            Arrange();
            if (arrangeFrames > 0) arrangeFrames--;
        }
    }

    private RectTransform Card()
    {
        if (rightPanelObject == null) return null;
        Transform card = rightPanelObject.Find("WizardSettingsRoot");
        return (RectTransform)(card != null ? card : rightPanelObject);
    }

    /// <summary>
    /// 묶음 안 배치: 오른쪽 카드 가운데가 묶음 가운데에 오고, 재료 창은 그 바로 앞,
    /// 왼쪽 창은 틈만큼 왼쪽으로 옮긴 뒤 두 창이 맞닿는 선을 축으로 안쪽으로 꺾습니다. 묶음 자리·방향은 HudWindowPlacement 가 정합니다.
    /// </summary>
    private void Arrange()
    {
        RectTransform card = Card();
        if (card == null || leftPanel == null || group == null) return;

        // 캔버스 안 좌표(px) × 캔버스 배율 = 묶음 안 좌표(m). 묶음의 앞(forward)은 나에게서 먼 쪽입니다.
        Vector3 rightCenterLocal = PanelCenter(card);
        Vector3 canvasPosition = -rightCenterLocal * MetersPerPixel;
        SetLocal(rightCanvas.transform, canvasPosition, Quaternion.identity);
        SetLocal(ingredientCanvas.transform, canvasPosition + Vector3.back * IngredientForward, Quaternion.identity);

        Transform left = leftCanvas.transform;
        SetLocal(left, canvasPosition + Vector3.left * Gap, Quaternion.identity);
        Vector3 seamLocal = new Vector3(PanelRightEdge(leftPanel), PanelCenter(leftPanel).y, 0f);
        left.RotateAround(left.TransformPoint(seamLocal), group.up, -LeftFoldDegrees);
    }

    private static void SetLocal(Transform t, Vector3 position, Quaternion rotation)
    {
        t.localPosition = position;
        t.localRotation = rotation;
    }

    private void PlaceBars()
    {
        RectTransform card = Card();
        if (card == null || rightBar == null) return;
        PlaceBarUnder(rightBar, card, BarGap);
        rightBarHit.anchoredPosition = rightBar.anchoredPosition + new Vector2(0f, -BarHeight * 0.5f);
        PlaceCornerHandles(card);
    }

    // 레이·찌르기가 닿는 면(오른쪽 창): 캔버스 사각형(카드·드롭다운 목록이 펼쳐지는 곳) + 카드 아래 이동 막대 잡기 판정 + 여백.
    // 캔버스 사각형으로만 두면 이동 막대 쪽 아래 끝이 면 밖으로 나가 그 근처에서 포인터가 사라졌습니다(2026-11-30).
    private const float PointerMargin = 40f;
    private Rect fittedPointerRect;

    private void FitPointerSurface()
    {
        if (rightBarHit == null) return;
        Transform canvas = rightCanvas.transform;
        Rect canvasRect = ((RectTransform)canvas).rect;
        Vector3 min = canvasRect.min;
        Vector3 max = canvasRect.max;
        // 이동 막대·모서리 손잡이 판정까지 모두 덮게 넓힙니다.
        Include(rightBarHit, canvas, ref min, ref max);
        foreach (RectTransform hit in cornerHits) Include(hit, canvas, ref min, ref max);
        Rect area = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        if (area == fittedPointerRect) return;
        fittedPointerRect = area;
        IsdkCanvasInput.SetBounds(rightCanvas, area, PointerMargin);
    }

    private static void Include(RectTransform rect, Transform canvas, ref Vector3 min, ref Vector3 max)
    {
        if (rect == null) return;
        rect.GetWorldCorners(Corners);
        Vector3 a = canvas.InverseTransformPoint(Corners[0]);
        Vector3 b = canvas.InverseTransformPoint(Corners[2]);
        min = Vector3.Min(min, Vector3.Min(a, b));
        max = Vector3.Max(max, Vector3.Max(a, b));
    }

    private static Canvas NewWindowCanvas(string objectName, int layer, int sortingOrder)
    {
        GameObject canvasObject = new GameObject(objectName, typeof(RectTransform));
        canvasObject.layer = layer;
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.sortingOrder = sortingOrder;
        canvasObject.AddComponent<GraphicRaycaster>();
        ToWorldSpace(canvas);
        return canvas;
    }

    private static void ToWorldSpace(Canvas canvas)
    {
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null) scaler.enabled = false;
        RectTransform rect = (RectTransform)canvas.transform;
        rect.sizeDelta = CanvasSize;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one * MetersPerPixel;
    }

    private RectTransform AddMoveBar(Transform canvas)
    {
        GameObject bar = new GameObject("MoveBar", typeof(RectTransform), typeof(Image));
        bar.layer = canvas.gameObject.layer;
        RectTransform rect = (RectTransform)bar.transform;
        rect.SetParent(canvas, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(BarWidth, BarHeight);
        // 캔버스의 가로 배치(왼쪽·오른쪽 패널)를 VR 크기로 다시 계산할 때 막대까지 배치되지 않게 뺍니다.
        bar.AddComponent<LayoutElement>().ignoreLayout = true;
        Image image = bar.GetComponent<Image>();
        WizardSkin.MakeRounded(image, Mathf.Max(2, Mathf.RoundToInt(BarHeight * 0.5f)));
        image.color = HudTheme.Get(HudTheme.Role.Bar);
        image.raycastTarget = false;
        return rect;
    }

    /// <summary>막대는 얇아 레이로 맞추기 어려워, 둘레에 넓은 투명 잡기 판정을 둡니다(HUD 창과 같은 크기).</summary>
    private RectTransform AddMoveBarHit(Transform canvas)
    {
        GameObject hit = new GameObject("MoveBarHit", typeof(RectTransform), typeof(Image));
        hit.layer = canvas.gameObject.layer;
        RectTransform rect = (RectTransform)hit.transform;
        rect.SetParent(canvas, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(BarHitWidthMm * pxPerMm, BarHitHeightMm * pxPerMm);
        hit.AddComponent<LayoutElement>().ignoreLayout = true;
        Image image = hit.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0f);
        image.raycastTarget = true;
        return rect;
    }

    /// <summary>막대를 패널 아래 가운데(HUD 창과 같은 간격)에 둡니다.</summary>
    private static void PlaceBarUnder(RectTransform bar, RectTransform panel, float gap)
    {
        Transform canvas = bar.parent;
        panel.GetWorldCorners(Corners);
        Vector3 bottomLeft = canvas.InverseTransformPoint(Corners[0]);
        Vector3 bottomRight = canvas.InverseTransformPoint(Corners[3]);
        bar.anchoredPosition = new Vector2((bottomLeft.x + bottomRight.x) * 0.5f, bottomLeft.y - gap);
    }

    /// <summary>패널 가운데를 캔버스 로컬 좌표(px)로 구합니다.</summary>
    private static Vector3 PanelCenter(RectTransform panel)
    {
        panel.GetWorldCorners(Corners);
        Transform canvas = panel.GetComponentInParent<Canvas>().transform;
        return canvas.InverseTransformPoint((Corners[0] + Corners[2]) * 0.5f);
    }

    private static float PanelRightEdge(RectTransform panel)
    {
        panel.GetWorldCorners(Corners);
        Transform canvas = panel.GetComponentInParent<Canvas>().transform;
        return canvas.InverseTransformPoint(Corners[2]).x;
    }
}

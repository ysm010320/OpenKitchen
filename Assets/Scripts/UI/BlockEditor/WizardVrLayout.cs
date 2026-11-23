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
/// - 창 아래 이동 막대: 시뮬레이션 HUD 창과 같은 모양(지금은 모양만, 나중에 잡아서 옮기기)
/// - 레이·손가락 입력: IsdkCanvasInput
/// - 월드 공간 고정: 헤드셋을 쓴 것이 확인되면 그때 머리 정면에 한 번 놓고 그대로 둡니다. 화면 다시 맞추기(리센터) 때만 다시 놓습니다.
/// HybridVRUIBootstrap 이 위저드에서 헤드셋이 켜진 걸 확인한 뒤 부릅니다.
/// </summary>
public sealed class WizardVrLayout : MonoBehaviour
{
    /// <summary>캔버스 1px 의 공간 크기(m). 오른쪽 창(1876px)이 약 1.5m 가 됩니다.</summary>
    private const float MetersPerPixel = 0.0008f;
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
    /// <summary>머리를 이 각도보다 위아래로 숙이고 있으면(헤드셋을 내려둔 상태 등) 아직 놓지 않습니다.</summary>
    private const float MaxPitchToPlace = 50f;

    // 이동 막대: HUD 창(HudWindow, 1px=1mm)의 80×8px·창 아래 14px 를 같은 실제 크기로 맞춥니다.
    private const float BarWidth = 80f * 0.001f / MetersPerPixel;
    private const float BarHeight = 8f * 0.001f / MetersPerPixel;
    private const float BarGap = 14f * 0.001f / MetersPerPixel;

    private static readonly Vector2 CanvasSize = new Vector2(1920f, 1080f);

    private Canvas rightCanvas;
    private Canvas leftCanvas;
    private Canvas ingredientCanvas;
    private RectTransform rightPanelObject;
    private RectTransform leftPanel;
    private RectTransform rightBar;
    private Transform ingredientInput;
    private Transform ingredientBlocker;
    private bool placed;

    public static void Apply()
    {
        if (FindFirstObjectByType<WizardVrLayout>() != null) return;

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

    private void Build(Canvas nodeCanvas)
    {
        rightCanvas = nodeCanvas;
        // NodeCanvas 의 가로 배치(HorizontalLayoutGroup)가 왼쪽 패널 500px + 오른쪽 패널 나머지로 나눠 둡니다.
        // 왼쪽 패널을 다른 캔버스로 옮기면 오른쪽 패널을 화면 전체로 다시 늘리므로, 옮기기 전에 지금 배치로 고정합니다.
        HorizontalLayoutGroup layout = nodeCanvas.GetComponent<HorizontalLayoutGroup>();
        if (layout != null) layout.enabled = false;

        // Right_Panel 의 바탕(페이지 색)은 공간에서 왼쪽 창을 가리므로 끕니다. 보이는 카드는 그 안의 WizardSettingsRoot 입니다.
        rightPanelObject = (RectTransform)nodeCanvas.transform.Find("Right_Panel");
        Image pageBackground = rightPanelObject != null ? rightPanelObject.GetComponent<Image>() : null;
        if (pageBackground != null) pageBackground.enabled = false;
        leftPanel = (RectTransform)nodeCanvas.transform.Find("Left_Panel");

        ToWorldSpace(rightCanvas);
        leftCanvas = NewWindowCanvas("WizardLeftWindow", nodeCanvas.gameObject.layer, 0);
        ingredientCanvas = NewWindowCanvas("WizardIngredientWindow", nodeCanvas.gameObject.layer, 10);

        if (leftPanel != null) leftPanel.SetParent(leftCanvas.transform, false);
        foreach (string childName in new[] { "Ingred_Blocker", "Ingred_box" })
        {
            Transform child = nodeCanvas.transform.Find(childName);
            if (child != null) child.SetParent(ingredientCanvas.transform, false);
        }

        // PC 에서는 화면 가장자리에 붙은 옆 막대라 각진 모서리지만, 공간에서는 떠 있는 창이라 HUD 창처럼 둥글게(24) 그립니다.
        Image leftImage = leftPanel != null ? leftPanel.GetComponent<Image>() : null;
        if (leftImage != null) WizardSkin.MakeRounded(leftImage, 24);

        // 창 아래 이동 막대. 오른쪽 막대는 Right_Panel 안에 두면 위저드가 지워 버리므로(EnforceWizardOnly) 캔버스 바로 아래에 둡니다.
        rightBar = AddMoveBar(rightCanvas.transform);
        if (leftPanel != null) PlaceBarUnder(AddMoveBar(leftCanvas.transform), leftPanel);

        IsdkCanvasInput.Attach(rightCanvas, 40f, enablePoke: true);
        IsdkCanvasInput.Attach(leftCanvas, 40f, enablePoke: true);
        IsdkCanvasInput.Attach(ingredientCanvas, 40f, enablePoke: true);

        if (OVRManager.display != null) OVRManager.display.RecenteredPose += PlaceAgain;
        LateUpdate();
    }

    private void OnDestroy()
    {
        if (OVRManager.display != null) OVRManager.display.RecenteredPose -= PlaceAgain;
    }

    private void PlaceAgain()
    {
        placed = false;
    }

    /// <summary>
    /// 월드 공간 고정: 헤드셋을 쓰고 앞을 보고 있을 때(위아래 50도 이내) 한 번 머리 정면에 놓고 그대로 둡니다.
    /// 헤드셋을 책상에 둔 채 시작하면, 쓰고 앞을 볼 때까지는 매 프레임 정면에 따라 놓아 두었다가 그 순간 고정합니다.
    /// </summary>
    private void LateUpdate()
    {
        Camera head = Camera.main;
        if (head == null) return;

        // 재료 창의 레이 입력면은 캔버스 전체 크기라, 켜 두면 재료 패널이 닫혀 있어도 바로 뒤 오른쪽 창을 앞에서 가려
        // 레이가 오른쪽 창에 닿지 않습니다(2026-11-23 헤드셋 확인). 재료 패널이 열려 있을 때(가림막이 켜졌을 때)만 켭니다.
        if (ingredientInput == null) ingredientInput = ingredientCanvas.transform.Find("ISDK Input");
        if (ingredientBlocker == null) ingredientBlocker = ingredientCanvas.transform.Find("Ingred_Blocker");
        bool ingredientOpen = ingredientBlocker != null && ingredientBlocker.gameObject.activeSelf;
        if (ingredientInput != null && ingredientInput.gameObject.activeSelf != ingredientOpen)
            ingredientInput.gameObject.SetActive(ingredientOpen);

        // 오른쪽 막대는 카드(위저드가 단계마다 다시 만들 수 있음) 바로 아래로 맞춥니다.
        RectTransform card = Card();
        if (card != null && rightBar != null) PlaceBarUnder(rightBar, card);

        if (placed) return;

        Vector3 forward = head.transform.forward;
        float pitch = Mathf.Abs(Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg);
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) return;

        Place(head.transform.position, Quaternion.LookRotation(forward.normalized, Vector3.up));

        // 헤드셋 추적이 시작되기 전에는 머리(CenterEyeAnchor)가 리그 기본 자리(로컬 0)에 있습니다.
        // 그 자리로 고정하면 실제 눈높이보다 한참 아래에 놓이므로(2026-11-23 헤드셋 확인: 창 0.88m, 머리 1.81m),
        // 머리가 실제로 추적되기 시작한 뒤에만 고정합니다. 헤드셋이 없는 PC 확인용 실행에서는 바로 고정합니다.
        bool tracked = !UnityEngine.XR.XRSettings.isDeviceActive || head.transform.localPosition.sqrMagnitude > 0.000001f;
        bool worn = OVRManager.instance == null || OVRManager.instance.isUserPresent;
        if (tracked && worn && pitch < MaxPitchToPlace) placed = true;
    }

    private RectTransform Card()
    {
        if (rightPanelObject == null) return null;
        Transform card = rightPanelObject.Find("WizardSettingsRoot");
        return (RectTransform)(card != null ? card : rightPanelObject);
    }

    /// <summary>머리 정면(좌우만)에 오른쪽 카드를 놓고, 왼쪽 창은 두 창이 맞닿는 선을 축으로 안쪽으로 꺾습니다. 재료 창은 오른쪽 창 바로 앞.</summary>
    private void Place(Vector3 headPosition, Quaternion rotation)
    {
        RectTransform card = Card();
        if (card == null || leftPanel == null) return;
        Vector3 forward = rotation * Vector3.forward;

        // 오른쪽 카드 가운데(캔버스 안 좌표)가 머리 정면에 오도록 캔버스 위치를 정합니다.
        Vector3 rightCenterLocal = PanelCenter(card);
        Vector3 target = headPosition + forward * Distance + Vector3.down * Drop;
        Vector3 canvasPosition = target - rotation * (rightCenterLocal * MetersPerPixel);
        rightCanvas.transform.SetPositionAndRotation(canvasPosition, rotation);

        // 재료 창: 오른쪽 창과 같은 자리에서 눈 쪽으로 조금 앞. PC 와 같은 자리(왼쪽 패널 오른쪽)에 겹쳐 보입니다.
        ingredientCanvas.transform.SetPositionAndRotation(canvasPosition - forward * IngredientForward, rotation);

        // 왼쪽 캔버스는 같은 자리에서 틈만큼 왼쪽으로 옮긴 뒤, 왼쪽 패널 오른쪽 끝을 축으로 꺾습니다.
        Transform left = leftCanvas.transform;
        left.SetPositionAndRotation(canvasPosition + rotation * Vector3.left * Gap, rotation);
        Vector3 seamLocal = new Vector3(PanelRightEdge(leftPanel), PanelCenter(leftPanel).y, 0f);
        left.RotateAround(left.TransformPoint(seamLocal), Vector3.up, -LeftFoldDegrees);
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

    private static RectTransform AddMoveBar(Transform canvas)
    {
        GameObject bar = new GameObject("MoveBar", typeof(RectTransform), typeof(Image));
        bar.layer = canvas.gameObject.layer;
        RectTransform rect = (RectTransform)bar.transform;
        rect.SetParent(canvas, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(BarWidth, BarHeight);
        Image image = bar.GetComponent<Image>();
        WizardSkin.MakeRounded(image, 4);
        image.color = HudTheme.Get(HudTheme.Role.Bar);
        image.raycastTarget = false;
        return rect;
    }

    /// <summary>막대를 패널 아래 가운데(HUD 창과 같은 간격)에 둡니다.</summary>
    private static void PlaceBarUnder(RectTransform bar, RectTransform panel)
    {
        Transform canvas = bar.parent;
        Vector3[] corners = new Vector3[4];
        panel.GetWorldCorners(corners);
        Vector3 bottomLeft = canvas.InverseTransformPoint(corners[0]);
        Vector3 bottomRight = canvas.InverseTransformPoint(corners[3]);
        bar.anchoredPosition = new Vector2((bottomLeft.x + bottomRight.x) * 0.5f, bottomLeft.y - BarGap);
    }

    /// <summary>패널 가운데를 캔버스 로컬 좌표(px)로 구합니다.</summary>
    private static Vector3 PanelCenter(RectTransform panel)
    {
        Vector3[] corners = new Vector3[4];
        panel.GetWorldCorners(corners);
        Transform canvas = panel.GetComponentInParent<Canvas>().transform;
        return canvas.InverseTransformPoint((corners[0] + corners[2]) * 0.5f);
    }

    private static float PanelRightEdge(RectTransform panel)
    {
        Vector3[] corners = new Vector3[4];
        panel.GetWorldCorners(corners);
        Transform canvas = panel.GetComponentInParent<Canvas>().transform;
        return canvas.InverseTransformPoint(corners[2]).x;
    }
}

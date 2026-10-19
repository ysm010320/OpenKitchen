using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using TMPro;

/// <summary>
/// 새로 만들기 화면 Accordion 제어 스크립트
/// SIR 번호: SIR-010
/// 소속 GameObject: Canvas > NewGamePanel
/// 주요 동작: 1. 커스텀 클릭 시 CustomFields Slide-down 애니메이션, 닫기 버튼 처리
/// 2. 프리셋 클릭 시 PresetFields Slide-down 애니메이션 , 닫기 버튼 처리
/// </summary>
public class AccordionController : MonoBehaviour
{
    [SerializeField] private GameObject newGamePanel;
    [SerializeField] private RectTransform customFields;
    [SerializeField] private RectTransform presetFields;
    [SerializeField] private Button buttonCustom;
    [SerializeField] private Button buttonPreset;
    [SerializeField] private Button buttonClose;

    [Tooltip("프리셋으로 식당을 만든 뒤 이동할 씬. 불러오기/새로 만들기와 같은 위저드 씬.")]
    [SerializeField] private string presetNextScene = "BlockEditorWizard";

    private const float PresetRowHeight = 64f;

    private bool isCustomOpen = false;
    private bool isPresetOpen = false;
    private readonly float targetHeight = 250f;
    private readonly float animDuration = 0.28f;
    private Coroutine customCoroutine;
    private Coroutine presetCoroutine;

    void Start()
    {
        buttonCustom.onClick.AddListener(ToggleCustom);
        buttonPreset.onClick.AddListener(TogglePreset);
        buttonClose.onClick.AddListener(() => newGamePanel.SetActive(false));
        BuildPresetList();
    }

    /// <summary>
    /// Resources/Presets의 프리셋마다 버튼을 한 개씩 만들어 PresetFields에 넣는다.
    /// 누르면 그 프리셋 원본 설정으로 새 식당을 만들고 위저드 씬으로 이동한다.
    /// </summary>
    private void BuildPresetList()
    {
        if (presetFields == null)
            return;

        // 이미 우리가 만든 줄(Preset_*, Empty)이 있으면(중복 실행) 다시 만들지 않는다.
        // PresetFields에는 설문지 스킨 도구가 미리 붙여 둔 SkinBorder 등 다른 자식이 있을 수 있으므로
        // childCount로는 판단하지 않는다.
        foreach (Transform child in presetFields)
        {
            if (child.name.StartsWith("Preset_") || child.name == "Empty")
                return;
        }

        // 배경(카드 모양)은 설문지 스킨이 CustomFields와 같은 모양으로 입혀 두므로 건드리지 않는다.

        VerticalLayoutGroup group = presetFields.GetComponent<VerticalLayoutGroup>();
        if (group == null) group = presetFields.gameObject.AddComponent<VerticalLayoutGroup>();
        group.padding = new RectOffset(20, 20, 20, 18);
        group.spacing = 12f;
        group.childAlignment = TextAnchor.UpperCenter;
        group.childControlWidth = true;
        group.childControlHeight = true;
        group.childForceExpandWidth = true;
        group.childForceExpandHeight = false;

        // 게임에서 한글 "프리셋"을 이미 보여 주는 프리셋 버튼 라벨의 글꼴을 그대로 쓴다.
        TMP_Text anyLabel = buttonPreset != null ? buttonPreset.GetComponentInChildren<TMP_Text>(true) : null;
        if (anyLabel == null && newGamePanel != null)
            anyLabel = newGamePanel.GetComponentInChildren<TMP_Text>(true);
        TMP_FontAsset font = anyLabel != null ? anyLabel.font : null;

        List<BlockEditorProjectStorage.PresetInfo> presets = BlockEditorProjectStorage.LoadPresets();
        if (presets.Count == 0)
        {
            RectTransform empty = NewPresetRect("Empty", presetFields);
            LayoutElement emptyLayout = empty.gameObject.AddComponent<LayoutElement>();
            emptyLayout.preferredHeight = PresetRowHeight;
            emptyLayout.minHeight = PresetRowHeight;
            TMP_Text emptyText = NewPresetText("Text", empty, font, "등록된 프리셋이 없습니다.", 18f,
                WizardSkin.Mute, FontStyles.Normal, TextAlignmentOptions.Center);
            StretchPreset(emptyText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            return;
        }

        foreach (BlockEditorProjectStorage.PresetInfo preset in presets)
            CreatePresetRow(preset, font);

        // 설문지 스킨이 미리 붙여 둔 테두리(SkinBorder)가 새로 만든 줄들 위에 그려지도록 맨 끝으로 올린다.
        // ignoreLayout이라 레이아웃 계산에는 영향을 주지 않는다.
        Transform skinBorder = presetFields.Find("SkinBorder");
        if (skinBorder != null)
            skinBorder.SetAsLastSibling();
    }

    private void CreatePresetRow(BlockEditorProjectStorage.PresetInfo preset, TMP_FontAsset font)
    {
        RectTransform row = NewPresetRect("Preset_" + preset.name, presetFields);
        LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = PresetRowHeight;
        layout.minHeight = PresetRowHeight;

        Image image = row.gameObject.AddComponent<Image>();
        image.color = WizardSkin.Surface;
        WizardSkin.MakeRounded(image, 8);
        WizardSkin.AddBorder(row, WizardSkin.Line, 8);

        Button button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        WizardSkin.TintTransition(button);
        AudioManager.BindButtonClick(button);
        button.onClick.AddListener(() => CreateFromPreset(preset));

        TMP_Text nameText = NewPresetText("Name", row, font, preset.name, 22f, WizardSkin.Ink,
            FontStyles.Bold, TextAlignmentOptions.BottomLeft);
        StretchPreset(nameText.rectTransform, new Vector2(0f, 0.42f), new Vector2(1f, 1f),
            new Vector2(18f, 0f), new Vector2(-18f, -2f));

        string detail = string.IsNullOrWhiteSpace(preset.region) ? "지역 미설정" : preset.region;
        TMP_Text detailText = NewPresetText("Detail", row, font, detail, 16f, WizardSkin.InkSub,
            FontStyles.Normal, TextAlignmentOptions.TopLeft);
        StretchPreset(detailText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f),
            new Vector2(18f, 8f), new Vector2(-18f, -2f));
    }

    private void CreateFromPreset(BlockEditorProjectStorage.PresetInfo preset)
    {
        BlockEditorProjectStorage.ProjectInfo info = BlockEditorProjectStorage.CreateProjectFromPreset(preset);
        if (info == null)
        {
            Debug.LogWarning("[AccordionController] 프리셋으로 식당을 만들지 못했습니다: " + preset.name);
            return;
        }

        Debug.Log($"[AccordionController] 프리셋으로 식당 생성: {info.name} -> {presetNextScene}");
        SceneManager.LoadScene(presetNextScene);
    }

    private static RectTransform NewPresetRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static TMP_Text NewPresetText(string name, Transform parent, TMP_FontAsset font, string value,
        float size, Color color, FontStyles style, TextAlignmentOptions alignment)
    {
        RectTransform rect = NewPresetRect(name, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = style;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        // 주의: PresetFields는 아코디언이 닫혀 있을 때(=비활성 상태) 만들어지므로, 생성 시점에
        // 레이아웃이 아직 자리를 잡지 못해 폭이 매우 좁게 측정된다. 이 상태에서 Ellipsis 모드로
        // 메시를 만들면 TMP가 텍스트를 통째로 그리지 않는 버그가 있어(불러오기 목록과 달리 이
        // 목록은 닫힌 상태로 시작하기 때문), 여기서는 Overflow를 사용한다.
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    private static void StretchPreset(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    private void OnEnable()
    {
        // 새로 만들기를 다시 열 때마다 이전에 펼쳐 둔 칸이 남지 않게 바로 접는다.
        if (customCoroutine != null) StopCoroutine(customCoroutine);
        if (presetCoroutine != null) StopCoroutine(presetCoroutine);
        customCoroutine = null;
        presetCoroutine = null;

        InitializeClosed(customFields);
        InitializeClosed(presetFields);
        isCustomOpen = false;
        isPresetOpen = false;
    }

    private void InitializeClosed(RectTransform target)
    {
        if (target == null) return;

        var layoutElement = target.GetComponent<LayoutElement>() ?? target.gameObject.AddComponent<LayoutElement>();
        layoutElement.preferredHeight = 0f;
        target.sizeDelta = new Vector2(target.sizeDelta.x, 0f);
        layoutElement.minHeight = 0f;
        EnsureSmoothParts(target).alpha = 0f;
        target.gameObject.SetActive(false);
    }

    public void ToggleCustom()
    {
        isCustomOpen = !isCustomOpen;
        float from = isCustomOpen ? 0f : targetHeight;
        float to   = isCustomOpen ? targetHeight : 0f;

        if (customCoroutine != null) StopCoroutine(customCoroutine);
        customCoroutine = StartCoroutine(AnimateHeight(customFields, from, to));

        // 프리셋이 열려있다면 닫기
        if (isCustomOpen && isPresetOpen)
        {
            isPresetOpen = false;
            if (presetCoroutine != null) StopCoroutine(presetCoroutine);
            presetCoroutine = StartCoroutine(AnimateHeight(presetFields, targetHeight, 0f));
        }
    }

    public void TogglePreset()
    {
        isPresetOpen = !isPresetOpen;
        float from = isPresetOpen ? 0f : targetHeight;
        float to   = isPresetOpen ? targetHeight : 0f;

        if (presetCoroutine != null) StopCoroutine(presetCoroutine);
        presetCoroutine = StartCoroutine(AnimateHeight(presetFields, from, to));

        // 커스텀이 열려있다면 닫기
        if (isPresetOpen && isCustomOpen)
        {
            isCustomOpen = false;
            if (customCoroutine != null) StopCoroutine(customCoroutine);
            customCoroutine = StartCoroutine(AnimateHeight(customFields, targetHeight, 0f));
        }
    }

    private IEnumerator AnimateHeight(RectTransform target, float from, float to)
    {
        if (target == null) yield break;

        var layoutElement = target.GetComponent<LayoutElement>() ?? target.gameObject.AddComponent<LayoutElement>();
        CanvasGroup fade = EnsureSmoothParts(target);
        // 안쪽 줄들의 최소 높이가 합쳐져 접힘을 막지 않도록 이 칸 자체의 최소 높이는 0으로 둔다.
        layoutElement.minHeight = 0f;
        RectTransform container = target.parent as RectTransform;

        if (to > 0f)
        {
            target.gameObject.SetActive(true);
            // 펼칠 높이는 안쪽 내용에 맞춘다(내용이 없으면 기존 높이).
            to = MeasureContentHeight(target);
        }

        // 도중에 다시 눌러도 튀지 않게 지금 높이에서 이어서 움직인다.
        if (target.gameObject.activeSelf && layoutElement.preferredHeight >= 0f)
            from = layoutElement.preferredHeight;

        float startAlpha = fade.alpha;
        float endAlpha = to > 0f ? 1f : 0f;
        float elapsed = 0f;

        while (elapsed < animDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / animDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f); // 끝으로 갈수록 부드럽게 멈춤(ease-out)

            layoutElement.preferredHeight = Mathf.Lerp(from, to, eased);
            fade.alpha = Mathf.Lerp(startAlpha, endAlpha, eased);
            // 같은 프레임에 부모 크기까지 다시 계산해 한 프레임 늦게 따라오는 떨림을 없앤다.
            if (container != null) LayoutRebuilder.ForceRebuildLayoutImmediate(container);

            yield return null;
        }

        layoutElement.preferredHeight = to;
        fade.alpha = endAlpha;
        if (container != null) LayoutRebuilder.ForceRebuildLayoutImmediate(container);

        if (Mathf.Approximately(to, 0f))
            target.gameObject.SetActive(false);
    }

    /// <summary>펼치는 동안 내용이 밖으로 삐져나오지 않게 자르고, 서서히 나타나게 한다.</summary>
    private static CanvasGroup EnsureSmoothParts(RectTransform target)
    {
        if (target.GetComponent<RectMask2D>() == null)
            target.gameObject.AddComponent<RectMask2D>();
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = target.gameObject.AddComponent<CanvasGroup>();
            group.alpha = target.gameObject.activeSelf ? 1f : 0f;
        }
        return group;
    }

    /// <summary>세로 레이아웃 그룹 기준으로 안쪽 내용이 필요로 하는 높이를 잰다.</summary>
    private float MeasureContentHeight(RectTransform target)
    {
        VerticalLayoutGroup group = target.GetComponent<VerticalLayoutGroup>();
        if (group == null) return targetHeight;

        float height = group.padding.top + group.padding.bottom;
        int count = 0;
        foreach (RectTransform child in target)
        {
            if (!child.gameObject.activeSelf) continue;
            LayoutElement element = child.GetComponent<LayoutElement>();
            // LayoutElement가 없는 자식(예: 설문지 스킨이 붙여 둔 장식용 SkinBorder)은 실제 내용이
            // 아니므로 높이 계산에서 제외한다. 포함시키면 그 자식의 현재(늘어난) 사각형 높이가
            // 그대로 더해져 피드백 루프처럼 칸이 과도하게 커진다.
            if (element == null || element.ignoreLayout) continue;
            height += LayoutUtility.GetPreferredHeight(child);
            count++;
        }
        if (count > 1) height += group.spacing * (count - 1);
        return count > 0 && height > 1f ? height : targetHeight;
    }
}

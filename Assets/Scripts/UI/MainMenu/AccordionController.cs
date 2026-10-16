using UnityEngine;
using UnityEngine.UI;
using System.Collections;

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
            if (element != null && element.ignoreLayout) continue;
            height += LayoutUtility.GetPreferredHeight(child);
            count++;
        }
        if (count > 1) height += group.spacing * (count - 1);
        return count > 0 && height > 1f ? height : targetHeight;
    }
}

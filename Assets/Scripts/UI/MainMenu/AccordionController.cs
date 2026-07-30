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
    private readonly float animDuration = 0.3f;
    private Coroutine customCoroutine;
    private Coroutine presetCoroutine;

    void Start()
    {
        buttonCustom.onClick.AddListener(ToggleCustom);
        buttonPreset.onClick.AddListener(TogglePreset);
        buttonClose.onClick.AddListener(() => newGamePanel.SetActive(false));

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

        if (to > 0f)
            target.gameObject.SetActive(true);

        float elapsed = 0f;

        while (elapsed < animDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / animDuration);
            float currentHeight = Mathf.Lerp(from, to, t);

            target.sizeDelta = new Vector2(target.sizeDelta.x, currentHeight);
            layoutElement.preferredHeight = currentHeight;

            yield return null;
        }
        // 애니메이션 끝난 뒤 한 번만
        LayoutRebuilder.MarkLayoutForRebuild(target.parent as RectTransform);

        layoutElement.preferredHeight = to;
        target.sizeDelta = new Vector2(target.sizeDelta.x, to);
        LayoutRebuilder.ForceRebuildLayoutImmediate(target.parent as RectTransform);

        if (Mathf.Approximately(to, 0f))
            target.gameObject.SetActive(false);
    }
}

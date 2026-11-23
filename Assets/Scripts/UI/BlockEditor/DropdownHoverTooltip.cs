using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>드롭다운에서 잘린 이름 위에 마우스를 올리면 전체 이름을 작은 말풍선으로 보여 줍니다.</summary>
internal static class DropdownHoverTooltip
{
    private const float ShowDelaySeconds = 0.35f;
    private const float PaddingX = 16f;
    private const float PaddingY = 8f;
    private const float PointerOffsetY = 22f;

    private static GameObject root;
    private static RectTransform panel;
    private static TextMeshProUGUI label;
    private static TMP_Text hoveredText;
    private static float hoverSeconds;

    public static void Tick(TMP_Text hovered, Vector2 pointer)
    {
        if (hovered == null || !hovered.isTextTruncated)
        {
            hoveredText = null;
            hoverSeconds = 0f;
            Hide();
            return;
        }

        if (hovered != hoveredText)
        {
            hoveredText = hovered;
            hoverSeconds = 0f;
            Hide();
        }

        hoverSeconds += Time.unscaledDeltaTime;
        if (hoverSeconds >= ShowDelaySeconds)
            Show(hovered, pointer);
    }

    private static void Hide()
    {
        if (root != null && root.activeSelf)
            root.SetActive(false);
    }

    private static void Show(TMP_Text source, Vector2 pointer)
    {
        EnsureCreated();
        root.SetActive(true);

        label.font = source.font;
        label.fontSize = Mathf.Max(14f, Screen.height / 60f);
        label.text = source.text;

        Vector2 size = label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity) +
                       new Vector2(PaddingX, PaddingY);
        panel.sizeDelta = size;
        panel.anchoredPosition = new Vector2(
            Mathf.Clamp(pointer.x, 0f, Mathf.Max(0f, Screen.width - size.x)),
            Mathf.Clamp(pointer.y - PointerOffsetY, size.y, Mathf.Max(size.y, Screen.height)));
    }

    private static void EnsureCreated()
    {
        if (root != null)
            return;

        root = new GameObject("DropdownHoverTooltip", typeof(Canvas));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        GameObject panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(Outline));
        panel = (RectTransform)panelObject.transform;
        panel.SetParent(root.transform, false);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.zero;
        panel.pivot = new Vector2(0f, 1f);

        Image background = panelObject.GetComponent<Image>();
        background.color = Color.white;
        background.raycastTarget = false;

        Outline outline = panelObject.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.35f);
        outline.effectDistance = new Vector2(1f, -1f);

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform labelRect = (RectTransform)labelObject.transform;
        labelRect.SetParent(panel, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        label = labelObject.GetComponent<TextMeshProUGUI>();
        label.color = WizardTheme.Ink;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
    }
}

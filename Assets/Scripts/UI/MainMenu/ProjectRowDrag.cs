using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 불러오기 목록 식당 줄의 손잡이(≡)에 붙어, 손잡이를 잡고 위/아래로만 끌 때 그 줄(Row)의 순서를 바꾼다.
/// 끌기 시작하면 줄이 마우스를 따라 세로로만 움직이고, 원래 자리에는 빈 칸(placeholder)이 생겨
/// 놓일 위치를 미리 보여준다. 놓으면 바뀐 순서(id 목록)를 OnReordered로 알려준다.
/// 손잡이를 눌렀다 떼기만 하면 아무 일도 없다(줄 '열기'로 전달되지 않음).
/// </summary>
public sealed class ProjectRowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
    IPointerClickHandler
{
    public string ProjectId;
    public RectTransform Row;
    public ScrollRect Scroll;
    public Action<List<string>> OnReordered;

    private RectTransform rect;
    private RectTransform content;
    private RectTransform placeholder;
    private LayoutElement layout;
    private float grabOffsetY;
    private Vector3 originalScale;

    private const float EdgeScrollZone = 40f;
    private const float EdgeScrollSpeed = 1.2f;

    private void Start()
    {
        rect = Row != null ? Row : (RectTransform)transform;
        layout = rect.GetComponent<LayoutElement>();
    }

    // 손잡이 클릭이 부모 줄의 '열기' 버튼으로 올라가지 않도록 여기서 받고 끝낸다.
    public void OnPointerClick(PointerEventData eventData) { }

    public void OnBeginDrag(PointerEventData eventData)
    {
        content = rect.parent as RectTransform;
        if (content == null) return;

        // 원래 자리에 같은 높이의 빈 칸을 넣고, 이 줄은 레이아웃에서 빼서 자유롭게 움직인다.
        placeholder = new GameObject("DragPlaceholder", typeof(RectTransform)).GetComponent<RectTransform>();
        placeholder.SetParent(content, false);
        LayoutElement placeholderLayout = placeholder.gameObject.AddComponent<LayoutElement>();
        placeholderLayout.preferredHeight = rect.rect.height;
        placeholderLayout.minHeight = rect.rect.height;
        placeholder.SetSiblingIndex(rect.GetSiblingIndex());

        if (layout != null) layout.ignoreLayout = true;
        rect.SetAsLastSibling(); // 다른 줄 위에 그려지도록

        if (TryGetLocalY(eventData, out float pointerY))
            grabOffsetY = rect.anchoredPosition.y - pointerY;

        originalScale = rect.localScale;
        rect.localScale = originalScale * 1.02f;
        WizardSkin.SoftShadow(rect.gameObject, 0.22f, 6f);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (placeholder == null || !TryGetLocalY(eventData, out float pointerY)) return;

        // 세로로만 이동(가로 위치는 그대로), 목록 범위 밖으로는 못 나가게
        float height = rect.rect.height;
        float minY = -content.rect.height + height * (1f - rect.pivot.y);
        float maxY = -height * rect.pivot.y;
        Vector2 position = rect.anchoredPosition;
        position.y = Mathf.Clamp(pointerY + grabOffsetY, minY, maxY);
        rect.anchoredPosition = position;

        UpdatePlaceholderIndex();
        AutoScroll(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (placeholder == null) return;

        int index = placeholder.GetSiblingIndex();
        Destroy(placeholder.gameObject);
        placeholder = null;

        rect.SetSiblingIndex(index);
        rect.localScale = originalScale;
        if (layout != null) layout.ignoreLayout = false;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        var order = new List<string>();
        foreach (Transform child in content)
        {
            ProjectRowDrag row = child.GetComponentInChildren<ProjectRowDrag>(true);
            if (row != null && child.gameObject != placeholder?.gameObject)
                order.Add(row.ProjectId);
        }
        OnReordered?.Invoke(order);
    }

    /// <summary>끌고 있는 줄의 가운데 높이를 기준으로 빈 칸이 들어갈 순서를 정한다.</summary>
    private void UpdatePlaceholderIndex()
    {
        float centerY = rect.anchoredPosition.y - rect.rect.height * (0.5f - rect.pivot.y);
        int target = 0;
        for (int i = 0; i < content.childCount; i++)
        {
            RectTransform child = (RectTransform)content.GetChild(i);
            if (child == rect || child == placeholder) continue;
            float childCenter = child.anchoredPosition.y - child.rect.height * (0.5f - child.pivot.y);
            if (centerY < childCenter) target++;
        }

        if (placeholder.GetSiblingIndex() != target)
        {
            placeholder.SetSiblingIndex(target);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            rect.SetAsLastSibling();
        }
    }

    /// <summary>목록 위/아래 끝 근처로 끌면 목록을 조금씩 스크롤한다.</summary>
    private void AutoScroll(PointerEventData eventData)
    {
        if (Scroll == null || Scroll.viewport == null) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Scroll.viewport, eventData.position,
                eventData.pressEventCamera, out Vector2 local)) return;

        Rect view = Scroll.viewport.rect;
        float step = EdgeScrollSpeed * Time.unscaledDeltaTime;
        if (local.y > view.yMax - EdgeScrollZone)
            Scroll.verticalNormalizedPosition = Mathf.Clamp01(Scroll.verticalNormalizedPosition + step);
        else if (local.y < view.yMin + EdgeScrollZone)
            Scroll.verticalNormalizedPosition = Mathf.Clamp01(Scroll.verticalNormalizedPosition - step);
    }

    private bool TryGetLocalY(PointerEventData eventData, out float y)
    {
        y = 0f;
        if (content == null) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(content, eventData.position,
                eventData.pressEventCamera, out Vector2 local)) return false;
        y = local.y;
        return true;
    }
}

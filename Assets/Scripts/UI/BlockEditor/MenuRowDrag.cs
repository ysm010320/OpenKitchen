using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 메뉴판 줄의 재료 버튼(≡)에 붙어, 그 버튼을 잡고 위/아래로 끌면 메뉴 줄의 순서를 바꾼다.
/// 불러오기 목록의 ProjectRowDrag와 같은 방식이다: 끄는 동안 줄이 마우스를 따라 세로로만 움직이고,
/// 원래 자리에는 빈 칸이 생겨 놓일 위치를 보여 준다.
/// 끌지 않고 누르기만 하면 지금처럼 재료 창이 열린다(끌었을 때는 열리지 않는다).
/// </summary>
public sealed class MenuRowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public RectTransform Row;
    public ScrollRect Scroll;
    /// <summary>끌기 시작할 때. 예: 열린 재료 창 닫기</summary>
    public Action OnDragStarted;
    /// <summary>놓았을 때. 인자는 옮긴 줄이다(줄은 이미 새 자리로 옮겨져 있다).</summary>
    public Action<RectTransform> OnDropped;

    private RectTransform content;
    private RectTransform placeholder;
    private LayoutElement layout;
    private float grabOffsetY;

    private const float EdgeScrollZone = 40f;
    private const float EdgeScrollSpeed = 1.2f;

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (Row == null) return;
        content = Row.parent as RectTransform;
        if (content == null) return;

        // 끌었으면 손을 뗄 때 재료 창이 열리지 않게 한다.
        eventData.eligibleForClick = false;
        OnDragStarted?.Invoke();
        // 아직 제자리로 가는 중이었으면 멈추고 손으로 옮긴다.
        UiSpring.Stop(Row);

        layout = Row.GetComponent<LayoutElement>();
        if (layout == null) layout = Row.gameObject.AddComponent<LayoutElement>();

        // 원래 자리에 같은 높이의 빈 칸을 넣고, 이 줄은 레이아웃에서 빼서 자유롭게 움직인다.
        placeholder = new GameObject("MenuDragPlaceholder", typeof(RectTransform)).GetComponent<RectTransform>();
        placeholder.SetParent(content, false);
        LayoutElement placeholderLayout = placeholder.gameObject.AddComponent<LayoutElement>();
        placeholderLayout.preferredHeight = Row.rect.height;
        placeholderLayout.minHeight = Row.rect.height;
        placeholderLayout.preferredWidth = Row.rect.width;
        placeholder.SetSiblingIndex(Row.GetSiblingIndex());

        layout.ignoreLayout = true;
        Row.SetAsLastSibling(); // 다른 줄 위에 그려지도록

        if (TryGetLocalY(eventData, out float pointerY))
            grabOffsetY = Row.anchoredPosition.y - pointerY;

        // 집어 들면 살짝 통통 튀며 커진다.
        UiSpring.ScaleTo(Row, 1.03f);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (placeholder == null || !TryGetLocalY(eventData, out float pointerY)) return;

        // 세로로만 이동(가로 위치는 그대로). 목록 끝에서 반 줄 더 나갈 수 있게 해서,
        // 맨 위·맨 아래 줄의 가운데를 넘어가 그 줄과 자리를 바꿀 수 있게 한다.
        // (목록 끝까지만 허용하면 끄는 줄의 가운데가 맨 아래 줄의 가운데와 같아져 넘어가지 못했다.)
        float height = Row.rect.height;
        VerticalLayoutGroup listLayout = content.GetComponent<VerticalLayoutGroup>();
        float overshoot = height * 0.5f + (listLayout != null ? listLayout.spacing : 0f);
        float minY = -content.rect.height + height * (1f - Row.pivot.y) - overshoot;
        float maxY = -height * Row.pivot.y + overshoot;
        Vector2 position = Row.anchoredPosition;
        position.y = Mathf.Clamp(pointerY + grabOffsetY, minY, maxY);
        Row.anchoredPosition = position;

        UpdatePlaceholderIndex();
        AutoScroll(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (placeholder == null) return;

        int index = placeholder.GetSiblingIndex();
        placeholder.SetParent(null, false);
        Destroy(placeholder.gameObject);
        placeholder = null;

        // 놓은 자리에서 빈 칸 자리까지 탄성 있게 들어가고, 크기도 원래대로 돌아간다.
        Vector2 dropPosition = Row.anchoredPosition;
        var others = UiSpring.Capture(content, Row);
        Row.SetSiblingIndex(index);
        layout.ignoreLayout = false;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        UiSpring.MoveFrom(Row, dropPosition);
        UiSpring.AnimateFrom(others);
        UiSpring.ScaleTo(Row, 1f);
        OnDropped?.Invoke(Row);
    }

    /// <summary>끌고 있는 줄의 가운데 높이를 기준으로 빈 칸이 들어갈 순서를 정한다. 숨긴 복제 원본 같은 안 보이는 줄은 건너뛴다.</summary>
    private void UpdatePlaceholderIndex()
    {
        float centerY = Row.anchoredPosition.y - Row.rect.height * (0.5f - Row.pivot.y);

        // 보이는 다른 줄 중 끄는 줄보다 위에 있는 줄 수만큼 건너뛴 자리에 빈 칸을 둔다.
        var others = new System.Collections.Generic.List<RectTransform>();
        for (int i = 0; i < content.childCount; i++)
        {
            RectTransform child = content.GetChild(i) as RectTransform;
            if (child == null || child == Row || child == placeholder || !child.gameObject.activeSelf) continue;
            others.Add(child);
        }
        if (others.Count == 0) return;

        int above = 0;
        foreach (RectTransform child in others)
        {
            // 움직이는 중인 줄은 도착할 자리로 비교해서 순서가 흔들리지 않게 한다.
            float childCenter = UiSpring.RestingPosition(child).y - child.rect.height * (0.5f - child.pivot.y);
            if (childCenter > centerY) above++;
        }

        int current = placeholder.GetSiblingIndex();
        int target;
        if (above < others.Count)
        {
            // others[above] 바로 앞. 빈 칸이 그보다 앞에 있으면 빼낸 만큼 한 칸 당겨진다.
            target = others[above].GetSiblingIndex();
            if (current < target) target--;
        }
        else
        {
            // 마지막 줄 바로 뒤
            target = others[others.Count - 1].GetSiblingIndex();
            if (current > target) target++;
        }

        if (current != target)
        {
            // 비켜나는 줄들이 순간이동하지 않고 탄성 있게 미끄러지게 한다.
            var positions = UiSpring.Capture(content, Row);
            positions.Remove(placeholder);
            placeholder.SetSiblingIndex(target);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Row.SetAsLastSibling();
            UiSpring.AnimateFrom(positions);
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

using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 지역 선택 드롭다운 전용 TMP_Dropdown.
/// - 같은 버튼 재클릭 시 목록만 닫힘 (선택값 유지)
/// - 시도/시군구/읍면동 중 하나만 열리도록 배타 처리
/// - 드롭다운 영역 밖 클릭 시 닫힘
/// - 긴 이름은 한 줄로 잘라 표시하고, 마우스를 올리면 전체 이름을 보여 줌
/// </summary>
public sealed class LocationTMPDropdown : TMP_Dropdown
{
    private static readonly List<LocationTMPDropdown> Registered = new();
    private static readonly List<RaycastResult> RaycastResults = new();

    private static readonly MethodInfo ImmediateDestroyDropdownListMethod =
        typeof(TMP_Dropdown).GetMethod(
            "ImmediateDestroyDropdownList",
            BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly MethodInfo DestroyBlockerMethod =
        typeof(TMP_Dropdown).GetMethod(
            "DestroyBlocker",
            BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo BlockerField =
        typeof(TMP_Dropdown).GetField(
            "m_Blocker",
            BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo CoroutineField =
        typeof(TMP_Dropdown).GetField(
            "m_Coroutine",
            BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo DropdownListField =
        typeof(TMP_Dropdown).GetField(
            "m_Dropdown",
            BindingFlags.Instance | BindingFlags.NonPublic);

    protected override void OnEnable()
    {
        base.OnEnable();
        if (!Registered.Contains(this))
            Registered.Add(this);

        if (Application.isPlaying)
        {
            ApplySingleLine(captionText);
            ApplySingleLine(itemText);
            EnsureItemTextFitsLine();
        }

        EnsurePointerMonitor();
    }

    protected override void Start()
    {
        base.Start();
        // OnEnable 시점에 EventSystem이 아직 없을 수 있어 한 번 더 확인한다.
        if (Application.isPlaying)
            EnsurePointerMonitor();
    }

    private static void ApplySingleLine(TMP_Text text)
    {
        if (text == null)
            return;

        // 글자 크기 자동 조절은 유지해 최소 크기로도 안 들어가는 이름만 잘리게 한다.
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    /// <summary>글자 영역이 한 줄 높이보다 낮으면 말줄임이 글자 전체를 지우므로 높이를 맞춥니다.</summary>
    private void EnsureItemTextFitsLine()
    {
        if (itemText == null)
            return;

        RectTransform rect = itemText.rectTransform;
        float needed = itemText.GetPreferredValues("가", Mathf.Infinity, Mathf.Infinity).y + 2f;
        float shortage = needed - rect.rect.height;
        if (shortage > 0f)
            rect.sizeDelta += new Vector2(0f, shortage);
    }

    protected override void OnDisable()
    {
        Registered.Remove(this);
        base.OnDisable();
    }

    public override void OnPointerClick(PointerEventData eventData)
    {
        // 목록은 드롭다운의 자식이라 스크롤바를 놓을 때의 클릭도 여기로 올라온다.
        if (IsPressInsideList(eventData))
            return;

        if (IsExpanded)
        {
            ForceClose();
            return;
        }

        CloseSiblings();
        Show();
        ScrollToSelectedItem();
    }

    /// <summary>목록을 열 때 선택한 항목이 가운데에 오도록 스크롤합니다. 끝쪽 항목은 끝에서 멈춥니다.</summary>
    private void ScrollToSelectedItem()
    {
        if (value < 0 || !(DropdownListField?.GetValue(this) is GameObject listRoot) || listRoot == null)
            return;

        ScrollRect scroll = listRoot.GetComponentInChildren<ScrollRect>();
        if (scroll == null || scroll.content == null)
            return;

        DropdownItem[] items = scroll.content.GetComponentsInChildren<DropdownItem>();
        if (value >= items.Length)
            return;

        RectTransform content = scroll.content;
        RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        float scrollable = content.rect.height - viewport.rect.height;
        if (scrollable <= 0f)
            return;

        RectTransform item = items[value].rectTransform;
        float itemCenterY = content.InverseTransformPoint(item.TransformPoint(item.rect.center)).y;
        float distanceFromTop = content.rect.yMax - itemCenterY;
        scroll.verticalNormalizedPosition =
            1f - Mathf.Clamp01((distanceFromTop - viewport.rect.height * 0.5f) / scrollable);
    }

    private bool IsPressInsideList(PointerEventData eventData)
    {
        GameObject pressed = eventData.pointerPressRaycast.gameObject;
        return pressed != null &&
               DropdownListField?.GetValue(this) is GameObject listRoot && listRoot != null &&
               pressed.transform.IsChildOf(listRoot.transform);
    }

    public override void OnSubmit(BaseEventData eventData)
    {
        if (IsExpanded)
        {
            ForceClose();
            return;
        }

        CloseSiblings();
        Show();
        ScrollToSelectedItem();
    }

    internal static void HandleOutsidePointerPress()
    {
        if (!AnyExpanded() || !WasPointerPressedThisFrame())
            return;

        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return;

        var pointerData = new PointerEventData(eventSystem)
        {
            position = GetPointerScreenPosition()
        };

        RaycastResults.Clear();
        eventSystem.RaycastAll(pointerData, RaycastResults);
        CloseExpandedIfOutsideHit(RaycastResults);
    }

    internal static void UpdateHoverTooltip()
    {
        DropdownHoverTooltip.Tick(FindHoveredText(), GetPointerScreenPosition());
    }

    private static TMP_Text FindHoveredText()
    {
        Vector2 pointer = GetPointerScreenPosition();
        for (int i = 0; i < Registered.Count; i++)
        {
            LocationTMPDropdown dropdown = Registered[i];
            if (dropdown == null || !dropdown.IsActive())
                continue;

            TMP_Text text = dropdown.FindHoveredTextOnThis(pointer);
            if (text != null)
                return text;
        }

        return null;
    }

    private TMP_Text FindHoveredTextOnThis(Vector2 pointer)
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
            return null;

        Canvas root = canvas.rootCanvas;
        Camera eventCamera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;

        if (IsExpanded && DropdownListField?.GetValue(this) is GameObject listRoot && listRoot != null)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)listRoot.transform, pointer, eventCamera) ||
                !IsTopMostHit(listRoot.transform, pointer))
                return null;

            DropdownItem[] items = listRoot.GetComponentsInChildren<DropdownItem>();
            for (int i = 0; i < items.Length; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(
                        items[i].rectTransform, pointer, eventCamera))
                    return items[i].text;
            }

            return null;
        }

        if (value < 0 || options.Count == 0 ||
            !RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)transform, pointer, eventCamera) ||
            !IsTopMostHit(transform, pointer))
            return null;

        return captionText;
    }

    private static bool IsTopMostHit(Transform target, Vector2 pointer)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        var pointerData = new PointerEventData(eventSystem) { position = pointer };
        RaycastResults.Clear();
        eventSystem.RaycastAll(pointerData, RaycastResults);
        return RaycastResults.Count > 0 && RaycastResults[0].gameObject != null &&
               RaycastResults[0].gameObject.transform.IsChildOf(target);
    }

    internal static void CloseAllExpanded()
    {
        for (int i = Registered.Count - 1; i >= 0; i--)
        {
            LocationTMPDropdown dropdown = Registered[i];
            if (dropdown != null && dropdown.IsExpanded)
                dropdown.ForceClose();
        }
    }

    private static void CloseExpandedIfOutsideHit(List<RaycastResult> results)
    {
        for (int i = Registered.Count - 1; i >= 0; i--)
        {
            LocationTMPDropdown dropdown = Registered[i];
            if (dropdown == null || !dropdown.IsExpanded)
                continue;

            if (!dropdown.IsPointerOverDropdown(results))
                dropdown.ForceClose();
        }
    }

    private static bool AnyExpanded()
    {
        for (int i = 0; i < Registered.Count; i++)
        {
            LocationTMPDropdown dropdown = Registered[i];
            if (dropdown != null && dropdown.IsExpanded)
                return true;
        }

        return false;
    }

    private static bool WasPointerPressedThisFrame()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0))
            return true;

        for (int i = 0; i < Input.touchCount; i++)
        {
            if (Input.GetTouch(i).phase == TouchPhase.Began)
                return true;
        }
#endif

#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            return true;

        if (Touchscreen.current != null)
        {
            var touches = Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.wasPressedThisFrame)
                    return true;
            }
        }
#endif

        return false;
    }

    private static Vector2 GetPointerScreenPosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null)
        {
            var touches = Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.isPressed)
                    return touches[i].position.ReadValue();
            }
        }

        if (Mouse.current != null)
            return Mouse.current.position.ReadValue();

        return Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    private static void EnsurePointerMonitor()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return;

        if (eventSystem.GetComponent<LocationDropdownPointerMonitor>() != null)
            return;

        eventSystem.gameObject.AddComponent<LocationDropdownPointerMonitor>();
    }

    private void CloseSiblings()
    {
        for (int i = 0; i < Registered.Count; i++)
        {
            LocationTMPDropdown other = Registered[i];
            if (other == null || other == this || !other.IsExpanded)
                continue;

            other.ForceClose();
        }
    }

    private bool IsPointerOverDropdown(List<RaycastResult> results)
    {
        GameObject listRoot = DropdownListField?.GetValue(this) as GameObject;

        for (int i = 0; i < results.Count; i++)
        {
            GameObject hit = results[i].gameObject;
            if (hit == null)
                continue;

            if (hit.transform.IsChildOf(transform))
                return true;

            if (listRoot != null && hit.transform.IsChildOf(listRoot.transform))
                return true;
        }

        return false;
    }

    private void ForceClose()
    {
        if (!IsExpanded)
            return;

        if (CoroutineField?.GetValue(this) is Coroutine running && running != null)
        {
            StopCoroutine(running);
            CoroutineField.SetValue(this, null);
        }

        if (BlockerField?.GetValue(this) is GameObject blocker && blocker != null)
        {
            DestroyBlockerMethod?.Invoke(this, new object[] { blocker });
            BlockerField.SetValue(this, null);
        }

        ImmediateDestroyDropdownListMethod?.Invoke(this, null);
    }
}

internal sealed class LocationDropdownPointerMonitor : MonoBehaviour
{
    private void LateUpdate()
    {
        LocationTMPDropdown.HandleOutsidePointerPress();
        LocationTMPDropdown.UpdateHoverTooltip();
    }
}

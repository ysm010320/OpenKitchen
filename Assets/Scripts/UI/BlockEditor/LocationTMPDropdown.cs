using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 지역 선택 드롭다운 전용 TMP_Dropdown.
/// - 같은 버튼 재클릭 시 목록만 닫힘 (선택값 유지)
/// - 시도/시군구/읍면동 중 하나만 열리도록 배타 처리
/// - 드롭다운 영역 밖 클릭 시 닫힘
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

        EnsurePointerMonitor();
    }

    protected override void OnDisable()
    {
        Registered.Remove(this);
        base.OnDisable();
    }

    public override void OnPointerClick(PointerEventData eventData)
    {
        if (IsExpanded)
        {
            ForceClose();
            return;
        }

        CloseSiblings();
        Show();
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
    }
}

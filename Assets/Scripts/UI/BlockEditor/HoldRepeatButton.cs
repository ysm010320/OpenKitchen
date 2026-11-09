using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// −/+ 버튼을 누르면 한 번, 계속 누르고 있으면 점점 빠르게 반복합니다.
/// 오래 누르면 한 번에 움직이는 양도 커집니다(1 → 5).
/// 이 컴포넌트를 쓰는 버튼에는 onClick을 따로 달지 않습니다(떼는 순간 한 번 더 움직이지 않게).
/// </summary>
public sealed class HoldRepeatButton : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private const float FirstDelay = 0.45f;
    private const float StartInterval = 0.18f;
    private const float FastestInterval = 0.03f;
    private const float SpeedUpSeconds = 1.5f;
    private const float BigStepAfterSeconds = 2.5f;
    private const int BigStep = 5;

    /// <summary>한 번 움직일 때 부릅니다. 인자는 움직일 양(1 또는 5)입니다.</summary>
    public Action<int> OnStep;

    private Button button;
    private Coroutine repeat;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (button != null && !button.IsInteractable()) return;
        Stop();
        OnStep?.Invoke(1);
        repeat = StartCoroutine(Repeat());
    }

    public void OnPointerUp(PointerEventData eventData) => Stop();

    public void OnPointerExit(PointerEventData eventData) => Stop();

    private void OnDisable() => Stop();

    private void Stop()
    {
        if (repeat == null) return;
        StopCoroutine(repeat);
        repeat = null;
    }

    private IEnumerator Repeat()
    {
        yield return new WaitForSecondsRealtime(FirstDelay);
        float held = 0f;
        while (true)
        {
            int step = held >= BigStepAfterSeconds ? BigStep : 1;
            OnStep?.Invoke(step);
            float interval = Mathf.Lerp(StartInterval, FastestInterval, held / SpeedUpSeconds);
            yield return new WaitForSecondsRealtime(interval);
            held += interval;
        }
    }
}

using System.Collections.Generic;
using Oculus.Interaction;
using UnityEngine;

/// <summary>
/// Meta 리그의 HoverInteractorsGate 를 대신합니다. 한 손 안에서 두 묶음이 동시에 동작하지 않게 막습니다.
/// - A 묶음(엄지 탭 텔레포트)이 포물선을 띄우고 있으면 B 묶음(손 레이, 손가락 누르기, 원거리 잡기)을 끄고,
///   B 묶음이 UI 등을 겨누고 있으면 A 묶음을 끕니다. 먼저 동작한 쪽이 이깁니다.
/// - Meta 원본은 "겨누는 중 → 대기"로 바뀔 때만 상대를 다시 켭니다. 포물선을 띄운 채 손 추적이 끊기면
///   "겨누는 중 → 꺼짐"으로 바로 넘어가 그 손의 레이가 다시 켜지지 않았습니다(2026-11-17 헤드셋에서 재현).
///   여기서는 상태가 바뀔 때와 매 프레임 "지금 겨누는 중인지"를 직접 보고 판단하므로, 어떤 경로로 끝나도 다시 켜집니다.
/// - 씬에서 Meta 원본과 같은 오브젝트에 붙이고 같은 인터랙터를 넣은 뒤, 원본은 꺼 둡니다.
/// </summary>
public sealed class IsdkHoverGate : MonoBehaviour
{
    [Tooltip("엄지 탭 텔레포트 묶음(MicroGesturesLocomotionHandInteractorGroup)")]
    [SerializeField] private List<MonoBehaviour> interactorsA = new List<MonoBehaviour>();

    [Tooltip("손 레이·손가락 누르기·원거리 잡기")]
    [SerializeField] private List<MonoBehaviour> interactorsB = new List<MonoBehaviour>();

    private enum Blocked { None, A, B }

    private readonly List<IInteractor> listA = new List<IInteractor>();
    private readonly List<IInteractor> listB = new List<IInteractor>();
    // 이 게이트가 끈 것만 기억했다가 다시 켭니다(다른 곳에서 끈 것은 건드리지 않음).
    private readonly List<Behaviour> disabledByGate = new List<Behaviour>();
    private Blocked blocked = Blocked.None;
    private bool evaluating;

    private void Awake()
    {
        Collect(interactorsA, listA);
        Collect(interactorsB, listB);
    }

    private void OnEnable()
    {
        foreach (IInteractor interactor in listA) interactor.WhenStateChanged += HandleStateChanged;
        foreach (IInteractor interactor in listB) interactor.WhenStateChanged += HandleStateChanged;
    }

    private void OnDisable()
    {
        foreach (IInteractor interactor in listA) interactor.WhenStateChanged -= HandleStateChanged;
        foreach (IInteractor interactor in listB) interactor.WhenStateChanged -= HandleStateChanged;
        Release();
    }

    private void HandleStateChanged(InteractorStateChangeArgs args)
    {
        Evaluate();
    }

    private void LateUpdate()
    {
        Evaluate();
    }

    private void Evaluate()
    {
        // 인터랙터를 켜고 끄는 순간 상태 변경 알림이 다시 들어오므로, 처리 중에는 무시합니다(다음 프레임에 다시 봄).
        if (evaluating) return;
        evaluating = true;
        try
        {
            EvaluateCore();
        }
        finally
        {
            evaluating = false;
        }
    }

    private void EvaluateCore()
    {
        switch (blocked)
        {
            case Blocked.None:
                if (AnyBusy(listA)) Block(listB, Blocked.B);
                else if (AnyBusy(listB)) Block(listA, Blocked.A);
                break;

            case Blocked.B:
                if (AnyBusy(listA)) Block(listB, Blocked.B); // 그사이 다른 곳에서 다시 켠 것도 다시 끕니다.
                else Release();
                break;

            case Blocked.A:
                if (AnyBusy(listB)) Block(listA, Blocked.A);
                else Release();
                break;
        }
    }

    /// <summary>켜져 있고 무언가를 겨누거나(Hover) 잡고(Select) 있는 인터랙터가 있는지.</summary>
    private static bool AnyBusy(List<IInteractor> interactors)
    {
        foreach (IInteractor interactor in interactors)
        {
            if (interactor is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;
            if (interactor.State == InteractorState.Hover || interactor.State == InteractorState.Select) return true;
        }

        return false;
    }

    private void Block(List<IInteractor> interactors, Blocked side)
    {
        blocked = side;
        foreach (IInteractor interactor in interactors)
        {
            if (interactor is Behaviour behaviour && behaviour != null && behaviour.enabled)
            {
                behaviour.enabled = false;
                disabledByGate.Add(behaviour);
            }
        }
    }

    private void Release()
    {
        blocked = Blocked.None;
        foreach (Behaviour behaviour in disabledByGate)
        {
            if (behaviour != null) behaviour.enabled = true;
        }

        disabledByGate.Clear();
    }

    private void Collect(List<MonoBehaviour> source, List<IInteractor> into)
    {
        into.Clear();
        foreach (MonoBehaviour behaviour in source)
        {
            if (behaviour is IInteractor interactor) into.Add(interactor);
            else if (behaviour != null) Debug.LogWarning($"[IsdkHoverGate] {behaviour.name} 은(는) 인터랙터가 아니라 건너뜁니다.", this);
        }
    }
}

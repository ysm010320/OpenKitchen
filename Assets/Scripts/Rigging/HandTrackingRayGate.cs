using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// 맨손이 추적되는 동안에는 그 손의 컨트롤러 레이(XRI 레이 선, 빨간 선)를 숨기고 끕니다.
/// 컨트롤러를 쥐면(맨손 추적이 꺼지면) 원래 상태로 되돌립니다.
/// 헤드셋이 연결되지 않은 PC 모드에서도 같은 방식으로 숨깁니다.
///
/// - 레이 선(XRInteractorLineVisual, LineRenderer)을 숨깁니다.
/// - XRRayInteractor 도 꺼서, 보이지 않는 컨트롤러 레이가 UI를 중복으로 누르지 않게 합니다.
///
/// useGate 를 끄면 아무것도 하지 않고, 이미 숨긴 것은 즉시 복구합니다.
/// </summary>
[DefaultExecutionOrder(500)]
public class HandTrackingRayGate : MonoBehaviour
{
    [Tooltip("끄면 컨트롤러 레이를 건드리지 않습니다.")]
    public bool useGate = true;

    private sealed class Target
    {
        public bool isLeft;
        public XRRayInteractor interactor;
        public XRInteractorLineVisual lineVisual;
        public LineRenderer lineRenderer;
        public bool hidden;
        public bool interactorWasEnabled;
        public bool lineVisualWasEnabled;
        public bool lineRendererWasEnabled;
    }

    private readonly List<Target> targets = new List<Target>();
    private float nextRefresh;

    private void LateUpdate()
    {
        if (Time.time >= nextRefresh)
        {
            nextRefresh = Time.time + 1f;
            Refresh();
        }

        foreach (Target target in targets)
        {
            // 헤드셋이 없는 PC 모드에서는 컨트롤러 위치가 추적되지 않아 레이가 머리 근처에 고정되므로 숨깁니다.
            bool shouldHide = useGate &&
                (!UnityEngine.XR.XRSettings.isDeviceActive ||
                 HandTrackingBridge.TryGet(target.isLeft, out _, out _));

            if (shouldHide)
            {
                Hide(target);
            }
            else if (target.hidden)
            {
                Restore(target);
            }
        }
    }

    private void OnDisable()
    {
        foreach (Target target in targets)
        {
            if (target.hidden) Restore(target);
        }
    }

    private void Refresh()
    {
        foreach (XRRayInteractor interactor in FindObjectsByType<XRRayInteractor>(
                     FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (targets.Exists(t => t.interactor == interactor)) continue;

            targets.Add(new Target
            {
                isLeft = IsLeft(interactor.transform),
                interactor = interactor,
                lineVisual = interactor.GetComponent<XRInteractorLineVisual>(),
                lineRenderer = interactor.GetComponent<LineRenderer>()
            });
        }

        targets.RemoveAll(t => t.interactor == null);
    }

    /// <summary>이름이나 상위 오브젝트 이름에 Left 가 있으면 왼손, 아니면 오른손으로 봅니다.</summary>
    private static bool IsLeft(Transform transform)
    {
        for (Transform current = transform; current != null; current = current.parent)
        {
            string name = current.name;
            if (name.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        }

        return false;
    }

    private static void Hide(Target target)
    {
        if (!target.hidden)
        {
            target.interactorWasEnabled = target.interactor != null && target.interactor.enabled;
            target.lineVisualWasEnabled = target.lineVisual != null && target.lineVisual.enabled;
            target.lineRendererWasEnabled = target.lineRenderer != null && target.lineRenderer.enabled;
            target.hidden = true;
        }

        // 다른 스크립트가 다시 켜 두어도 맨손이 추적되는 동안은 계속 꺼 둡니다.
        if (target.lineVisual != null) target.lineVisual.enabled = false;
        if (target.lineRenderer != null) target.lineRenderer.enabled = false;
        if (target.interactor != null) target.interactor.enabled = false;
    }

    private static void Restore(Target target)
    {
        target.hidden = false;
        if (target.interactor != null) target.interactor.enabled = target.interactorWasEnabled;

        // 씬에는 레이 선이 꺼진 채 저장돼 있고 XRControllerInputBootstrap 이 실행 중에 켭니다.
        // 맨손으로 시작한 경우 그 전의 '꺼진' 상태가 기록되었을 수 있으므로, 컨트롤러 모드에서는 항상 켭니다.
        if (target.lineVisual != null) target.lineVisual.enabled = true;
        if (target.lineRenderer != null) target.lineRenderer.enabled = true;
    }
}

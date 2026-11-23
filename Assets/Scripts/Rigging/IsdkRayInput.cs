using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Meta Interaction SDK 레이(맨손·컨트롤러)로 "고르는 순간"과 그때의 레이를 알려 줍니다.
/// - 맨손: 엄지·검지 핀치, 컨트롤러: 검지 트리거 (SDK 레이에 붙은 선택 신호를 그대로 씁니다)
/// - 대화 넘기기, 음식 집기, 서빙처럼 UI 버튼이 아닌 대상을 레이로 고르는 기능이 씁니다.
///   SDK 리그가 있는 씬에서는 XRControllerInputBootstrap.TryGetTriggerRayThisFrame 이 이것만 씁니다.
/// - 레이가 SDK 로 누르는 대상(IsdkCanvasInput 으로 붙인 UI 패널 등)을 가리키고 있으면 알리지 않습니다.
///   버튼을 누르는 핀치가 대화 넘기기 같은 다른 기능까지 같이 일으키지 않게 하기 위해서입니다.
/// - 레이가 꺼져 있을 때(맨손이 레이 자세가 아닐 때 등)의 핀치는 무시합니다. 쟁반 들기 같은 동작과 겹치지 않게 합니다.
/// - 고른 순간은 다음 프레임 맨 앞에서 그 프레임 동안만 알립니다. 여러 기능이 같은 프레임에 똑같이 한 번씩 봅니다.
/// </summary>
[DefaultExecutionOrder(-1000)]
public sealed class IsdkRayInput : MonoBehaviour
{
    /// <summary>레이가 닿는 최소 길이(m). 매장 홀 반대편 테이블의 주문 버튼까지 닿게 합니다.</summary>
    private const float MinRayLength = 15f;

    private static IsdkRayInput instance;
    private static int missingRigSceneHandle = -1;

    private readonly List<ISelector> selectors = new List<ISelector>();
    private readonly List<Action> handlers = new List<Action>();

    private bool pending;
    private Ray pendingRay;
    private int publishedFrame = -1;
    private Ray publishedRay;

    /// <summary>이 씬에 SDK 상호작용 리그가 있어 SDK 레이를 쓸 수 있는지 확인합니다.</summary>
    public static bool IsAvailable => GetInstance() != null;

    /// <summary>이번 프레임에 SDK 레이로 고른 순간이 있으면 그때의 레이를 돌려줍니다.</summary>
    public static bool TryGetSelectRayThisFrame(out Ray ray)
    {
        IsdkRayInput input = GetInstance();
        if (input != null && input.publishedFrame == Time.frameCount)
        {
            ray = input.publishedRay;
            return true;
        }

        ray = default;
        return false;
    }

    private static IsdkRayInput GetInstance()
    {
        if (instance != null) return instance;

        // 리그가 없는 씬에서는 씬이 바뀔 때까지 다시 찾지 않습니다.
        int sceneHandle = SceneManager.GetActiveScene().handle;
        if (missingRigSceneHandle == sceneHandle) return null;

        OVRCameraRigRef rig = FindFirstObjectByType<OVRCameraRigRef>(FindObjectsInactive.Exclude);
        if (rig == null)
        {
            missingRigSceneHandle = sceneHandle;
            return null;
        }

        // 리그와 같은 씬에 만들어 씬이 바뀌면 함께 사라지게 합니다.
        GameObject inputObject = new GameObject("ISDK Ray Input");
        SceneManager.MoveGameObjectToScene(inputObject, rig.gameObject.scene);
        instance = inputObject.AddComponent<IsdkRayInput>();
        instance.Bind(rig);
        return instance;
    }

    private void Bind(OVRCameraRigRef rig)
    {
        foreach (RayInteractor interactor in rig.GetComponentsInChildren<RayInteractor>(true))
        {
            // Meta 레이 기본 길이는 5m(손·컨트롤러 프리팹)라서, 테이블 위 주문 버튼·돌발상황 말풍선·음식 집기 버튼처럼
            // 몇 m 떨어진 월드 UI 에는 레이가 닿지 않아 눌리지 않았습니다(2026-11-23). 홀 끝까지 닿게 늘립니다.
            interactor.MaxRayLength = Mathf.Max(interactor.MaxRayLength, MinRayLength);

            ISelector selector = FindSelector(interactor);
            if (selector == null) continue;

            RayInteractor captured = interactor;
            Action handler = () => HandleSelected(captured);
            selector.WhenSelected += handler;
            selectors.Add(selector);
            handlers.Add(handler);
        }
    }

    /// <summary>SDK 레이 아래의 선택 신호(맨손: Selector, 컨트롤러: TriggerSelector)를 찾습니다.</summary>
    private static ISelector FindSelector(RayInteractor interactor)
    {
        foreach (Transform child in interactor.transform)
        {
            if (child.name != "Selector" && child.name != "TriggerSelector") continue;

            ISelector selector = child.GetComponent<ISelector>();
            if (selector != null) return selector;
        }

        return null;
    }

    private void HandleSelected(RayInteractor interactor)
    {
        if (interactor == null || !interactor.isActiveAndEnabled) return;
        if (interactor.State == InteractorState.Disabled) return;

        // SDK 로 누르는 대상(UI 패널 등)을 가리키는 중이면 그 대상만 누르게 둡니다.
        if (interactor.Candidate != null || interactor.HasSelectedInteractable) return;

        pending = true;
        pendingRay = interactor.Ray;
    }

    private void Update()
    {
        if (!pending) return;

        pending = false;
        publishedFrame = Time.frameCount;
        publishedRay = pendingRay;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < selectors.Count; i++)
        {
            if (selectors[i] is UnityEngine.Object selectorObject && selectorObject == null) continue;
            selectors[i].WhenSelected -= handlers[i];
        }

        if (instance == this) instance = null;
    }
}

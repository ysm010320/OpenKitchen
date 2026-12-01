using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using Oculus.Interaction.Surfaces;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.XR;

/// <summary>
/// 월드 캔버스에 Meta Interaction SDK 의 레이·찌르기 입력을 붙입니다.
/// - 실행 중에 코드로 만드는 캔버스(시뮬레이션 HUD 등)에 씁니다. 캔버스를 만든 곳에서 한 번 부르면 됩니다.
/// - 레이가 닿는 면은 캔버스보다 사방으로 marginPixels(캔버스 단위)만큼 넓습니다.
///   퀘스트 기본 UI처럼 그 여백 안에 들어오면 커서가 미리 생기고, 여백 안에 있는 동안 유지됩니다.
/// - 붙인 캔버스는 기존 손 레이(HandPokeInteractor)와 주방 레이가 누르지 않습니다(두 번 눌림 방지).
/// - 버튼 입력은 EventSystem 의 PointableCanvasModule 이 처리합니다. 시뮬레이션 씬 EventSystem 은 씬에 저장돼 있지 않고
///   실행 중에 생기므로(XRI 레이가 만듦) 이 모듈도 실행 중에 붙입니다. 헤드셋일 때만 켜고 PC 화면에서는 마우스 모듈을 씁니다.
/// </summary>
public static class IsdkCanvasInput
{
    private static readonly HashSet<Canvas> AttachedCanvases = new HashSet<Canvas>();

    /// <summary>SDK 입력을 붙인 캔버스인지 확인합니다.</summary>
    public static bool IsAttached(Canvas canvas)
    {
        return canvas != null && AttachedCanvases.Contains(canvas);
    }

    /// <summary>캔버스가 붙은 오브젝트로 확인합니다.</summary>
    public static bool IsAttached(GameObject canvasObject)
    {
        return canvasObject != null && IsAttached(canvasObject.GetComponent<Canvas>());
    }

    /// <summary>
    /// 캔버스에 레이·찌르기 입력을 붙입니다. 같은 캔버스에 두 번 불러도 한 번만 붙습니다.
    /// </summary>
    /// <param name="canvas">월드 공간 캔버스</param>
    /// <param name="marginPixels">커서가 생기는 여백(캔버스 단위). 패널 바깥으로 이만큼 넓게 잡습니다.</param>
    /// <param name="enablePoke">
    /// 손가락으로 직접 누르기를 켤지. 손가락 접촉 트리거(Touch*Trigger 등)가 따로 있는 캔버스는 꺼서
    /// 한 번 닿을 때 두 번 눌리지 않게 합니다(레이로 누르기만 SDK 가 맡음).
    /// </param>
    public static void Attach(Canvas canvas, float marginPixels = 40f, bool enablePoke = true)
    {
        if (canvas == null || canvas.renderMode != RenderMode.WorldSpace) return;

        AttachedCanvases.RemoveWhere(c => c == null);
        if (!AttachedCanvases.Add(canvas)) return;

        // PointableCanvas 가 시작될 때 PointableCanvasModule 이 이미 있어야 등록됩니다.
        EnsurePointableModule();

        // 레이 길이를 늘리는 IsdkRayInput 을 미리 만들어 둡니다(멀리 있는 월드 UI 까지 레이가 닿게, 2026-11-23).
        _ = IsdkRayInput.IsAvailable;

        Rect rect = ((RectTransform)canvas.transform).rect;
        int layer = canvas.gameObject.layer;

        // 모든 컴포넌트를 연결한 뒤 켜야 SDK 컴포넌트의 Start 검사(필수 참조 확인)를 통과합니다.
        GameObject root = CreateChild("ISDK Input", canvas.transform, layer);
        root.SetActive(false);

        // 레이·찌르기가 닿는 면: 캔버스 평면, 캔버스보다 사방으로 여백만큼 넓게
        GameObject surfaceObject = CreateChild("Surface", root.transform, layer);
        PlaneSurface plane = surfaceObject.AddComponent<PlaneSurface>();
        plane.InjectAllPlaneSurface(PlaneSurface.NormalFacing.Backward, false);
        BoundsClipper clipper = surfaceObject.AddComponent<BoundsClipper>();
        clipper.Position = rect.center;
        clipper.Size = new Vector3(rect.width + marginPixels * 2f, rect.height + marginPixels * 2f, 10f);
        ClippedPlaneSurface surface = surfaceObject.AddComponent<ClippedPlaneSurface>();
        surface.InjectAllClippedPlaneSurface(plane, new IBoundsClipper[] { clipper });

        PointableCanvas pointableCanvas = root.AddComponent<PointableCanvas>();
        pointableCanvas.InjectAllPointableCanvas(canvas);

        RayInteractable ray = CreateChild("Ray", root.transform, layer).AddComponent<RayInteractable>();
        ray.InjectAllRayInteractable(surface);
        ray.InjectOptionalPointableElement(pointableCanvas);

        if (enablePoke)
        {
            PokeInteractable poke = CreateChild("Poke", root.transform, layer).AddComponent<PokeInteractable>();
            poke.InjectAllPokeInteractable(surface);
            poke.InjectOptionalPointableElement(pointableCanvas);
        }

        root.SetActive(true);
    }

    /// <summary>
    /// 캔버스 크기가 바뀐 뒤(예: 내용에 따라 길어지는 상태 창) 레이·찌르기가 닿는 면을 지금 캔버스 크기 + 여백으로 다시 맞춥니다(2026-11-29).
    /// 붙일 때 크기로만 잡혀 있으면, 창이 길어진 만큼 아래쪽(이동 막대 등)에서 레이가 빠져 포인터가 사라졌습니다.
    /// </summary>
    public static void UpdateBounds(Canvas canvas, float marginPixels)
    {
        if (canvas == null) return;
        SetBounds(canvas, ((RectTransform)canvas.transform).rect, marginPixels);
    }

    /// <summary>
    /// 레이·찌르기가 닿는 면을 캔버스 안의 주어진 사각형(캔버스 로컬 px) + 여백으로 맞춥니다(2026-11-30).
    /// 보이는 내용이 캔버스 사각형과 다를 때(위저드: 카드 + 카드 아래 이동 막대) 씁니다.
    /// </summary>
    public static void SetBounds(Canvas canvas, Rect rect, float marginPixels)
    {
        if (canvas == null || !IsAttached(canvas)) return;
        Transform surface = canvas.transform.Find("ISDK Input/Surface");
        BoundsClipper clipper = surface != null ? surface.GetComponent<BoundsClipper>() : null;
        if (clipper == null) return;
        clipper.Position = rect.center;
        clipper.Size = new Vector3(rect.width + marginPixels * 2f, rect.height + marginPixels * 2f, 10f);
    }

    /// <summary>
    /// 헤드셋이 켜졌을 때만 PointableCanvasModule 을 켜고 마우스 모듈(InputSystemUIInputModule)을 끕니다.
    /// PC 화면이면 반대로 둡니다. EventSystem 은 켜진 모듈 중 하나만 처리하므로 둘 중 하나만 켭니다.
    /// PointableCanvasModule 이 없는 씬(SDK 를 안 쓰는 씬)에서는 아무것도 하지 않습니다.
    /// HybridVRUIBootstrap 이 씬을 구성한 뒤(헤드셋이 켜진 뒤) 다시 부릅니다.
    /// </summary>
    public static void ApplyModuleState(EventSystem eventSystem)
    {
        if (eventSystem == null) return;

        PointableCanvasModule module = eventSystem.GetComponent<PointableCanvasModule>();
        if (module == null) return;

        bool headsetActive = XRSettings.isDeviceActive;
        module.enabled = headsetActive;

        InputSystemUIInputModule mouseModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (mouseModule != null) mouseModule.enabled = !headsetActive;
    }

    /// <summary>EventSystem 에 PointableCanvasModule 이 없으면 붙이고, 헤드셋 상태에 맞게 켜고 끕니다.</summary>
    private static void EnsurePointableModule()
    {
        EventSystem eventSystem = EventSystem.current != null
            ? EventSystem.current
            : Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
        if (eventSystem == null)
        {
            eventSystem = new GameObject("EventSystem").AddComponent<EventSystem>();
        }

        if (eventSystem.GetComponent<PointableCanvasModule>() == null)
        {
            eventSystem.gameObject.AddComponent<PointableCanvasModule>();
        }

        ApplyModuleState(eventSystem);
    }

    /// <summary>
    /// 씬에 있는 SDK 상호작용 리그(레이·커서 등)의 렌더러를 모읍니다.
    /// 주방(전체 패스스루)처럼 UI 레이어만 그리는 화면에서 레이를 보이게 옮길 때 씁니다.
    /// </summary>
    public static void CollectRigRenderers(List<Renderer> into)
    {
        OVRCameraRigRef rig = Object.FindFirstObjectByType<OVRCameraRigRef>(FindObjectsInactive.Exclude);
        if (rig == null) return;
        into.AddRange(rig.GetComponentsInChildren<Renderer>(true));
    }

    private static GameObject CreateChild(string name, Transform parent, int layer)
    {
        GameObject child = new GameObject(name);
        child.layer = layer;
        child.transform.SetParent(parent, false);
        return child;
    }
}

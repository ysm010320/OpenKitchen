using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// 세 씬의 UI를 마우스와 Meta Quest 컨트롤러 양쪽에서 조작하도록 구성합니다.
/// 데스크톱에서는 기존 Screen Space UI를 유지하고, XR 실행 중에만 UI를
/// 카메라 앞 World Space 패널로 바꿉니다.
/// </summary>
public sealed class HybridVRUIBootstrap : MonoBehaviour
{
    private static HybridVRUIBootstrap instance;

    /// <summary>
    /// 지금 씬의 XR 켜기/끄기와 UI 구성이 끝났는지. 씬이 바뀌면 false가 되고,
    /// 구성이 끝나면 true가 된다. 로딩 화면이 이걸 보고 언제 걷힐지 정한다.
    /// </summary>
    public static bool IsSceneConfigured { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;

        GameObject root = new GameObject("Hybrid VR UI Bootstrap");
        instance = root.AddComponent<HybridVRUIBootstrap>();
        DontDestroyOnLoad(root);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        StopXrIfDesktopScene();
        IsSceneConfigured = false;
        StartCoroutine(ConfigureAfterSceneLoad());
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 첫 화면을 그리기 전에 XR을 꺼서 VR 시점으로 삐뚤게 그려지지 않게 한다.
        StopXrIfDesktopScene();
        IsSceneConfigured = false;
        StartCoroutine(ConfigureAfterSceneLoad());
    }

    private IEnumerator ConfigureAfterSceneLoad()
    {
        // XR 초기화와 씬 Canvas 생성이 끝난 다음 구성합니다.
        yield return null;
        yield return null;

        // 로딩 화면이 다음 사진으로 다 넘어갈 때까지 XR 켜기(화면이 몇 초 멈춤)를 미룬다.
        while (LoadingScreen.HoldsHeavyWork) yield return null;

        yield return ConfigureXrSubsystems();

        ConfigureEventSystem();
        ConfigureCanvases();
        panelVrApplied = IsPanelScene() && XRSettings.isDeviceActive;
        IsSceneConfigured = true;
    }

    // 위저드·메인메뉴가 지금 VR 배치인지. 씬을 구성할 때 정하고, 그 뒤 헤드셋 상태가 바뀌면 Update 에서 바꿉니다.
    private bool panelVrApplied;

    /// <summary>
    /// 위저드(2026-11-28)·메인메뉴(2026-11-29)에서 헤드셋을 쓰고 벗을 때마다 VR ↔ PC 화면을 바꿉니다.
    /// 시뮬레이션 씬처럼 헤드셋 켜짐(XRSettings.isDeviceActive)을 봅니다.
    /// UI 입력(마우스 ↔ 레이·손가락)과 창 배치(화면 전체 ↔ 공간 창)를 바꿉니다. 메인메뉴는 카메라(모니터용 ↔ 헤드셋 눈)도 바꿉니다.
    /// </summary>
    private void Update()
    {
        if (!IsSceneConfigured || !IsPanelScene()) return;
        bool headset = XRSettings.isDeviceActive;
        if (headset == panelVrApplied) return;

        panelVrApplied = headset;
        EventSystem eventSystem = EventSystem.current != null
            ? EventSystem.current
            : FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
        if (headset)
        {
            // 레이 입력 모듈을 먼저 켜야 공간 창의 레이 입력면(PointableCanvas)이 등록됩니다.
            IsdkCanvasInput.ApplyModuleState(eventSystem);
            ApplyPanelVr();
        }
        else
        {
            if (IsMainMenuScene()) MainMenuVrLayout.ToPc();
            else WizardVrLayout.ToPc();
            IsdkCanvasInput.ApplyModuleState(eventSystem);
        }
    }

    private static void ApplyPanelVr()
    {
        if (IsMainMenuScene()) MainMenuVrLayout.Apply();
        else WizardVrLayout.Apply();
    }

    private static bool IsMainMenuScene()
    {
        return SceneManager.GetActiveScene().name == "MainMenu";
    }

    /// <summary>
    /// XR 을 아예 쓰지 않는 씬. 2026-11-29 부터 없습니다: 메인메뉴도 위저드처럼 헤드셋이 있으면 VR(공간 창, MainMenuVrLayout),
    /// 없으면 PC 화면입니다. 위저드(설정 화면)는 2026-11-23 부터 같은 방식(WizardVrLayout)입니다.
    /// </summary>
    private static bool IsDesktopScene()
    {
        return false;
    }

    private static bool IsWizardScene()
    {
        return SceneManager.GetActiveScene().name == "BlockEditorWizard";
    }

    /// <summary>헤드셋을 쓰고 벗을 때 PC 화면 ↔ VR 공간 창으로 바뀌는 씬(위저드·메인메뉴).</summary>
    private static bool IsPanelScene()
    {
        return IsWizardScene() || IsMainMenuScene();
    }

    private static void StopXrIfDesktopScene()
    {
        // 메인메뉴의 예전 XRI 리그(XR Origin)는 쓰지 않습니다. VR 은 Meta 리그(OVRCameraRig)로 합니다.
        // Meta 리그는 눈 카메라를 스스로 다시 켜서 모니터용 카메라 위에 덮어 그리므로, PC 화면으로 시작할 때는 리그를 통째로 꺼 둡니다.
        // 헤드셋이 켜지면 MainMenuVrLayout 이 리그를 켭니다.
        if (IsMainMenuScene())
        {
            DisableMainMenuXrOrigins();
            OVRCameraRig rig = FindFirstObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
            if (rig != null) rig.gameObject.SetActive(false);
        }

        if (!IsDesktopScene()) return;

        XRManagerSettings manager = XRGeneralSettings.Instance != null
            ? XRGeneralSettings.Instance.Manager
            : null;
        if (manager != null && manager.isInitializationComplete)
        {
            manager.StopSubsystems();
            manager.DeinitializeLoader();
        }
    }

    /// <summary>
    /// 퀘스트 연동(XR)을 켭니다. 모든 씬에서 켜고, 헤드셋이 켜짐으로 잡힐 때까지 잠깐 기다립니다
    /// (2026-11-29 메인메뉴도 켬. 예전에는 메인메뉴에서 끄고 다른 씬에 들어갈 때 켰음).
    /// </summary>
    private static IEnumerator ConfigureXrSubsystems()
    {
        if (IsDesktopScene())
        {
            StopXrIfDesktopScene();
            yield break;
        }

        XRManagerSettings manager = XRGeneralSettings.Instance != null
            ? XRGeneralSettings.Instance.Manager
            : null;
        if (manager == null) yield break;

        if (!manager.isInitializationComplete)
        {
            yield return manager.InitializeLoader();
            if (manager.activeLoader != null)
            {
                manager.StartSubsystems();

                // 켠 직후에는 헤드셋이 아직 "켜짐"(XRSettings.isDeviceActive)으로 잡히지 않고 1초쯤 뒤에 바뀝니다.
                // 다음 단계(입력 모듈·캔버스 구성)가 이 값을 보고 헤드셋용/PC용을 정하므로, 켜질 때까지 기다립니다.
                // 기다리지 않으면 Meta SDK 버튼 입력 모듈(PointableCanvasModule)이 PC용으로 꺼진 채 남아,
                // 시뮬레이션에 처음 들어가면 한동안 버튼이 안 눌렸습니다(2026-11-18 헤드셋에서 확인).
                float deadline = Time.realtimeSinceStartup + XrDeviceActiveTimeoutSeconds;
                while (!XRSettings.isDeviceActive && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }
            }
        }
    }

    /// <summary>XR 을 켠 뒤 헤드셋이 켜짐으로 잡힐 때까지 기다리는 최대 시간(초). 헤드셋이 없으면 이만큼 기다린 뒤 PC 화면으로 갑니다.</summary>
    private const float XrDeviceActiveTimeoutSeconds = 3f;

    private static void ConfigureEventSystem()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            eventSystem = FindFirstObjectByType<EventSystem>(
                FindObjectsInactive.Include
            );
        }

        if (eventSystem == null)
        {
            eventSystem = new GameObject("EventSystem").AddComponent<EventSystem>();
        }

        bool xrActive = HasUsableXrCamera(out _);

        InputSystemUIInputModule desktopModule =
            eventSystem.GetComponent<InputSystemUIInputModule>();
        if (desktopModule == null)
        {
            desktopModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        XRUIInputModule xrModule = eventSystem.GetComponent<XRUIInputModule>();

        if (xrActive)
        {
            if (desktopModule != null)
            {
                desktopModule.enabled = false;
            }

            if (xrModule == null)
            {
                xrModule = eventSystem.gameObject.AddComponent<XRUIInputModule>();
            }

            xrModule.enableXRInput = true;
            xrModule.enableMouseInput = true;
            xrModule.enableTouchInput = true;
            xrModule.enabled = true;
        }
        else
        {
            if (xrModule != null)
            {
                xrModule.enabled = false;
            }

            desktopModule.enabled = true;
        }

        // Meta Interaction SDK 입력 모듈(SDK 캔버스가 있는 씬에만 붙음): 헤드셋이면 켜고 마우스 모듈을 끕니다.
        // 위에서 마우스 모듈을 켰으므로, 헤드셋이 켜진 지금 상태로 다시 맞춥니다.
        IsdkCanvasInput.ApplyModuleState(eventSystem);
    }

    private static void ConfigureCanvases()
    {
        bool xrActive = HasUsableXrCamera(out Camera activeXrCamera);
        Camera xrCamera = Camera.main;

        if (!xrActive)
        {
            Camera desktopCamera = IsMainMenuScene()
                ? ResolveMainMenuDesktopCamera()
                : ResolveFirstTaggedDesktopCamera();

            if (desktopCamera != null)
            {
                desktopCamera.enabled = true;
                if (IsMainMenuScene())
                {
                    DisableXrRenderingOnCamera(desktopCamera);
                }
            }

            xrCamera = desktopCamera;

            foreach (Camera sceneCamera in FindObjectsByType<Camera>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sceneCamera != desktopCamera)
                {
                    sceneCamera.enabled = false;
                    // 메인메뉴는 모니터용 카메라와 Meta 리그 눈 카메라가 둘 다 있어(2026-11-29) 소리 듣는 곳도 하나만 남깁니다.
                    if (IsMainMenuScene() && sceneCamera.TryGetComponent(out AudioListener listener)) listener.enabled = false;
                }
            }
        }

        if (xrActive)
        {
            xrCamera = activeXrCamera;
            if (xrCamera != null)
            {
                xrCamera.enabled = true;

                foreach (Camera sceneCamera in FindObjectsByType<Camera>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None
                ))
                {
                    if (sceneCamera != xrCamera)
                    {
                        sceneCamera.enabled = false;
                    }
                }
            }
        }

        foreach (Canvas canvas in FindObjectsByType<Canvas>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        ))
        {
            // 로딩 화면은 PC 화면 맨 앞에 덮는 용도라 VR 패널로 바꾸지 않는다.
            if (canvas.GetComponentInParent<LoadingScreen>(true) != null)
            {
                continue;
            }

            if (canvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
            {
                canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            }

            // 일반 실행에서는 기존 Canvas 배치와 마우스 클릭을 그대로 사용합니다.
            // World Space 메인메뉴 캔버스는 위치/스케일/RenderMode를 바꾸지 않습니다.
            if (!xrActive || xrCamera == null || canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                continue;
            }

            RectTransform rect = canvas.GetComponent<RectTransform>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = xrCamera;

            Vector2 referenceSize = rect.rect.size;
            if (referenceSize.x < 100f || referenceSize.y < 100f)
            {
                referenceSize = new Vector2(1920f, 1080f);
                rect.sizeDelta = referenceSize;
            }

            rect.localScale = Vector3.one * 0.0015f;
            rect.position = xrCamera.transform.position +
                            xrCamera.transform.forward * 2.2f;
            rect.rotation = Quaternion.LookRotation(
                rect.position - xrCamera.transform.position,
                Vector3.up
            );
        }

        // 위저드: 헤드셋이 켜져 있으면 화면 전체 캔버스를 공간 창 두 개로 나눠 띄웁니다(Meta 리그라 위 XROrigin 경로를 타지 않음).
        // 메인메뉴(2026-11-29)도 같은 방식입니다(MainMenuVrLayout).
        if (IsPanelScene())
        {
            DisableTeleport();
            if (XRSettings.isDeviceActive)
            {
                IsdkCanvasInput.ApplyModuleState(EventSystem.current);
                ApplyPanelVr();
            }
        }
    }

    /// <summary>
    /// 메인메뉴·위저드에서는 텔레포트를 쓰지 않습니다(2026-11-30). Meta 리그의 텔레포트(맨손 제스처·컨트롤러)만 끄고
    /// 나머지 손·레이 입력은 그대로 둡니다. 시뮬레이션 씬은 IsdkLocomotionBridge 가 설정대로 켭니다.
    /// </summary>
    private static void DisableTeleport()
    {
        OVRCameraRig rig = FindFirstObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        if (rig == null) return;
        foreach (Transform t in rig.GetComponentsInChildren<Transform>(true))
        {
            if ((t.name == "TeleportMicrogestureInteractor" || t.name == "TeleportControllerInteractor") && t.gameObject.activeSelf)
                t.gameObject.SetActive(false);
        }
    }

    private static void DisableMainMenuXrOrigins()
    {
        XROrigin[] origins = FindObjectsByType<XROrigin>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (XROrigin origin in origins)
        {
            if (origin != null && origin.gameObject.activeSelf)
            {
                origin.gameObject.SetActive(false);
            }
        }
    }

    private static Camera ResolveFirstTaggedDesktopCamera()
    {
        foreach (Camera sceneCamera in FindObjectsByType<Camera>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            // Meta 리그는 왼쪽 눈 카메라(LeftEyeAnchor)에도 MainCamera 태그가 붙어 있습니다. 한쪽 눈 전용 카메라를 고르면
            // 가운데 눈 카메라(CenterEyeAnchor)가 꺼져 위저드 패스스루 배경 등이 엉뚱한 카메라에 걸렸습니다(2026-11-30 퀘스트 빌드).
            // 찾는 순서는 빌드마다 다를 수 있어 양쪽 눈을 다 그리는 카메라만 고릅니다.
            if (sceneCamera.gameObject.activeInHierarchy &&
                sceneCamera.CompareTag("MainCamera") &&
                sceneCamera.stereoTargetEye == StereoTargetEyeMask.Both)
            {
                return sceneCamera;
            }
        }

        return null;
    }

    private static Camera ResolveMainMenuDesktopCamera()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (canvas.renderMode == RenderMode.WorldSpace &&
                canvas.worldCamera != null &&
                !IsUnderXrOrigin(canvas.worldCamera.transform))
            {
                return canvas.worldCamera;
            }
        }

        foreach (Camera sceneCamera in FindObjectsByType<Camera>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sceneCamera.name == "Main Camera" &&
                !IsUnderXrOrigin(sceneCamera.transform))
            {
                return sceneCamera;
            }
        }

        foreach (Camera sceneCamera in FindObjectsByType<Camera>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sceneCamera.CompareTag("MainCamera") &&
                !IsUnderXrOrigin(sceneCamera.transform))
            {
                return sceneCamera;
            }
        }

        return null;
    }

    private static bool IsUnderXrOrigin(Transform transform)
    {
        return transform != null && transform.GetComponentInParent<XROrigin>(true) != null;
    }

    private static void DisableXrRenderingOnCamera(Camera camera)
    {
        if (camera == null) return;

        camera.stereoTargetEye = StereoTargetEyeMask.None;
        if (camera.TryGetComponent(out UniversalAdditionalCameraData urpData))
        {
            urpData.allowXRRendering = false;
        }
    }

    /// <summary>
    /// XR 런타임이 켜져 있어도 현재 씬의 XR Origin/Camera가 비활성 상태라면
    /// 데스크톱 UI 카메라를 유지합니다.
    /// </summary>
    private static bool HasUsableXrCamera(out Camera xrCamera)
    {
        xrCamera = null;
        if (!XRSettings.isDeviceActive) return false;

        // 메인 메뉴는 퀘스트 연동(월드 스페이스 변환) 없이 항상 일반 화면 UI로 띄웁니다.
        if (IsMainMenuScene()) return false;

        XROrigin origin = FindFirstObjectByType<XROrigin>(
            FindObjectsInactive.Include);
        if (origin == null || !origin.gameObject.activeInHierarchy ||
            origin.Camera == null || !origin.Camera.gameObject.activeInHierarchy)
            return false;

        xrCamera = origin.Camera;
        return true;
    }
}

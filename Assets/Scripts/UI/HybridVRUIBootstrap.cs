using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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
        StartCoroutine(ConfigureAfterSceneLoad());
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(ConfigureAfterSceneLoad());
    }

    private IEnumerator ConfigureAfterSceneLoad()
    {
        // XR 초기화와 씬 Canvas 생성이 끝난 다음 구성합니다.
        yield return null;
        yield return null;

        yield return ConfigureXrSubsystems();

        ConfigureEventSystem();
        ConfigureCanvases();
    }

    /// <summary>
    /// 메인 메뉴에서는 퀘스트 연동(스테레오 렌더링) 자체를 끄고,
    /// 다른 씬(VR 시뮬레이션 등)으로 돌아가면 다시 켭니다.
    /// </summary>
    private static IEnumerator ConfigureXrSubsystems()
    {
        XRManagerSettings manager = XRGeneralSettings.Instance != null
            ? XRGeneralSettings.Instance.Manager
            : null;
        if (manager == null) yield break;

        bool isMainMenu = SceneManager.GetActiveScene().name == "MainMenu";

        if (isMainMenu)
        {
            if (manager.isInitializationComplete)
            {
                manager.StopSubsystems();
                manager.DeinitializeLoader();
            }
        }
        else if (!manager.isInitializationComplete)
        {
            yield return manager.InitializeLoader();
            if (manager.activeLoader != null)
            {
                manager.StartSubsystems();
            }
        }
    }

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
    }

    private static void ConfigureCanvases()
    {
        bool xrActive = HasUsableXrCamera(out Camera activeXrCamera);
        Camera xrCamera = Camera.main;

        if (!xrActive)
        {
            // 이전 XR 구성에서 꺼진 일반 카메라가 남아 있어도 UI 씬 진입 시 복구합니다.
            Camera desktopCamera = null;
            foreach (Camera sceneCamera in FindObjectsByType<Camera>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (desktopCamera == null &&
                    sceneCamera.gameObject.activeInHierarchy &&
                    sceneCamera.CompareTag("MainCamera"))
                {
                    sceneCamera.enabled = true;
                    desktopCamera = sceneCamera;
                }
            }
            xrCamera = desktopCamera;

            // XR Origin 카메라 등 남아있는 다른 카메라는 꺼서 중복 렌더링을 막습니다.
            foreach (Camera sceneCamera in FindObjectsByType<Camera>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sceneCamera != desktopCamera)
                {
                    sceneCamera.enabled = false;
                }
            }
        }

        if (xrActive)
        {
            xrCamera = activeXrCamera;
            if (xrCamera != null)
            {
                xrCamera.enabled = true;

                // UI 씬의 기존 평면 카메라가 XR 카메라와 동시에 렌더링하지 않게 했음.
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
            if (canvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
            {
                canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            }

            // 일반 실행에서는 기존 Canvas 배치와 마우스 클릭을 그대로 사용합니다.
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
        if (SceneManager.GetActiveScene().name == "MainMenu") return false;

        XROrigin origin = FindFirstObjectByType<XROrigin>(
            FindObjectsInactive.Include);
        if (origin == null || !origin.gameObject.activeInHierarchy ||
            origin.Camera == null || !origin.Camera.gameObject.activeInHierarchy)
            return false;

        xrCamera = origin.Camera;
        return true;
    }
}

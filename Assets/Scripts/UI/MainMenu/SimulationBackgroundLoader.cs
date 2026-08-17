using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using Simulation;

namespace UI.MainMenu
{
    /// <summary>
    /// 메인 메뉴 배경으로 시뮬레이션 씬을 추가 로드하고
    /// 카메라 및 이벤트 시스템, 시뮬레이션 로직 충돌을 관리하는 클래스
    /// </summary>
    public class SimulationBackgroundLoader : MonoBehaviour
    {
        [Header("배경으로 사용할 시뮬레이션 씬 이름")]
        [SerializeField] private string backgroundSceneName = "VRSimulationScene";

        [Header("배경 카메라 프리셋 설정")]
        [SerializeField] private Vector3 backgroundCamPosition = new Vector3(6f, 4f, 6f);
        [SerializeField] private Vector3 lookAtTarget = new Vector3(-1f, 2f, -1f);

        private void Start()
        {
            // 배경 씬이 아직 로드되지 않았다면 추가 모드로 로드
            if (!SceneManager.GetSceneByName(backgroundSceneName).isLoaded)
            {
                SceneManager.sceneLoaded += OnBackgroundSceneLoaded;
                SceneManager.LoadScene(backgroundSceneName, LoadSceneMode.Additive);
            }
        }

        private void OnBackgroundSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == backgroundSceneName)
            {
                SceneManager.sceneLoaded -= OnBackgroundSceneLoaded;
                
                GameObject[] rootObjects = scene.GetRootGameObjects();
                foreach (var go in rootObjects)
                {
                    // 배경 씬의 XR Device Simulator 비활성화
                    if (go.name.Contains("XR Device Simulator") || go.name.Contains("XRDeviceSimulator") ||
                        go.GetComponentInChildren<MonoBehaviour>(true)?.GetType().Name.Contains("XRDeviceSimulator") == true)
                    {
                        go.SetActive(false);
                        Debug.Log($"[SimulationBackgroundLoader] Disabled XR Device Simulator in {backgroundSceneName}");
                    }

                    // 배경 씬의 EventSystem 비활성화
                    EventSystem es = go.GetComponentInChildren<EventSystem>(true);
                    if (es != null)
                    {
                        es.gameObject.SetActive(false);
                    }

                    // 배경 씬의 SimulationRunner 비활성화
                    SimulationRunner runner = go.GetComponentInChildren<SimulationRunner>(true);
                    if (runner != null)
                    {
                        runner.enabled = false;
                        Debug.Log($"[SimulationBackgroundLoader] Disabled SimulationRunner in {backgroundSceneName}");
                    }

                    // 배경 씬의 오디오 리스너 중복 방지
                    AudioListener listener = go.GetComponentInChildren<AudioListener>(true);
                    if (listener != null)
                    {
                        listener.enabled = false;
                    }
                    
                    // 배경 씬의 카메라를 보기 좋은 각도로 조정
                    Camera[] cameras = go.GetComponentsInChildren<Camera>(true);
                    foreach(var cam in cameras)
                    {
                        // 메인 카메라 태그를 가진 카메라를 배경 앵글로 사용
                        if (cam.CompareTag("MainCamera"))
                        {
                            cam.transform.position = backgroundCamPosition;
                            cam.transform.LookAt(lookAtTarget);
                            cam.depth = 0; // 메인 메뉴 카메라(Depth 1)보다 아래에 배치
                            Debug.Log($"[SimulationBackgroundLoader] Repositioned background camera in {backgroundSceneName}");
                        }
                    }
                }
                
                Debug.Log($"[SimulationBackgroundLoader] Background scene {backgroundSceneName} configured.");
            }
        }
    }
}

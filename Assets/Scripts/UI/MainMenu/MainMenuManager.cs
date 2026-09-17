using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;



/// <summary>
/// 메인 메뉴 UI를 관리하는 클래스
///
/// 주요 기능
/// - 메인 메뉴 버튼 이벤트 등록
/// - 새 프로젝트 패널 열기
/// - 저장된 프로젝트 목록 표시
/// - 저장된 프로젝트 불러오기
/// - Block UI(Scene)로 화면 전환
/// </summary>
public class MainMenuManager : MonoBehaviour
{
    [Header("Header Buttons")]
    [SerializeField] private Button buttonQuit;
    [SerializeField] private Button buttonHelp;

    [Header("Footer Buttons")]
    [SerializeField] private Button buttonContinue;
    [SerializeField] private Button buttonLoad;
    [SerializeField] private Button buttonNewGame;

    [Header("Panels")]
    [SerializeField] private GameObject newGamePanel;
    [SerializeField] private GameObject loadProjectPanel;

    [Header("Load Project UI")]
    [SerializeField] private Button buttonProjectName;
    [SerializeField] private TMP_Text textProjectName;
    [SerializeField] private Button buttonLoadClose;

    [Header("Scene")]
    [Tooltip("\"불러오기\"로 저장된 프로젝트를 열 때 이동할 씬(설정 다시 보기/수정)")]
    [SerializeField] private string blockUISceneName = "BlockEditorWizard";
    [Tooltip("\"이어서 진행\"으로 중단했던 시뮬레이션을 재개할 때 이동할 씬")]
    [SerializeField] private string simulationSceneName = "VRSimulationScene";

    private void Awake()
    {
        // 모든 버튼 참조를 가진 실제 메인 관리자에서만 입력을 한 번 복구했음.
        if (buttonLoad != null)
            RepairMainMenuInput();
    }

    private void Start()
    {
        Canvas mainCanvas = GetComponentInParent<Canvas>();
        if (mainCanvas == null)
            mainCanvas = FindFirstObjectByType<Canvas>();
        NewGameCreator.InstallGeneratedBackground(mainCanvas);

        RefreshSavedRestaurantName();
        if (buttonQuit != null) buttonQuit.onClick.AddListener(HandleQuit);
        if (buttonHelp != null) buttonHelp.onClick.AddListener(HandleHelp);
        if (buttonContinue != null) buttonContinue.onClick.AddListener(HandleContinue);
        if (buttonLoad != null)
        {
            buttonLoad.onClick.RemoveListener(HandleLoad);
            buttonLoad.onClick.AddListener(HandleLoad);
            buttonLoad.interactable = true;
        }
        if (buttonNewGame != null) buttonNewGame.onClick.AddListener(HandleNewGame);

        if (buttonProjectName != null) buttonProjectName.onClick.AddListener(OpenSavedProject);
        if (buttonLoadClose != null) buttonLoadClose.onClick.AddListener(CloseLoadProjectPanel);

        if (loadProjectPanel != null) loadProjectPanel.SetActive(false);
    }

    private void RefreshSavedRestaurantName()
    {
        if (textProjectName == null) return;
        string savedName = PlayerPrefs.GetString("ProjectName", string.Empty);
        bool hasSavedRestaurant = !string.IsNullOrWhiteSpace(savedName);
        bool hasSnapshot = BlockEditorProjectStorage.HasSavedSnapshot();
        textProjectName.text = hasSavedRestaurant
            ? savedName
            : "저장된 프로젝트가 없습니다.";
        if (buttonProjectName != null)
            buttonProjectName.interactable = hasSavedRestaurant && hasSnapshot;
    }

    /// <summary>
    /// 깨진 입력 액션 참조를 제거하고 메인 메뉴의 마우스와 터치 입력을 복구했음.
    /// </summary>
    private void RepairMainMenuInput()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            eventSystem = FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);

        if (eventSystem == null)
        {
            GameObject eventSystemObject = new GameObject("EventSystem");
            eventSystem = eventSystemObject.AddComponent<EventSystem>();
        }

        eventSystem.enabled = true;

        InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (inputModule == null)
            inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();

        if (inputModule.actionsAsset == null)
        {
            inputModule.AssignDefaultActions();
        }
        inputModule.enabled = true;

        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
            if (raycaster == null)
                raycaster = canvas.gameObject.AddComponent<GraphicRaycaster>();

            raycaster.enabled = true;
        }

        Debug.Log("[메인 메뉴 UI] 마우스/터치 입력을 복구했음.");
    }

    private void HandleQuit()
    {
        Debug.Log("[MainMenuManager] 종료 버튼 클릭");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void HandleHelp()
    {
        Debug.Log("[MainMenuManager] 도움말 버튼 클릭");
    }

    private void HandleContinue()
    {
        Debug.Log("[MainMenuManager] 이어서 진행 클릭");

        // "이어서 진행"은 저장된 시뮬레이션 설정으로 VRSimulationScene을 처음부터 다시 실행합니다.
        SceneManager.LoadScene(simulationSceneName);
    }

    private void HandleLoad()
    {
        // 패널을 열 때마다 블록 에디터에서 저장한 최신 식당 이름을 표시합니다.
        RefreshSavedRestaurantName();

        if (loadProjectPanel != null)
            loadProjectPanel.SetActive(true);
    }

    private void OpenSavedProject()
    {
        string projectName = PlayerPrefs.GetString("ProjectName", "");

        if (string.IsNullOrEmpty(projectName))
        {
            Debug.LogWarning("저장된 프로젝트가 없습니다.");
            return;
        }

        if (!BlockEditorProjectStorage.HasSavedSnapshot())
        {
            Debug.LogWarning(
                "저장된 BlockEditor 설정이 없습니다. BlockEditor에서 돌아가기 또는 적용으로 저장한 뒤 다시 불러와 주세요.");
            return;
        }

        // "불러오기"는 저장된 프로젝트 설정을 BlockEditorWizard에서 다시 열어 확인/수정합니다.
        Debug.Log($"저장된 프로젝트 불러오기: {projectName} -> {blockUISceneName}");
        PlayerPrefs.SetInt(BlockEditorProjectStorage.PendingLoadKey, 1);
        PlayerPrefs.Save();
        SceneManager.LoadScene(blockUISceneName);
    }

    private void HandleNewGame()
    {
        Debug.Log("[MainMenuManager] 새로 만들기 클릭");

        if (newGamePanel != null)
            newGamePanel.SetActive(true);
    }

    private void CloseLoadProjectPanel()
    {
        if (loadProjectPanel != null)
            loadProjectPanel.SetActive(false);
    }
}

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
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
    [SerializeField] private string blockUISceneName = "SampleScene";

    private void Start()
    {
        if (buttonQuit != null) buttonQuit.onClick.AddListener(HandleQuit);
        if (buttonHelp != null) buttonHelp.onClick.AddListener(HandleHelp);
        if (buttonContinue != null) buttonContinue.onClick.AddListener(HandleContinue);
        if (buttonLoad != null) buttonLoad.onClick.AddListener(HandleLoad);
        if (buttonNewGame != null) buttonNewGame.onClick.AddListener(HandleNewGame);

        if (buttonProjectName != null) buttonProjectName.onClick.AddListener(OpenSavedProject);
        if (buttonLoadClose != null) buttonLoadClose.onClick.AddListener(CloseLoadProjectPanel);

        if (loadProjectPanel != null) loadProjectPanel.SetActive(false);
    }

    private void HandleQuit()
    {
        Debug.Log("[MainMenuManager] 종료 버튼 클릭");
    }

    private void HandleHelp()
    {
        Debug.Log("[MainMenuManager] 도움말 버튼 클릭");
    }

    private void HandleContinue()
    {
        Debug.Log("[MainMenuManager] 이어서 진행 클릭");
    }

    private void HandleLoad()
    {
        string projectName = PlayerPrefs.GetString("ProjectName", "");

        if (string.IsNullOrEmpty(projectName))
        {
            textProjectName.text = "저장된 프로젝트가 없습니다.";
            buttonProjectName.interactable = false;
        }
        else
        {
            textProjectName.text = projectName;
            buttonProjectName.interactable = true;
        }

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

        Debug.Log("저장된 프로젝트 실행: " + projectName);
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
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;


/// <summary>
/// 새 프로젝트를 생성하는 클래스
///
/// 주요 기능
/// - 프로젝트 이름 입력
/// - 프로젝트 이름 저장(PlayerPrefs)
/// - 기존 블록 저장 데이터 초기화
/// - Block UI(Scene)로 이동
/// </summary>

public class NewGameCreator : MonoBehaviour
{
    [SerializeField] private InputField restaurantNameInput;
    [SerializeField] private Button saveButton;

    [SerializeField] private string nextScene = "SampleScene";

    private void Start()
    {
        if (saveButton != null)
            saveButton.onClick.AddListener(CreateProject);
    }

    private void CreateProject()
    {
        string projectName = restaurantNameInput.text.Trim();

        if (string.IsNullOrEmpty(projectName))
        {
            Debug.LogWarning("프로젝트 이름을 입력하세요.");
            return;
        }

        // 프로젝트명 저장
        PlayerPrefs.SetString("ProjectName", projectName);

        // 새 프로젝트 생성 시 기존 블록 저장 데이터 삭제
        PlayerPrefs.DeleteKey("BlockSaveData");

        PlayerPrefs.Save();

        Debug.Log("저장 완료 : " + projectName);

        // 블록 씬 이동
        SceneManager.LoadScene(nextScene);
    }
}
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;


/// <summary>
/// �� ������Ʈ�� �����ϴ� Ŭ����
///
/// �ֿ� ���
/// - ������Ʈ �̸� �Է�
/// - ������Ʈ �̸� ����(PlayerPrefs)
/// - ���� ���� ���� ������ �ʱ�ȭ
/// - Block UI(Scene)�� �̵�
/// </summary>

public class NewGameCreator : MonoBehaviour
{
    [SerializeField] private TMP_InputField restaurantNameInput;
    [SerializeField] private Button saveButton;

    [SerializeField] private string nextScene = "SampleScene";

    private void Start()
    {
        if (saveButton != null)
            saveButton.onClick.AddListener(CreateProject);
    }

    private void Update()
{
    if (restaurantNameInput != null)
    {
        Debug.Log("현재 입력값: " + restaurantNameInput.text);
    }
}

    private void CreateProject()
    {
        string projectName = restaurantNameInput.text.Trim();

        if (string.IsNullOrEmpty(projectName))
        {
            Debug.LogWarning("������Ʈ �̸��� �Է��ϼ���.");
            return;
        }

        // ������Ʈ�� ����
        PlayerPrefs.SetString("ProjectName", projectName);

        // �� ������Ʈ ���� �� ���� ���� ���� ������ ����
        PlayerPrefs.DeleteKey("BlockSaveData");

        PlayerPrefs.Save();

        Debug.Log("���� �Ϸ� : " + projectName);

        // ���� �� �̵�
        SceneManager.LoadScene(nextScene);
    }
}
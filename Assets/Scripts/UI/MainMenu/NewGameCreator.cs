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
    private static NewGameCreator activeCreator;

    [SerializeField] private TMP_InputField restaurantNameInput;
    [SerializeField] private Button saveButton;

    [SerializeField] private string nextScene = "BlockEditor";

    private void Start()
    {
        // MainMenu 씬에 남아 있는 중복 컴포넌트 중 실제 입력창이 연결된
        // 첫 번째 인스턴스만 영업 시작 버튼을 담당합니다.
        if (restaurantNameInput == null || saveButton == null ||
            (activeCreator != null && activeCreator != this))
        {
            enabled = false;
            return;
        }

        activeCreator = this;
        saveButton.onClick.RemoveListener(CreateProject);
        saveButton.onClick.AddListener(CreateProject);
        EnsureGeneratedBackground();
        ApplyBlockEditorTheme();
    }

    private void EnsureGeneratedBackground()
    {
        Canvas canvas = restaurantNameInput.GetComponentInParent<Canvas>();
        InstallGeneratedBackground(canvas);
    }

    public static void InstallGeneratedBackground(Canvas canvas)
    {
        if (canvas == null || canvas.transform.Find("GeneratedRestaurantBackground") != null)
            return;

        Texture2D texture = Resources.Load<Texture2D>(
            "UI/MainMenuRestaurantBackground"
        );
        if (texture == null)
        {
            Debug.LogWarning("메인 메뉴 생성 배경 이미지를 불러오지 못했습니다.");
            return;
        }

        GameObject backgroundObject = new GameObject(
            "GeneratedRestaurantBackground",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(RawImage)
        );
        backgroundObject.transform.SetParent(canvas.transform, false);
        backgroundObject.transform.SetAsFirstSibling();

        RectTransform backgroundRect =
            backgroundObject.GetComponent<RectTransform>();
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = Vector2.zero;
        backgroundRect.offsetMax = Vector2.zero;

        RawImage background = backgroundObject.GetComponent<RawImage>();
        background.texture = texture;
        background.color = Color.white;
        background.raycastTarget = false;
    }

    private void ApplyBlockEditorTheme()
    {
        Color pageColor = new Color32(162, 161, 174, 255);
        Color panelColor = new Color32(113, 148, 179, 255);
        Color goldColor = new Color32(255, 192, 0, 255);
        Color inputColor = new Color32(126, 126, 126, 255);
        Color greenColor = new Color32(18, 198, 119, 255);

        Transform panelRoot = FindCommonAncestor(
            restaurantNameInput.transform,
            saveButton.transform
        );

        if (panelRoot != null)
        {
            Image panelImage = panelRoot.GetComponent<Image>();
            if (panelImage != null) panelImage.color = panelColor;

            Transform parent = panelRoot.parent;
            if (parent != null)
            {
                Image pageImage = parent.GetComponent<Image>();
                if (pageImage != null) pageImage.color = pageColor;
            }

            foreach (TMP_Text label in panelRoot.GetComponentsInChildren<TMP_Text>(true))
            {
                string value = label.text.Trim();
                if (value == "Custom")
                {
                    label.text = "새 식당 만들기";
                    label.color = new Color32(119, 88, 0, 255);
                    Image header = label.transform.parent != null
                        ? label.transform.parent.GetComponent<Image>()
                        : null;
                    if (header != null) header.color = goldColor;
                }
                else if (value.Contains("식당 이름"))
                {
                    label.color = new Color32(13, 39, 86, 255);
                }
            }
        }

        foreach (TMP_Text label in FindObjectsByType<TMP_Text>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None))
        {
            if (label.text.Trim() != "Custom") continue;
            label.text = "새 식당 만들기";
            label.color = new Color32(119, 88, 0, 255);
            Image header = label.transform.parent != null
                ? label.transform.parent.GetComponent<Image>()
                : null;
            if (header != null) header.color = goldColor;
        }

        Image inputImage = restaurantNameInput.GetComponent<Image>();
        if (inputImage != null) inputImage.color = inputColor;
        if (restaurantNameInput.textComponent != null)
            restaurantNameInput.textComponent.color = Color.white;
        if (restaurantNameInput.placeholder is TMP_Text placeholder)
            placeholder.color = new Color(1f, 1f, 1f, 0.55f);
        AddOutline(restaurantNameInput.gameObject, goldColor, 2f);

        Image buttonImage = saveButton.GetComponent<Image>();
        if (buttonImage != null) buttonImage.color = greenColor;
        TMP_Text buttonLabel = saveButton.GetComponentInChildren<TMP_Text>(true);
        if (buttonLabel != null)
        {
            buttonLabel.color = new Color32(0, 75, 49, 255);
            buttonLabel.fontStyle = FontStyles.Bold;
        }
        AddOutline(saveButton.gameObject, new Color32(0, 121, 78, 255), 2f);
    }

    private static Transform FindCommonAncestor(Transform first, Transform second)
    {
        for (Transform candidate = first; candidate != null; candidate = candidate.parent)
        {
            if (second == candidate || second.IsChildOf(candidate))
                return candidate;
        }
        return null;
    }

    private static void AddOutline(GameObject target, Color color, float distance)
    {
        Outline outline = target.GetComponent<Outline>();
        if (outline == null) outline = target.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(distance, -distance);
        outline.useGraphicAlpha = true;
    }

    private void OnDestroy()
    {
        if (activeCreator == this)
            activeCreator = null;
    }

    private void CreateProject()
    {
        if (restaurantNameInput == null)
        {
            Debug.LogError("식당 이름 입력칸이 연결되지 않았습니다.");
            return;
        }

        string projectName = restaurantNameInput.text.Trim();

        if (string.IsNullOrEmpty(projectName))
        {
            Debug.LogWarning("������Ʈ �̸��� �Է��ϼ���.");
            return;
        }

        // ������Ʈ�� ����
        PlayerPrefs.SetString("ProjectName", projectName);

        BlockEditorProjectStorage.ClearProjectData();

        Debug.Log("���� �Ϸ� : " + projectName);

        // ���� �� �̵�
        SceneManager.LoadScene(nextScene);
    }
}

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

    private void OnEnable()
    {
        ApplyScenarioNameInputGuard();
    }

    private void Start()
    {
        ApplyScenarioNameInputGuard();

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

    private void ApplyScenarioNameInputGuard()
    {
        if (restaurantNameInput == null)
            return;

        // 글자 지도(textInfo)로 지우는 경로는 한글 조합 길이와 어긋나 Remove가 실패합니다.
        // 리치텍스트 편집을 켜면 문자열 위치에서 한 글자만 지웁니다.
        restaurantNameInput.characterLimit = 0;
        restaurantNameInput.richText = false;
        restaurantNameInput.onFocusSelectAll = false;
        restaurantNameInput.isRichTextEditingAllowed = true;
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

        // 블록 에디터 위저드 톤의 설문지 배경(MainMenuSurveyBackground)을 깐다. 없으면 #F5F5F5 단색.
        GameObject backgroundObject = new GameObject(
            "GeneratedRestaurantBackground",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)
        );
        backgroundObject.transform.SetParent(canvas.transform, false);
        backgroundObject.transform.SetAsFirstSibling();

        RectTransform backgroundRect =
            backgroundObject.GetComponent<RectTransform>();
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = Vector2.zero;
        backgroundRect.offsetMax = Vector2.zero;

        Image background = backgroundObject.GetComponent<Image>();
        background.sprite = Resources.Load<Sprite>("UI/MainMenuSurveyBackground");
        background.color = background.sprite != null ? Color.white : (Color)WizardSkin.Page;
        background.raycastTarget = false;
    }

    private void ApplyBlockEditorTheme()
    {
        // 설문지 스킨 팔레트(WizardSkin)와 맞춘 색. 변수 이름은 예전 테마 그대로 둔다.
        Color pageColor = WizardSkin.Surface;
        Color panelColor = WizardSkin.Surface;
        Color goldColor = WizardSkin.SubSurface;
        Color inputColor = WizardSkin.Field;
        Color greenColor = WizardSkin.Blue;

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
                    label.color = WizardSkin.Ink;
                    Image header = label.transform.parent != null
                        ? label.transform.parent.GetComponent<Image>()
                        : null;
                    if (header != null) header.color = goldColor;
                }
                else if (value == "Preset")
                {
                    label.text = "프리셋";
                    label.color = WizardSkin.Ink;
                    Image header = label.transform.parent != null
                        ? label.transform.parent.GetComponent<Image>()
                        : null;
                    if (header != null) header.color = goldColor;
                }
                else if (value.Contains("시나리오명"))
                {
                    label.color = WizardSkin.Ink;
                }
            }
        }

        foreach (TMP_Text label in FindObjectsByType<TMP_Text>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None))
        {
            string value = label.text.Trim();
            if (value != "Custom" && value != "Preset") continue;
            label.text = value == "Custom" ? "새 식당 만들기" : "프리셋";
            label.color = WizardSkin.Ink;
            Image header = label.transform.parent != null
                ? label.transform.parent.GetComponent<Image>()
                : null;
            if (header != null) header.color = goldColor;
        }

        Image inputImage = restaurantNameInput.GetComponent<Image>();
        if (inputImage != null) inputImage.color = inputColor;
        if (restaurantNameInput.textComponent != null)
            restaurantNameInput.textComponent.color = WizardSkin.Ink;
        if (restaurantNameInput.placeholder is TMP_Text placeholder)
            placeholder.color = WizardSkin.Mute;
        AddOutline(restaurantNameInput.gameObject, Color.clear, 0f); // 테두리는 씬의 SkinBorder가 담당

        Image buttonImage = saveButton.GetComponent<Image>();
        if (buttonImage != null) buttonImage.color = greenColor;
        TMP_Text buttonLabel = saveButton.GetComponentInChildren<TMP_Text>(true);
        if (buttonLabel != null)
        {
            buttonLabel.color = Color.white;
            buttonLabel.fontStyle = FontStyles.Bold;
        }
        AddOutline(saveButton.gameObject, Color.clear, 0f);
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
        // 기존 식당들은 그대로 두고, 새 식당을 목록에 추가한 뒤 그 식당으로 작업한다.
        BlockEditorProjectStorage.CreateProject(projectName);

        Debug.Log("���� �Ϸ� : " + projectName);

        // ���� �� �̵�
        SceneManager.LoadScene(nextScene);
    }
}

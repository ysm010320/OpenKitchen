using System.Collections;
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
    private Button buttonSettings;
    private GameObject settingsPanel;

    [Header("Panels")]
    [SerializeField] private GameObject newGamePanel;
    [SerializeField] private GameObject loadProjectPanel;
    [Tooltip("비워 두면 Canvas 아래 HelpPanel을 찾아 씁니다.")]
    [SerializeField] private GameObject helpPanel;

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

        RefreshSavedRestaurantName();
        if (buttonQuit != null) buttonQuit.onClick.AddListener(HandleQuit);
        if (buttonHelp != null) buttonHelp.onClick.AddListener(HandleHelp);
        if (buttonContinue != null)
        {
            buttonContinue.onClick.AddListener(HandleContinue);
            // 한 번도 시뮬레이션을 시작한 적이 없으면(저장된 시뮬레이션 설정 없음) 이어서 진행할 게 없으므로 누를 수 없게 합니다.
            // 예전에는 눌리면 손님 없는 빈 식당만 열렸습니다(2026-11-30 퀘스트 첫 실행에서 확인).
            buttonContinue.interactable = !string.IsNullOrEmpty(PlayerPrefs.GetString("SimulationData", string.Empty));
        }
        if (buttonLoad != null)
        {
            buttonLoad.onClick.RemoveListener(HandleLoad);
            buttonLoad.onClick.AddListener(HandleLoad);
            buttonLoad.interactable = true;
        }
        EnsureSettingsButton();
        if (buttonNewGame != null) buttonNewGame.onClick.AddListener(HandleNewGame);
        if (buttonSettings != null)
        {
            buttonSettings.onClick.RemoveListener(OpenSettingsPanel);
            buttonSettings.onClick.AddListener(OpenSettingsPanel);
            AudioManager.BindButtonClick(buttonSettings);
        }

        if (buttonProjectName != null) buttonProjectName.onClick.AddListener(OpenSavedProject);
        if (buttonLoadClose != null) buttonLoadClose.onClick.AddListener(CloseLoadProjectPanel);
        SetupHelpPanel(mainCanvas);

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

    // ---------------- 불러오기: 여러 식당 목록 ----------------

    private const string ProjectListName = "ProjectList";
    private const float ProjectRowHeight = 72f;

    /// <summary>
    /// 불러오기 창 안에 저장된 식당 목록을 그립니다. 줄을 누르면 그 식당을 열고,
    /// ▲▼ 버튼으로 목록 순서를 바꿉니다. (예전 단일 이름 버튼은 숨깁니다.)
    /// </summary>
    private void RebuildProjectList()
    {
        if (loadProjectPanel == null) return;
        CloseDeleteConfirm();
        if (buttonProjectName != null) buttonProjectName.gameObject.SetActive(false);

        RectTransform content = EnsureProjectListContent();
        for (int i = content.childCount - 1; i >= 0; i--)
            { GameObject old = content.GetChild(i).gameObject; old.transform.SetParent(null, false); Destroy(old); }

        var projects = BlockEditorProjectStorage.GetProjects();
        string activeId = BlockEditorProjectStorage.GetActiveProjectId();
        TMP_FontAsset font = textProjectName != null ? textProjectName.font : null;

        if (projects.Count == 0)
        {
            TMP_Text empty = NewListText("Empty", content, font,
                "저장된 식당이 없습니다. '새로 만들기'로 식당을 만들어 보세요.", 20f, WizardSkin.InkSub,
                FontStyles.Normal, TextAlignmentOptions.Center);
            LayoutElement emptyLayout = empty.gameObject.AddComponent<LayoutElement>();
            emptyLayout.preferredHeight = 120f;
            return;
        }

        for (int i = 0; i < projects.Count; i++)
            CreateProjectRow(content, projects[i], i, projects.Count, projects[i].id == activeId, font);
    }

    private RectTransform EnsureProjectListContent()
    {
        Transform existing = loadProjectPanel.transform.Find(ProjectListName + "/Viewport/Content");
        if (existing != null) return (RectTransform)existing;

        RectTransform list = NewListRect(ProjectListName, loadProjectPanel.transform);
        list.anchorMin = Vector2.zero;
        list.anchorMax = Vector2.one;
        list.offsetMin = new Vector2(32f, 28f);
        list.offsetMax = new Vector2(-32f, -84f);

        RectTransform viewport = NewListRect("Viewport", list);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = new Vector2(-18f, 0f); // 오른쪽은 스크롤바 자리
        viewport.gameObject.AddComponent<RectMask2D>();
        Image hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0f); // 휠 스크롤을 받기 위한 투명 영역

        RectTransform content = NewListRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;
        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        // 끌려고 집어 든 줄이 살짝 커지고 그림자가 생겨도 목록 경계에서 잘리지 않게 안쪽 여백을 둔다.
        layout.padding = new RectOffset(12, 12, 8, 8);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = list.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        scroll.verticalScrollbar = CreateListScrollbar(list);
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        return content;
    }

    /// <summary>목록 오른쪽의 세로 스크롤바(회색 홈 + 진한 손잡이, 둥근 모서리).</summary>
    private static Scrollbar CreateListScrollbar(RectTransform list)
    {
        RectTransform bar = NewListRect("Scrollbar", list);
        bar.anchorMin = new Vector2(1f, 0f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(1f, 0.5f);
        bar.sizeDelta = new Vector2(8f, 0f);
        bar.anchoredPosition = Vector2.zero;
        Image track = bar.gameObject.AddComponent<Image>();
        track.color = WizardSkin.SubSurface;
        WizardSkin.MakeRounded(track, 4);

        RectTransform area = NewListRect("SlidingArea", bar);
        SetListRect(area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        RectTransform handle = NewListRect("Handle", area);
        SetListRect(handle, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color32(199, 199, 204, 255);
        WizardSkin.MakeRounded(handleImage, 4);

        Scrollbar scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImage;
        ColorBlock colors = scrollbar.colors;
        colors.highlightedColor = new Color(0.85f, 0.85f, 0.88f, 1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.75f, 1f);
        scrollbar.colors = colors;
        return scrollbar;
    }

    private void CreateProjectRow(RectTransform content, BlockEditorProjectStorage.ProjectInfo info,
        int index, int count, bool isActive, TMP_FontAsset font)
    {
        RectTransform row = NewListRect("Project_" + info.id, content);
        LayoutElement rowLayout = row.gameObject.AddComponent<LayoutElement>();
        rowLayout.preferredHeight = ProjectRowHeight;
        rowLayout.minHeight = ProjectRowHeight;

        // 줄 전체가 '열기' 버튼
        Image rowImage = row.gameObject.AddComponent<Image>();
        rowImage.color = isActive ? WizardSkin.SubSurface : WizardSkin.Surface;
        WizardSkin.MakeRounded(rowImage, 8);
        WizardSkin.AddBorder(row, isActive ? WizardSkin.Blue : WizardSkin.Line, 8, isActive ? 2 : 1);
        Button open = row.gameObject.AddComponent<Button>();
        open.targetGraphic = rowImage;
        WizardSkin.TintTransition(open);
        string id = info.id;
        open.onClick.AddListener(() => OpenProject(id));
        AudioManager.BindButtonClick(open);

        TMP_Text name = NewListText("Name", row, font, info.name, 22f, WizardSkin.Ink,
            FontStyles.Bold, TextAlignmentOptions.BottomLeft);
        // 한 줄 높이(약 32px)보다 칸이 낮으면 말줄임 설정 때문에 글자가 통째로 안 보이므로 넉넉히 잡는다.
        SetListRect(name.rectTransform, new Vector2(0f, 0.42f), new Vector2(1f, 1f),
            new Vector2(52f, 0f), new Vector2(-104f, -2f));

        string detail = string.IsNullOrWhiteSpace(info.region) ? "지역 미설정" : info.region;
        if (!string.IsNullOrWhiteSpace(info.updatedAt)) detail += "  ·  저장 " + info.updatedAt;
        if (isActive) detail += "  ·  최근 작업";
        TMP_Text sub = NewListText("Detail", row, font, detail, 16f, WizardSkin.InkSub,
            FontStyles.Normal, TextAlignmentOptions.TopLeft);
        SetListRect(sub.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f),
            new Vector2(52f, 8f), new Vector2(-104f, -2f));

        // 왼쪽 손잡이(≡): 여기를 잡고 위/아래로 끌 때만 순서가 바뀐다. 줄의 나머지 부분은 클릭=열기.
        RectTransform grip = NewListRect("Grip", row);
        SetListRect(grip, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(6f, 6f), new Vector2(46f, -6f));
        Image gripHit = grip.gameObject.AddComponent<Image>();
        gripHit.color = new Color(1f, 1f, 1f, 0f); // 잡을 수 있는 투명 영역
        TMP_Text gripIcon = NewListText("Icon", grip, font, "≡", 26f, WizardSkin.InkSub,
            FontStyles.Normal, TextAlignmentOptions.Center);
        SetListRect(gripIcon.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        CreateDeleteButton(row, font, id, info.name, new Vector2(-88f, 0f));

        ProjectRowDrag drag = grip.gameObject.AddComponent<ProjectRowDrag>();
        drag.ProjectId = id;
        drag.Row = row;
        drag.Scroll = row.GetComponentInParent<ScrollRect>();
        drag.OnReordered = order =>
        {
            BlockEditorProjectStorage.SetProjectOrder(order);
            RebuildProjectList();
        };
    }

    private const string DeleteConfirmName = "DeleteConfirmPopup";

    /// <summary>삭제 버튼: 누르면 "정말 삭제하시겠습니까?" 확인 팝업을 띄운다.</summary>
    private void CreateDeleteButton(RectTransform row, TMP_FontAsset font, string id, string projectName,
        Vector2 position)
    {
        RectTransform rect = NewListRect("Delete", row);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.sizeDelta = new Vector2(76f, 44f);
        rect.anchoredPosition = position;
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = WizardSkin.Surface;
        WizardSkin.MakeRounded(image, 6);
        WizardSkin.AddBorder(rect, WizardSkin.Red, 6);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        WizardSkin.TintTransition(button);
        AudioManager.BindButtonClick(button);
        button.onClick.AddListener(() => ShowDeleteConfirm(id, projectName, font));

        TMP_Text text = NewListText("Text", rect, font, "삭제", 16f, WizardSkin.Red,
            FontStyles.Bold, TextAlignmentOptions.Center);
        SetListRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    /// <summary>불러오기 창 위에 삭제 확인 팝업을 띄운다. '삭제'를 눌러야만 실제로 지운다.</summary>
    private void ShowDeleteConfirm(string id, string projectName, TMP_FontAsset font)
    {
        CloseDeleteConfirm();

        // 뒤를 가리는 반투명 막(뒤쪽 버튼이 눌리지 않게 클릭을 막는다)
        RectTransform overlay = NewListRect(DeleteConfirmName, loadProjectPanel.transform);
        SetListRect(overlay, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        overlay.SetAsLastSibling();
        Image dim = overlay.gameObject.AddComponent<Image>();
        dim.color = new Color(0.08f, 0.08f, 0.1f, 0.35f);
        WizardSkin.MakeRounded(dim, 12);

        RectTransform card = NewListRect("Card", overlay);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(520f, 250f);
        Image cardImage = card.gameObject.AddComponent<Image>();
        cardImage.color = WizardSkin.Surface;
        WizardSkin.MakeRounded(cardImage, 12);
        WizardSkin.AddBorder(card, WizardSkin.Line, 12);
        WizardSkin.SoftShadow(card.gameObject, 0.22f, 6f);

        TMP_Text title = NewListText("Title", card, font, "정말 삭제하시겠습니까?", 24f, WizardSkin.Ink,
            FontStyles.Bold, TextAlignmentOptions.Center);
        SetListRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(24f, -78f), new Vector2(-24f, -30f));

        TMP_Text message = NewListText("Message", card, font,
            $"'{projectName}' 식당과 저장된 설정이 모두 지워지고\n되돌릴 수 없어요.", 17f, WizardSkin.InkSub,
            FontStyles.Normal, TextAlignmentOptions.Center);
        message.textWrappingMode = TextWrappingModes.Normal;
        message.overflowMode = TextOverflowModes.Overflow;
        SetListRect(message.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(24f, -146f), new Vector2(-24f, -84f));

        Button cancel = PopupButton(card, font, "취소", false, new Vector2(-122f, 44f));
        cancel.onClick.AddListener(CloseDeleteConfirm);

        Button confirm = PopupButton(card, font, "삭제", true, new Vector2(122f, 44f));
        confirm.onClick.AddListener(() =>
        {
            CloseDeleteConfirm();
            if (BlockEditorProjectStorage.DeleteProject(id))
            {
                Debug.Log("[MainMenuManager] 식당을 삭제했습니다: " + projectName);
                RebuildProjectList();
            }
        });
    }

    private Button PopupButton(RectTransform card, TMP_FontAsset font, string label, bool danger,
        Vector2 position)
    {
        RectTransform rect = NewListRect(danger ? "Button_Confirm" : "Button_Cancel", card);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(220f, 54f);
        rect.anchoredPosition = position;
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = danger ? (Color)WizardSkin.Red : WizardSkin.Surface;
        WizardSkin.MakeRounded(image, 8);
        if (!danger) WizardSkin.AddBorder(rect, WizardSkin.Line, 8);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        WizardSkin.TintTransition(button);
        AudioManager.BindButtonClick(button);

        TMP_Text text = NewListText("Text", rect, font, label, 19f,
            danger ? (Color)WizardSkin.Surface : WizardSkin.Ink, FontStyles.Bold, TextAlignmentOptions.Center);
        SetListRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return button;
    }

    private void CloseDeleteConfirm()
    {
        if (loadProjectPanel == null) return;
        Transform existing = loadProjectPanel.transform.Find(DeleteConfirmName);
        if (existing != null) Destroy(existing.gameObject);
    }

    private void OpenProject(string id)
    {
        if (!BlockEditorProjectStorage.OpenProject(id))
        {
            Debug.LogWarning("[MainMenuManager] 선택한 식당을 찾지 못했습니다.");
            return;
        }

        Debug.Log($"저장된 식당 불러오기: {PlayerPrefs.GetString("ProjectName", "")} -> {blockUISceneName}");
        SceneManager.LoadScene(blockUISceneName);
    }

    private static RectTransform NewListRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static TMP_Text NewListText(string name, Transform parent, TMP_FontAsset font, string value,
        float size, Color color, FontStyles style, TextAlignmentOptions alignment)
    {
        RectTransform rect = NewListRect(name, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = style;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        return text;
    }

    private static void SetListRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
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
        if (helpPanel != null)
        {
            helpPanel.SetActive(true);
            helpPanel.transform.SetAsLastSibling();
        }
    }

    /// <summary>사용법 창을 찾아 닫힌 상태로 두고, 창 안의 닫기(×) 버튼을 연결합니다.</summary>
    private void SetupHelpPanel(Canvas mainCanvas)
    {
        if (helpPanel == null && mainCanvas != null)
        {
            Transform found = mainCanvas.transform.Find("HelpPanel");
            if (found != null) helpPanel = found.gameObject;
        }
        if (helpPanel == null) return;

        helpPanel.SetActive(false);
        Transform close = helpPanel.transform.Find("PanelBackground/Button_Help_Close");
        Button closeButton = close != null ? close.GetComponent<Button>() : null;
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(CloseHelpPanel);
            closeButton.onClick.AddListener(CloseHelpPanel);
            AudioManager.BindButtonClick(closeButton);
        }
    }

    private void CloseHelpPanel()
    {
        if (helpPanel != null) helpPanel.SetActive(false);
    }

    private void HandleContinue()
    {
        Debug.Log("[MainMenuManager] 이어서 진행 클릭");

        // "이어서 진행"은 저장된 시뮬레이션 설정으로 VRSimulationScene을 처음부터 다시 실행합니다.
        LoadingScreen.LoadScene(simulationSceneName, LoadingScreen.Kind.Simulation);
    }

    private void HandleLoad()
    {
        // 패널을 열 때마다 블록 에디터에서 저장한 최신 식당 이름을 표시합니다.
        RefreshSavedRestaurantName();

        if (loadProjectPanel != null)
        {
            loadProjectPanel.SetActive(true);
            // 저장된 식당 목록(여러 개)을 최신 상태로 다시 그리고, 맨 위부터 보여줍니다.
            RebuildProjectList();
            ScrollRect listScroll = loadProjectPanel.GetComponentInChildren<ScrollRect>(true);
            if (listScroll != null)
            {
                Canvas.ForceUpdateCanvases();
                listScroll.verticalNormalizedPosition = 1f;
            }
        }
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

    private void EnsureSettingsButton()
    {
        if (buttonNewGame == null)
            return;

        Transform footer = buttonNewGame.transform.parent;
        Transform existing = footer != null ? footer.Find("Button_Settings") : null;
        // 설정 버튼은 지금 위쪽 머리말(Header)에 있어 새로 만들기 버튼 줄에서는 찾지 못합니다(2026-11-23 확인).
        // 메인메뉴 패널 전체에서 이름으로 찾습니다.
        if (existing == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name != "Button_Settings") continue;
                existing = child;
                break;
            }
        }
        if (existing == null)
            return;

        buttonSettings = existing.GetComponent<Button>();
        if (buttonSettings != null)
            buttonSettings.onClick.RemoveAllListeners();
    }

    private void OpenSettingsPanel()
    {
        if (settingsPanel == null)
            settingsPanel = CreateSettingsPanel();
        if (settingsPanel == null)
            return;

        settingsPanel.SetActive(true);
        settingsPanel.transform.SetAsLastSibling();
    }

    private void CloseSettingsPanel()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    private GameObject CreateSettingsPanel()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
            canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null)
            return null;

        TMP_FontAsset font = buttonNewGame != null
            ? buttonNewGame.GetComponentInChildren<TMP_Text>(true)?.font
            : null;

        RectTransform root = NewListRect("SettingsPanel", canvas.transform);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        Image dim = root.gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.35f);
        Button dimButton = root.gameObject.AddComponent<Button>();
        dimButton.transition = Selectable.Transition.None;
        dimButton.onClick.AddListener(CloseSettingsPanel);

        RectTransform card = NewListRect("Card", root);
        card.anchorMin = new Vector2(0.5f, 0.5f);
        card.anchorMax = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(480f, 220f);
        Image cardImage = card.gameObject.AddComponent<Image>();
        cardImage.color = WizardSkin.Surface;
        WizardSkin.MakeRounded(cardImage, 12);
        // 그림자(Shadow)는 월드 캔버스에서 카드 양옆에 가는 세로줄로 보여서 쓰지 않습니다(2026-11-23).

        TMP_Text title = NewListText(
            "Title", card, font, "설정", 28f, WizardSkin.Ink, FontStyles.Bold, TextAlignmentOptions.Center);
        SetListRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(24f, -72f), new Vector2(-72f, -16f));

        RectTransform close = NewListRect("Close", card);
        SetListRect(close, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-56f, -56f), new Vector2(-16f, -16f));
        Image closeImage = close.gameObject.AddComponent<Image>();
        closeImage.color = WizardSkin.Field;
        WizardSkin.MakeRounded(closeImage, 8);
        Button closeButton = close.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = closeImage;
        WizardSkin.TintTransition(closeButton);
        closeButton.onClick.AddListener(CloseSettingsPanel);
        AudioManager.BindButtonClick(closeButton);
        TMP_Text closeLabel = NewListText(
            // 글자 칸(40)이 글자 크기의 약 1.45배보다 낮으면 TMP 가 줄을 통째로 숨겨 ×가 안 보입니다. 24로 둡니다.
            "Label", close, font, "×", 24f, WizardSkin.Ink, FontStyles.Normal, TextAlignmentOptions.Center);
        SetListRect(closeLabel.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        closeLabel.raycastTarget = false;

        // 화면 모드(2026-11-23): 위저드·시뮬레이션·결과 보고서 창을 밝게/어둡게 중 무엇으로 열지 고릅니다.
        // 시뮬레이션 설정 창과 같은 저장값(HudTheme)을 씁니다. 메인메뉴 화면 자체는 밝은 그대로입니다.
        TMP_Text modeLabel = NewListText(
            "ThemeLabel", card, font, "화면 모드", 22f, WizardSkin.Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetListRect(modeLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(32f, -48f), new Vector2(0f, 8f));
        Image lightImage = CreateThemeButton(card, font, "밝게", new Vector2(-216f, -48f), new Vector2(-124f, 8f), false);
        Image darkImage = CreateThemeButton(card, font, "어둡게", new Vector2(-116f, -48f), new Vector2(-24f, 8f), true);

        void PaintThemeButtons()
        {
            bool dark = Simulation.HudTheme.IsDark;
            PaintThemeButton(lightImage, !dark);
            PaintThemeButton(darkImage, dark);
        }

        lightImage.GetComponent<Button>().onClick.AddListener(() => { Simulation.HudTheme.IsDark = false; PaintThemeButtons(); });
        darkImage.GetComponent<Button>().onClick.AddListener(() => { Simulation.HudTheme.IsDark = true; PaintThemeButtons(); });
        PaintThemeButtons();

        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    private static Image CreateThemeButton(RectTransform card, TMP_FontAsset font, string text,
        Vector2 offsetMin, Vector2 offsetMax, bool dark)
    {
        RectTransform rect = NewListRect(dark ? "ThemeDark" : "ThemeLight", card);
        SetListRect(rect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), offsetMin, offsetMax);
        Image image = rect.gameObject.AddComponent<Image>();
        WizardSkin.MakeRounded(image, 8);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        WizardSkin.TintTransition(button);
        AudioManager.BindButtonClick(button);
        TMP_Text label = NewListText("Label", rect, font, text, 20f, WizardSkin.Ink, FontStyles.Bold, TextAlignmentOptions.Center);
        SetListRect(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        label.raycastTarget = false;
        return image;
    }

    private static void PaintThemeButton(Image image, bool selected)
    {
        image.color = selected ? (Color)WizardSkin.Blue : WizardSkin.Field;
        TMP_Text label = image.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.color = selected ? Color.white : (Color)WizardSkin.Ink;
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

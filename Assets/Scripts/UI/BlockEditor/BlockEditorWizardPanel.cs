using System;
using System.Collections.Generic;
using System.Linq;
using NodeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Simulation.Compiler;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class BlockEditorWizardPanel : MonoBehaviour
{
    private static readonly string[] StepTitles =
    {
        "전체 손님 설정",
        "자동 착석 설정",
        "메뉴 주문 설정",
        "서빙 및 식사 설정",
        "돌발상황 설정"
    };

    private static readonly string[] StepDescriptions =
    {
        "지역 인구와 보정치로 실제 생성 인원을 계산해요.",
        "입장한 손님을 빈 테이블에 자동으로 배정해요.",
        "왼쪽에서 등록한 메뉴와 메뉴별 조리시간을 확인해요.",
        "음식을 서빙한 뒤 손님이 식사하는 시간을 정해요.",
        "음식 지연 불만의 발생 확률과 제한 시간을 정해요."
    };

    [SerializeField] private Sprite minusNormalSprite;
    [SerializeField] private Sprite minusPressedSprite;
    [SerializeField] private Sprite plusNormalSprite;
    [SerializeField] private Sprite plusPressedSprite;

    private const string SelectionOverlayName = "SelectionOverlay";
    private const string PopulationNoticeOverlayName = "PopulationNoticeOverlay";
    private const string GuestSourceModeKey = "WizardGuestSourceMode";
    private const string GuestCorrectionFlagsKey = "WizardGuestCorrectionFlags";
    private const string BaseGuestCountKey = "WizardBaseGuestCount";
    private const string ManualGuestCountKey = "WizardManualGuestCount";
    private const string GuestCountInputOverlayName = "GuestCountInputOverlay";
    private const string MenuCookTimeOverlayName = "MenuCookTimeOverlay";
    private const string MenuEatTimeOverlayName = "MenuEatTimeOverlay";
    private const string MenuCookTimesJsonKey = "WizardMenuCookTimesJson";
    private const string MenuEatTimesJsonKey = "WizardMenuEatTimesJson";
    private const string SelectedMenusKey = "WizardSelectedMenus";
    private const string SelectedMenusAllToken = "*";
    private const string CookTimeCompressKey = "WizardCookTimeCompress";
    private const string EatTimeCompressKey = "WizardEatTimeCompress";
    private const int MinCookMinutes = 1;
    private const int MaxCookMinutes = 1440;
    private const int DefaultCookMinutes = 10;
    private const int MinEatSeconds = 1;
    private const int MaxEatSeconds = 120;
    private const int DefaultEatSeconds = 5;
    private const float OverlayFontScale = 1.3f;

    private static float OverlayFontSize(float baseSize) => baseSize * OverlayFontScale;

    private void CloseWizardModals()
    {
        if (wizardRoot == null) return;

        Transform selection = wizardRoot.Find(SelectionOverlayName);
        if (selection != null) Destroy(selection.gameObject);

        Transform notice = wizardRoot.Find(PopulationNoticeOverlayName);
        if (notice != null) Destroy(notice.gameObject);

        Transform guestInput = wizardRoot.Find(GuestCountInputOverlayName);
        if (guestInput != null) Destroy(guestInput.gameObject);

        Transform cookTime = wizardRoot.Find(MenuCookTimeOverlayName);
        if (cookTime != null) Destroy(cookTime.gameObject);

        Transform eatTime = wizardRoot.Find(MenuEatTimeOverlayName);
        if (eatTime != null) Destroy(eatTime.gameObject);
    }

    [SerializeField] private TMP_FontAsset uiFont;
    private RectTransform wizardRoot;
    private RectTransform cardContent;
    private TMP_Text stepCounter;
    private TMP_Text cardTitle;
    private TMP_Text cardDescription;
    private TMP_Text populationResultText;
    private TMP_Text selectionHintText;
    private Button previousButton;
    private Button nextButton;
    private TMP_Text nextButtonText;
    private int currentStep;

    private void Awake()
    {
        if (gameObject.scene.name != "BlockEditorWizard") return;
        BuildIfNeeded();
    }

    private void OnEnable()
    {
        if (gameObject.scene.name != "BlockEditorWizard") return;
        BuildIfNeeded();
    }

    private void Start()
    {
        if (gameObject.scene.name != "BlockEditorWizard") return;
        BuildIfNeeded();
    }

    private void Update()
    {
        if (gameObject.scene.name != "BlockEditorWizard") return;
        EnforceWizardOnly();
    }

    private void BuildIfNeeded()
    {
        WizardSimulationCompiler.MigratePrefsAfterRemovingCookFoodStep();
        WizardSimulationCompiler.MigratePrefsAfterRemovingWaitStep();

        Transform existing = transform.Find("WizardSettingsRoot");
        if (existing != null)
        {
            if (Application.isPlaying)
                Destroy(existing.gameObject);
            else
                DestroyImmediate(existing.gameObject);
        }

        EnsureParentCanvasUsable();

        if (uiFont != null)
            TMPUIRuntimeConverter.ConfigureFont(uiFont);
        TMPUIRuntimeConverter.InstallOn(GetComponentInParent<Canvas>(true));

        RemoveLegacyChildren();
        EnsureButtonSprites();

        wizardRoot = CreatePanel("WizardSettingsRoot", transform,
            new Color32(112, 146, 176, 255));
        Stretch(wizardRoot, 22f, 22f, 22f, 22f);

        RectTransform header = CreatePanel("WizardHeader", wizardRoot,
            new Color32(183, 144, 67, 255));
        SetRect(header, new Vector2(0.04f, 0.86f), new Vector2(0.96f, 0.96f));
        CreateText("Title", header, "레스토랑 운영 설정", 50f,
            Color.white, TextAlignmentOptions.Center, FontStyles.Normal);

        stepCounter = CreateText("StepCounter", wizardRoot, "1 / 5", 30f,
            new Color32(39, 62, 92, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(stepCounter.rectTransform, new Vector2(0.38f, 0.79f),
            new Vector2(0.62f, 0.85f));

        RectTransform card = CreatePanel("StepCard", wizardRoot,
            new Color32(231, 233, 241, 255));
        SetRect(card, new Vector2(0.08f, 0.20f), new Vector2(0.92f, 0.79f));

        cardTitle = CreateText("StepTitle", card, string.Empty, 40f,
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(cardTitle.rectTransform, new Vector2(0.06f, 0.80f),
            new Vector2(0.94f, 0.96f));

        cardDescription = CreateText("StepDescription", card, string.Empty, 25f,
            new Color32(70, 76, 91, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(cardDescription.rectTransform, new Vector2(0.06f, 0.69f),
            new Vector2(0.94f, 0.81f));

        populationResultText = CreateText("PopulationResult", card, string.Empty, 27f,
            new Color32(202, 79, 71, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(populationResultText.rectTransform, new Vector2(0.06f, 0.61f),
            new Vector2(0.94f, 0.70f));

        selectionHintText = CreateText("SelectionHint", card,
            "▼ 가운데 버튼을 누르면 원본 블록의 설정 목록을 볼 수 있어요.", 30f,
            new Color32(48, 91, 130, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(selectionHintText.rectTransform, new Vector2(0.06f, 0.61f),
            new Vector2(0.94f, 0.70f));

        cardContent = CreateRect("Settings", card);
        SetRect(cardContent, new Vector2(0.08f, 0.07f), new Vector2(0.92f, 0.61f));

        previousButton = CreateButton("PreviousButton", wizardRoot, "이전",
            new Color32(126, 135, 151, 255), PreviousStep);
        SetRect(previousButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.07f), new Vector2(0.30f, 0.16f));

        nextButton = CreateButton("NextButton", wizardRoot, "다음",
            new Color32(20, 199, 120, 255), NextStep);
        nextButtonText = nextButton.GetComponentInChildren<TMP_Text>();
        SetRect(nextButton.GetComponent<RectTransform>(),
            new Vector2(0.70f, 0.07f), new Vector2(0.92f, 0.16f));

        ShowStep(0);
    }

    private void HideLegacyBlockEditorObjects(Transform wizard)
    {
        NodeWorkspaceManager manager = GetComponent<NodeWorkspaceManager>();
        if (manager != null) manager.enabled = false;

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child != wizard) child.gameObject.SetActive(false);
        }
        wizard.gameObject.SetActive(true);
        wizard.SetAsLastSibling();
    }

    private void EnforceWizardOnly()
    {
        NodeWorkspaceManager manager = GetComponent<NodeWorkspaceManager>();
        if (manager != null) manager.enabled = false;

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name == "WizardSettingsRoot") continue;
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
    }

    private void RemoveLegacyChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
    }

    private void PreviousStep()
    {
        ShowStep(Mathf.Max(0, currentStep - 1));
    }

    private void NextStep()
    {
        if (currentStep < StepTitles.Length - 1)
        {
            ShowStep(currentStep + 1);
            return;
        }

        ExecuteWizardSimulation();
    }

    private void ExecuteWizardSimulation()
    {
        UpdatePopulationCalculation();
        // 직접선택 모드는 인구 API 값을 쓰지 않고 사용자가 입력한 손님
        // 수를 그대로 사용하므로, API 연동이 안 되는 환경(빌드 등)에서도
        // 이 지역 인구수 체크에 막히면 안 됩니다.
        if (GetGuestSourceMode() != PopulationGuestCalculator.SourceModeManual &&
            PlayerPrefs.GetInt(BlockEditorPopulationConnector.PopulationKey, 0) <= 0)
        {
            ShowNoticeOverlay("선택 지역의 실제 인구수가 없습니다.");
            return;
        }
        string json = WizardSimulationCompiler.CompileToJson();
        if (string.IsNullOrWhiteSpace(json) || json == "{\"commands\":[]}")
        {
            Debug.LogError("[Wizard] 실행할 시뮬레이션 데이터를 만들지 못했습니다.");
            return;
        }

        const string targetScene = "VRSimulationScene";
        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogError($"[Wizard] Build Settings에서 '{targetScene}' 씬을 찾을 수 없습니다.");
            return;
        }

        BlockEditorProjectStorage.SaveAll();

        PlayerPrefs.SetInt("RestaurantWizardCompleted", 1);
        PlayerPrefs.SetString("SimulationData", json);
        PlayerPrefs.SetString("SimulationDataSource", "Wizard");
        PlayerPrefs.Save();
        Debug.Log($"[Wizard] 시뮬레이션 데이터 저장 완료\n{json}");
        SceneManager.LoadScene(targetScene);
    }

    public void RefreshCurrentStep()
    {
        if (cardContent == null || cardTitle == null) return;
        ShowStep(currentStep);
    }

    public void FlushWizardToPrefs()
    {
        UpdatePopulationCalculation();
    }

    private void ShowStep(int index)
    {
        currentStep = Mathf.Clamp(index, 0, StepTitles.Length - 1);
        stepCounter.text = $"{currentStep + 1} / {StepTitles.Length}";
        cardTitle.text = StepTitles[currentStep];
        cardDescription.text = StepDescriptions[currentStep];
        previousButton.gameObject.SetActive(currentStep > 0);
        nextButtonText.text = currentStep == StepTitles.Length - 1
            ? "시뮬레이션 테스트"
            : "다음";
        populationResultText.gameObject.SetActive(currentStep == 0);
        selectionHintText.gameObject.SetActive(currentStep != 0);

        EnsureButtonSprites();
        if (currentStep == 0) UpdatePopulationCalculation();
        ClearChildren(cardContent);
        List<string[]> rows = GetRows(currentStep);
        for (int i = 0; i < rows.Count; i++)
            CreateSettingRow(cardContent, rows[i], i, rows.Count);
    }

    private List<string[]> GetRows(int step)
    {
        switch (step)
        {
            case 0:
                int databasePopulation = PlayerPrefs.GetInt(
                    BlockEditorPopulationConnector.PopulationKey, 0);
                string populationStatus = PlayerPrefs.GetString(
                    BlockEditorPopulationConnector.PopulationStatusKey,
                    "왼쪽에서 시·군·구를 선택해 주세요");
                string baseGuestValue = FormatBaseGuestValueLabel();
                if (GetGuestSourceMode() != PopulationGuestCalculator.SourceModeManual &&
                    databasePopulation <= 0)
                    baseGuestValue = populationStatus;
                string[] populationRow = new[] {
                    "기본 손님수",
                    baseGuestValue
                };
                return new List<string[]> {
                    populationRow,
                    new[] { "시간대", "시간대 선택" },
                    new[] { "팀 크기 복수 선택", "1명", "2명", "3명", "4명", "5명", "6명" },
                    new[] { "다음 팀 최대 간격", "1초", "3초", "5초", "8초", "10초", "15초", "20초", "25초", "30초" }
                };
            case 1:
                return new List<string[]> {
                    new[] { "자동 착석", "빈 테이블을 찾아 자동 착석" }
                };
            case 2:
                return new List<string[]> {
                    new[] { "등록 메뉴", "메뉴 선택" },
                    new[] { "메뉴별 조리시간", "조리시간 설정" }
                };
            case 3:
                return new List<string[]> {
                    new[] { "메뉴별 식사시간", "식사시간 설정" }
                };
            default:
                return new List<string[]> {
                    new[] { "대상 손님", "현재 손님" },
                    new[] { "불만 유형", "음식 지연" },
                    new[] { "발생 확률", "10%", "20%", "30%", "50%", "75%", "100%" },
                    new[] { "제한 시간", "10초", "20초", "30초", "45초", "60초" },
                    new[] { "불만 메시지", "음식이 너무 늦게 나와요!" }
                };
        }
    }

    private void CreateSettingRow(RectTransform parent, string[] definition,
        int index, int count)
    {
        string label = definition[0];
        bool isBaseGuestRow = label == "기본 손님수";
        bool isTimeSlotRow = label == "시간대";
        bool isTeamMultiSelect = label == "팀 크기 복수 선택";
        bool isComplaintMessage = label == "불만 메시지";
        bool isRegisteredMenus = label == "등록 메뉴";
        bool isMenuCookTime = label == "메뉴별 조리시간";
        bool isMenuEatTime = label == "메뉴별 식사시간";
        bool hideStepperButtons =
            isBaseGuestRow || isTimeSlotRow || isTeamMultiSelect ||
            isRegisteredMenus || isMenuCookTime || isMenuEatTime ||
            isComplaintMessage ||
            label == "자동 착석" || label == "대상 손님" || label == "불만 유형";
        string[] options = definition.Length > 1
            ? new ArraySegment<string>(definition, 1, definition.Length - 1).ToArray()
            : new[] { "설정 없음" };
        float rowHeight = 1f / Mathf.Max(1, count);
        float top = 1f - index * rowHeight;
        RectTransform row = CreatePanel($"SettingRow_{index}", parent,
            new Color32(204, 213, 225, 255));
        SetRect(row, new Vector2(0f, top - rowHeight + 0.025f),
            new Vector2(1f, top - 0.025f));

        TMP_Text labelText = CreateText("Setting_Label", row, label, 21f,
            new Color32(20, 50, 88, 255), TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(labelText.rectTransform, new Vector2(0.05f, 0.12f),
            new Vector2(0.45f, 0.88f));

        Button minusButton = CreateSpriteSwapButton(
            "Minus", row, "−", minusNormalSprite, minusPressedSprite);
        SetRect(minusButton.GetComponent<RectTransform>(),
            new Vector2(0.47f, 0.17f), new Vector2(0.55f, 0.83f));

        Color stepColor = GetStepColor(currentStep);
        RectTransform valueBox = CreatePanel("ValueBox", row, stepColor);
        SetRect(valueBox, new Vector2(0.56f, 0.15f), new Vector2(0.86f, 0.85f));
        Button valueButton = valueBox.gameObject.AddComponent<Button>();
        valueButton.targetGraphic = valueBox.GetComponent<Image>();
        ApplyBlockButtonStyle(valueBox.gameObject, stepColor);
        TMP_Text valueText = CreateText("Value", valueBox, string.Empty, 20f,
            Color.white, TextAlignmentOptions.Center, FontStyles.Normal);

        Button plusButton = CreateSpriteSwapButton(
            "Plus", row, "+", plusNormalSprite, plusPressedSprite);
        SetRect(plusButton.GetComponent<RectTransform>(),
            new Vector2(0.87f, 0.17f), new Vector2(0.95f, 0.83f));

        string key = $"RestaurantWizard_S{currentStep}_R{index}";
        string valueKey = key + "_Value";
        string savedValue = PlayerPrefs.GetString(valueKey, string.Empty);
        int fallbackIndex = 0;
        if (label == "다음 팀 최대 간격")
        {
            int defaultIdx = Array.IndexOf(options, "8초");
            fallbackIndex = defaultIdx >= 0 ? defaultIdx : 0;
        }
        else if (label == "제한 시간")
        {
            int defaultIdx = Array.IndexOf(options, "30초");
            fallbackIndex = defaultIdx >= 0 ? defaultIdx : 0;
        }
        else if (label == "발생 확률")
        {
            int defaultIdx = Array.IndexOf(options, "20%");
            fallbackIndex = defaultIdx >= 0 ? defaultIdx : 0;
        }

        int selectedIndex;
        if (!string.IsNullOrEmpty(savedValue))
        {
            int savedIdx = Array.IndexOf(options, savedValue);
            selectedIndex = savedIdx >= 0 ? savedIdx : fallbackIndex;
        }
        else
        {
            selectedIndex = Mathf.Clamp(
                PlayerPrefs.GetInt(key, fallbackIndex), 0,
                Mathf.Max(0, options.Length - 1));
        }

        Action<int> applySelection = newIndex =>
        {
            selectedIndex = (newIndex + options.Length) % options.Length;
            valueText.text = options[selectedIndex] + "  ▼";
            PlayerPrefs.SetInt(key, selectedIndex);
            PlayerPrefs.SetString(key + "_Value", options[selectedIndex]);
            if (isComplaintMessage)
                PlayerPrefs.SetString("WizardComplaintMessage", options[selectedIndex]);
            BlockEditorProjectStorage.ScheduleAutoSave();
            if (currentStep == 0) UpdatePopulationCalculation();
        };

        valueText.text = options[selectedIndex] + "  ▼";
        string selectedValue = options[selectedIndex];
        if (PlayerPrefs.GetString(valueKey, string.Empty) != selectedValue)
            PlayerPrefs.SetString(valueKey, selectedValue);
        if (isComplaintMessage &&
            PlayerPrefs.GetString("WizardComplaintMessage", string.Empty) != selectedValue)
            PlayerPrefs.SetString("WizardComplaintMessage", selectedValue);
        minusButton.onClick.AddListener(() => applySelection(selectedIndex - 1));
        plusButton.onClick.AddListener(() => applySelection(selectedIndex + 1));
        valueButton.onClick.AddListener(() => ShowSelectionPanel(
            label,
            options,
            selectedIndex,
            applySelection,
            null));
        bool adjustable = options.Length > 1;
        minusButton.interactable = adjustable;
        plusButton.interactable = adjustable;

        if (isBaseGuestRow)
        {
            valueText.text = FormatBaseGuestValueLabel() + "  ▼";
            valueButton.onClick.RemoveAllListeners();
            valueButton.onClick.AddListener(() => ShowBaseGuestSourcePanel(valueText));
        }
        else if (isTimeSlotRow)
        {
            EnsureDefaultTimeSlotFlag();
            valueText.text = FormatTimeSlotLabel() + "  ▼";
            valueButton.onClick.RemoveAllListeners();
            valueButton.onClick.AddListener(() => ShowTimeSlotPanel(valueText));
        }
        else if (isTeamMultiSelect)
        {
            string multiKey = "WizardSelectedTeamSizes";
            string selectedTeams = PlayerPrefs.GetString(multiKey, "3,4");
            valueText.text = FormatTeamSizes(selectedTeams) + "  ▼";
            valueButton.onClick.RemoveAllListeners();
            valueButton.onClick.AddListener(() => ShowTeamSizePanel(
                multiKey,
                valueText));
        }
        else if (isRegisteredMenus)
        {
            valueText.text = FormatSelectedMenusLabel() + "  ▼";
            valueButton.onClick.RemoveAllListeners();
            valueButton.onClick.AddListener(() => ShowRegisteredMenuPanel(valueText));
        }
        else if (isMenuCookTime)
        {
            valueText.text = "조리시간 설정  ▼";
            valueButton.onClick.RemoveAllListeners();
            valueButton.onClick.AddListener(() => ShowMenuCookTimePanel(valueText));
        }
        else if (isMenuEatTime)
        {
            valueText.text = "식사시간 설정  ▼";
            valueButton.onClick.RemoveAllListeners();
            valueButton.onClick.AddListener(() => ShowMenuEatTimePanel(valueText));
        }

        if (hideStepperButtons)
        {
            minusButton.gameObject.SetActive(false);
            plusButton.gameObject.SetActive(false);
        }

        AudioManager.BindButtonClick(minusButton);
        AudioManager.BindButtonClick(plusButton);
        AudioManager.BindButtonClick(valueButton);
    }

    [Serializable]
    private sealed class MenuCookTimeCatalog
    {
        public List<MenuCookTimeEntry> items = new List<MenuCookTimeEntry>();
    }

    [Serializable]
    private sealed class MenuCookTimeEntry
    {
        public string name;
        public int minutes;
    }

    [Serializable]
    private sealed class MenuEatTimeCatalog
    {
        public List<MenuEatTimeEntry> items = new List<MenuEatTimeEntry>();
    }

    [Serializable]
    private sealed class MenuEatTimeEntry
    {
        public string name;
        public int seconds;
    }

    private static string[] GetRegisteredMenuNames()
    {
        return BlockEditorRestaurantProfile.GetSavedSimulationMenuOptions()
            .Select(value => value.Split(':')[0].Trim())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct()
            .ToArray();
    }

    private static bool IsAllMenusSelected()
    {
        string raw = PlayerPrefs.GetString(SelectedMenusKey, SelectedMenusAllToken);
        return string.IsNullOrWhiteSpace(raw) || raw.Trim() == SelectedMenusAllToken;
    }

    private static HashSet<string> LoadSelectedMenuSet(string[] allMenus)
    {
        HashSet<string> selected = new HashSet<string>();
        if (allMenus == null || allMenus.Length == 0) return selected;
        if (IsAllMenusSelected()) return selected;

        foreach (string part in PlayerPrefs.GetString(SelectedMenusKey, string.Empty).Split(','))
        {
            string name = part.Trim();
            if (string.IsNullOrWhiteSpace(name)) continue;
            for (int i = 0; i < allMenus.Length; i++)
            {
                if (string.Equals(allMenus[i], name, StringComparison.Ordinal))
                {
                    selected.Add(allMenus[i]);
                    break;
                }
            }
        }

        return selected;
    }

    private static void SaveSelectedMenus(bool allSelected, HashSet<string> selected)
    {
        if (allSelected || selected == null || selected.Count == 0)
            PlayerPrefs.SetString(SelectedMenusKey, SelectedMenusAllToken);
        else
            PlayerPrefs.SetString(SelectedMenusKey, string.Join(",", selected));
        BlockEditorProjectStorage.ScheduleAutoSave();
    }

    private static string[] GetWizardActiveMenuNames()
    {
        string[] all = GetRegisteredMenuNames();
        if (all.Length == 0 || IsAllMenusSelected()) return all;
        HashSet<string> selected = LoadSelectedMenuSet(all);
        if (selected.Count == 0) return all;
        return all.Where(name => selected.Contains(name)).ToArray();
    }

    private static string FormatSelectedMenusLabel()
    {
        string[] all = GetRegisteredMenuNames();
        if (all.Length == 0) return "등록된 메뉴 없음";
        if (IsAllMenusSelected()) return "전체";

        HashSet<string> selected = LoadSelectedMenuSet(all);
        if (selected.Count == 0) return "전체";
        if (selected.Count <= 2) return string.Join(", ", selected);
        return $"{selected.Count}개 선택";
    }

    private void ShowRegisteredMenuPanel(TMP_Text valueText)
    {
        CloseWizardModals();

        string[] allMenus = GetRegisteredMenuNames();
        bool allSelected = IsAllMenusSelected();
        HashSet<string> selected = allSelected
            ? new HashSet<string>()
            : LoadSelectedMenuSet(allMenus);

        RectTransform overlay = CreatePanel(SelectionOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("RegisteredMenuPopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.20f, 0.12f), new Vector2(0.80f, 0.88f));

        TMP_Text title = CreateText("Title", popup, "등록 메뉴 선택", OverlayFontSize(22f),
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.97f));

        if (allMenus.Length == 0)
        {
            TMP_Text empty = CreateText("Empty", popup, "메뉴판에 메뉴를 추가해주세요!",
                OverlayFontSize(18f), new Color32(70, 76, 91, 255),
                TextAlignmentOptions.Center, FontStyles.Normal);
            SetRect(empty.rectTransform, new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.70f));
            Button closeEmpty = CreateButton("Close", popup, "확인",
                new Color32(20, 199, 120, 255), () => Destroy(overlay.gameObject),
                OverlayFontSize(18f));
            SetRect(closeEmpty.GetComponent<RectTransform>(),
                new Vector2(0.30f, 0.08f), new Vector2(0.70f, 0.20f));
            return;
        }

        Button allButton = null;
        Dictionary<string, Button> menuButtons = new Dictionary<string, Button>();

        void RefreshVisuals()
        {
            bool isAll = allSelected;
            allButton.GetComponentInChildren<TMP_Text>().text =
                (isAll ? "* " : string.Empty) + "전체";
            allButton.GetComponent<Image>().color = isAll
                ? new Color32(20, 199, 120, 255)
                : new Color32(69, 116, 154, 255);

            foreach (KeyValuePair<string, Button> pair in menuButtons)
            {
                bool on = !isAll && selected.Contains(pair.Key);
                pair.Value.GetComponentInChildren<TMP_Text>().text =
                    (on ? "* " : string.Empty) + pair.Key;
                pair.Value.GetComponent<Image>().color = on
                    ? new Color32(20, 199, 120, 255)
                    : new Color32(69, 116, 154, 255);
            }

            valueText.text = FormatSelectedMenusLabel() + "  ▼";
        }

        void Persist()
        {
            SaveSelectedMenus(allSelected, selected);
            RefreshVisuals();
        }

        allButton = CreateButton("AllMenus", popup, "전체",
            new Color32(69, 116, 154, 255), () =>
            {
                allSelected = true;
                selected.Clear();
                Persist();
            }, OverlayFontSize(17f));
        SetRect(allButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.76f), new Vector2(0.92f, 0.86f));

        float listTop = 0.74f;
        float listBottom = 0.22f;
        float rowH = (listTop - listBottom) / Mathf.Max(1, allMenus.Length);
        for (int i = 0; i < allMenus.Length; i++)
        {
            string menuName = allMenus[i];
            float top = listTop - i * rowH;
            float bottom = top - rowH;
            Button option = CreateButton($"Menu_{i}", popup, menuName,
                new Color32(69, 116, 154, 255), () =>
                {
                    if (allSelected)
                    {
                        allSelected = false;
                        selected.Clear();
                        selected.Add(menuName);
                    }
                    else if (selected.Contains(menuName))
                    {
                        if (selected.Count <= 1) return;
                        selected.Remove(menuName);
                    }
                    else
                    {
                        selected.Add(menuName);
                    }

                    Persist();
                }, OverlayFontSize(16f));
            SetRect(option.GetComponent<RectTransform>(),
                new Vector2(0.08f, bottom + 0.01f), new Vector2(0.92f, top - 0.01f));
            menuButtons[menuName] = option;
        }

        Button close = CreateButton("Close", popup, "확인",
            new Color32(20, 199, 120, 255), () => Destroy(overlay.gameObject),
            OverlayFontSize(18f));
        SetRect(close.GetComponent<RectTransform>(),
            new Vector2(0.30f, 0.08f), new Vector2(0.70f, 0.18f));

        RefreshVisuals();
    }

    private void ShowMenuCookTimePanel(TMP_Text valueText)
    {
        CloseWizardModals();

        string[] menuNames = GetWizardActiveMenuNames();

        RectTransform overlay = CreatePanel(MenuCookTimeOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("MenuCookTimePopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.16f, 0.12f), new Vector2(0.84f, 0.88f));

        TMP_Text title = CreateText("Title", popup, "메뉴별 조리시간", OverlayFontSize(22f),
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.97f));

        if (menuNames.Length == 0)
        {
            TMP_Text empty = CreateText("Empty", popup, "메뉴판에 메뉴를 추가해주세요!",
                OverlayFontSize(18f), new Color32(70, 76, 91, 255),
                TextAlignmentOptions.Center, FontStyles.Normal);
            SetRect(empty.rectTransform, new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.70f));

            Button closeEmpty = CreateButton("Close", popup, "확인",
                new Color32(20, 199, 120, 255), () => Destroy(overlay.gameObject),
                OverlayFontSize(18f));
            SetRect(closeEmpty.GetComponent<RectTransform>(),
                new Vector2(0.30f, 0.08f), new Vector2(0.70f, 0.20f));
            return;
        }

        Dictionary<string, int> savedMinutes = LoadMenuCookMinutes();
        bool compress = PlayerPrefs.GetInt(CookTimeCompressKey, 1) == 1;
        List<TMP_InputField> inputs = new List<TMP_InputField>();
        List<string> orderedNames = new List<string>();

        TMP_Text unitHint = CreateText("UnitHint", popup,
            $"조리시간 (분, {MinCookMinutes}~{MaxCookMinutes})",
            OverlayFontSize(14f), new Color32(70, 76, 91, 255),
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(unitHint.rectTransform, new Vector2(0.08f, 0.80f), new Vector2(0.92f, 0.87f));

        float listTop = 0.78f;
        float listBottom = 0.28f;
        float rowH = (listTop - listBottom) / Mathf.Max(1, menuNames.Length);
        for (int i = 0; i < menuNames.Length; i++)
        {
            string menuName = menuNames[i];
            orderedNames.Add(menuName);
            int minutes = savedMinutes.TryGetValue(menuName, out int saved)
                ? Mathf.Clamp(saved, MinCookMinutes, MaxCookMinutes)
                : DefaultCookMinutes;

            float top = listTop - i * rowH;
            float bottom = top - rowH;
            float mid = (top + bottom) * 0.5f;

            TMP_Text nameText = CreateText($"Menu_{i}", popup, menuName,
                OverlayFontSize(16f), new Color32(14, 42, 83, 255),
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            SetRect(nameText.rectTransform,
                new Vector2(0.08f, bottom + 0.01f), new Vector2(0.55f, top - 0.01f));

            RectTransform inputBox = CreatePanel($"Input_{i}", popup,
                new Color32(255, 255, 255, 255));
            SetRect(inputBox,
                new Vector2(0.58f, mid - 0.028f), new Vector2(0.72f, mid + 0.028f));
            TMP_Text inputLabel = CreateText("Text", inputBox, minutes.ToString(),
                OverlayFontSize(16f), new Color32(40, 40, 45, 255),
                TextAlignmentOptions.Center, FontStyles.Normal);
            TMP_InputField input = ConfigureWizardNumericInput(
                inputBox,
                inputLabel as TextMeshProUGUI,
                minutes.ToString(),
                TMP_InputField.ContentType.IntegerNumber);
            inputs.Add(input);

            TMP_Text unitText = CreateText($"Unit_{i}", popup, "분",
                OverlayFontSize(14f), new Color32(70, 76, 91, 255),
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            SetRect(unitText.rectTransform,
                new Vector2(0.74f, mid - 0.028f), new Vector2(0.88f, mid + 0.028f));
        }

        Button compressButton = null;
        void RefreshCompressVisual()
        {
            compressButton.GetComponentInChildren<TMP_Text>().text =
                compress ? "* 시간압축 (1분=1초)" : "시간압축 (1분=1초)";
            compressButton.GetComponent<Image>().color = compress
                ? new Color32(20, 199, 120, 255)
                : new Color32(112, 146, 176, 255);
        }

        compressButton = CreateButton("Compress", popup, "시간압축 (1분=1초)",
            new Color32(112, 146, 176, 255), () =>
            {
                compress = !compress;
                RefreshCompressVisual();
            }, OverlayFontSize(16f));
        SetRect(compressButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.16f), new Vector2(0.92f, 0.26f));
        RefreshCompressVisual();

        Button cancel = CreateButton("Cancel", popup, "취소",
            new Color32(126, 135, 151, 255), () => Destroy(overlay.gameObject),
            OverlayFontSize(17f));
        SetRect(cancel.GetComponent<RectTransform>(),
            new Vector2(0.12f, 0.04f), new Vector2(0.43f, 0.14f));

        Button confirm = CreateButton("Confirm", popup, "적용",
            new Color32(20, 199, 120, 255), () =>
            {
                MenuCookTimeCatalog catalog = new MenuCookTimeCatalog();
                Dictionary<string, int> existing = LoadMenuCookMinutes();
                foreach (KeyValuePair<string, int> pair in existing)
                    catalog.items.Add(new MenuCookTimeEntry
                    {
                        name = pair.Key,
                        minutes = pair.Value
                    });

                for (int i = 0; i < orderedNames.Count; i++)
                {
                    int minutes = Mathf.Clamp(
                        ParseNumber(inputs[i].text, DefaultCookMinutes),
                        MinCookMinutes, MaxCookMinutes);
                    MenuCookTimeEntry found = catalog.items.Find(
                        entry => entry != null && entry.name == orderedNames[i]);
                    if (found != null) found.minutes = minutes;
                    else
                        catalog.items.Add(new MenuCookTimeEntry
                        {
                            name = orderedNames[i],
                            minutes = minutes
                        });
                }

                PlayerPrefs.SetString(MenuCookTimesJsonKey, JsonUtility.ToJson(catalog));
                PlayerPrefs.SetInt(CookTimeCompressKey, compress ? 1 : 0);
                PlayerPrefs.DeleteKey("WizardMenuCookTime");
                BlockEditorProjectStorage.ScheduleAutoSave();
                valueText.text = "조리시간 설정  ▼";
                Destroy(overlay.gameObject);
            }, OverlayFontSize(17f));
        SetRect(confirm.GetComponent<RectTransform>(),
            new Vector2(0.57f, 0.04f), new Vector2(0.88f, 0.14f));
    }

    private void ShowMenuEatTimePanel(TMP_Text valueText)
    {
        CloseWizardModals();

        string[] menuNames = GetWizardActiveMenuNames();

        RectTransform overlay = CreatePanel(MenuEatTimeOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("MenuEatTimePopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.16f, 0.12f), new Vector2(0.84f, 0.88f));

        TMP_Text title = CreateText("Title", popup, "메뉴별 식사시간", OverlayFontSize(22f),
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.97f));

        if (menuNames.Length == 0)
        {
            TMP_Text empty = CreateText("Empty", popup, "메뉴판에 메뉴를 추가해주세요!",
                OverlayFontSize(18f), new Color32(70, 76, 91, 255),
                TextAlignmentOptions.Center, FontStyles.Normal);
            SetRect(empty.rectTransform, new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.70f));

            Button closeEmpty = CreateButton("Close", popup, "확인",
                new Color32(20, 199, 120, 255), () => Destroy(overlay.gameObject),
                OverlayFontSize(18f));
            SetRect(closeEmpty.GetComponent<RectTransform>(),
                new Vector2(0.30f, 0.08f), new Vector2(0.70f, 0.20f));
            return;
        }

        Dictionary<string, int> savedSeconds = LoadMenuEatSeconds();
        bool compress = PlayerPrefs.GetInt(EatTimeCompressKey, 1) == 1;
        List<TMP_InputField> inputs = new List<TMP_InputField>();
        List<string> orderedNames = new List<string>();

        TMP_Text unitHint = CreateText("UnitHint", popup,
            $"식사시간 (분, {MinEatSeconds}~{MaxEatSeconds})",
            OverlayFontSize(14f), new Color32(70, 76, 91, 255),
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(unitHint.rectTransform, new Vector2(0.08f, 0.80f), new Vector2(0.92f, 0.87f));

        float listTop = 0.78f;
        float listBottom = 0.28f;
        float rowH = (listTop - listBottom) / Mathf.Max(1, menuNames.Length);
        for (int i = 0; i < menuNames.Length; i++)
        {
            string menuName = menuNames[i];
            orderedNames.Add(menuName);
            int seconds = savedSeconds.TryGetValue(menuName, out int saved)
                ? Mathf.Clamp(saved, MinEatSeconds, MaxEatSeconds)
                : DefaultEatSeconds;

            float top = listTop - i * rowH;
            float bottom = top - rowH;
            float mid = (top + bottom) * 0.5f;

            TMP_Text nameText = CreateText($"Menu_{i}", popup, menuName,
                OverlayFontSize(16f), new Color32(14, 42, 83, 255),
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            SetRect(nameText.rectTransform,
                new Vector2(0.08f, bottom + 0.01f), new Vector2(0.55f, top - 0.01f));

            RectTransform inputBox = CreatePanel($"Input_{i}", popup,
                new Color32(255, 255, 255, 255));
            SetRect(inputBox,
                new Vector2(0.58f, mid - 0.028f), new Vector2(0.72f, mid + 0.028f));
            TMP_Text inputLabel = CreateText("Text", inputBox, seconds.ToString(),
                OverlayFontSize(16f), new Color32(40, 40, 45, 255),
                TextAlignmentOptions.Center, FontStyles.Normal);
            TMP_InputField input = ConfigureWizardNumericInput(
                inputBox,
                inputLabel as TextMeshProUGUI,
                seconds.ToString(),
                TMP_InputField.ContentType.IntegerNumber);
            inputs.Add(input);

            TMP_Text unitText = CreateText($"Unit_{i}", popup, "분",
                OverlayFontSize(14f), new Color32(70, 76, 91, 255),
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            SetRect(unitText.rectTransform,
                new Vector2(0.74f, mid - 0.028f), new Vector2(0.88f, mid + 0.028f));
        }

        Button compressButton = null;
        void RefreshCompressVisual()
        {
            compressButton.GetComponentInChildren<TMP_Text>().text =
                compress ? "* 시간압축 (1분=1초)" : "시간압축 (1분=1초)";
            compressButton.GetComponent<Image>().color = compress
                ? new Color32(20, 199, 120, 255)
                : new Color32(112, 146, 176, 255);
        }

        compressButton = CreateButton("Compress", popup, "시간압축 (1분=1초)",
            new Color32(112, 146, 176, 255), () =>
            {
                compress = !compress;
                RefreshCompressVisual();
            }, OverlayFontSize(16f));
        SetRect(compressButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.16f), new Vector2(0.92f, 0.26f));
        RefreshCompressVisual();

        Button cancel = CreateButton("Cancel", popup, "취소",
            new Color32(126, 135, 151, 255), () => Destroy(overlay.gameObject),
            OverlayFontSize(17f));
        SetRect(cancel.GetComponent<RectTransform>(),
            new Vector2(0.12f, 0.04f), new Vector2(0.43f, 0.14f));

        Button confirm = CreateButton("Confirm", popup, "적용",
            new Color32(20, 199, 120, 255), () =>
            {
                MenuEatTimeCatalog catalog = new MenuEatTimeCatalog();
                Dictionary<string, int> existing = LoadMenuEatSeconds();
                foreach (KeyValuePair<string, int> pair in existing)
                    catalog.items.Add(new MenuEatTimeEntry
                    {
                        name = pair.Key,
                        seconds = pair.Value
                    });

                for (int i = 0; i < orderedNames.Count; i++)
                {
                    int seconds = Mathf.Clamp(
                        ParseNumber(inputs[i].text, DefaultEatSeconds),
                        MinEatSeconds, MaxEatSeconds);
                    MenuEatTimeEntry found = catalog.items.Find(
                        entry => entry != null && entry.name == orderedNames[i]);
                    if (found != null) found.seconds = seconds;
                    else
                        catalog.items.Add(new MenuEatTimeEntry
                        {
                            name = orderedNames[i],
                            seconds = seconds
                        });
                }

                PlayerPrefs.SetString(MenuEatTimesJsonKey, JsonUtility.ToJson(catalog));
                PlayerPrefs.SetInt(EatTimeCompressKey, compress ? 1 : 0);
                BlockEditorProjectStorage.ScheduleAutoSave();
                valueText.text = "식사시간 설정  ▼";
                Destroy(overlay.gameObject);
            }, OverlayFontSize(17f));
        SetRect(confirm.GetComponent<RectTransform>(),
            new Vector2(0.57f, 0.04f), new Vector2(0.88f, 0.14f));
    }

    private static Dictionary<string, int> LoadMenuCookMinutes()
    {
        Dictionary<string, int> result = new Dictionary<string, int>();
        string json = PlayerPrefs.GetString(MenuCookTimesJsonKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json)) return result;
        MenuCookTimeCatalog catalog = JsonUtility.FromJson<MenuCookTimeCatalog>(json);
        if (catalog?.items == null) return result;
        foreach (MenuCookTimeEntry entry in catalog.items)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.name)) continue;
            result[entry.name.Trim()] = Mathf.Clamp(entry.minutes, MinCookMinutes, MaxCookMinutes);
        }
        return result;
    }

    private static Dictionary<string, int> LoadMenuEatSeconds()
    {
        Dictionary<string, int> result = new Dictionary<string, int>();
        string json = PlayerPrefs.GetString(MenuEatTimesJsonKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json)) return result;
        MenuEatTimeCatalog catalog = JsonUtility.FromJson<MenuEatTimeCatalog>(json);
        if (catalog?.items == null) return result;
        foreach (MenuEatTimeEntry entry in catalog.items)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.name)) continue;
            result[entry.name.Trim()] = Mathf.Clamp(entry.seconds, MinEatSeconds, MaxEatSeconds);
        }
        return result;
    }

    private static int ParseNumber(string value, int fallback)
    {
        string digits = new string(value.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out int result) ? result : fallback;
    }

    private void ShowBaseGuestSourcePanel(TMP_Text valueText)
    {
        string mode = GetGuestSourceMode();
        HashSet<string> corrections = LoadGuestCorrectionFlags();

        EnsureParentCanvasUsable();
        CloseWizardModals();
        RectTransform overlay = CreatePanel(SelectionOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("BaseGuestSourcePopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.18f, 0.10f), new Vector2(0.82f, 0.90f));

        TMP_Text title = CreateText("Title", popup, "기본 손님수 설정", OverlayFontSize(22f),
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.90f), new Vector2(0.95f, 0.98f));

        TMP_Text modeHint = CreateText("ModeHint", popup, "모드 (하나만 선택)",
            OverlayFontSize(15f), new Color32(70, 76, 91, 255),
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(modeHint.rectTransform, new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.89f));

        TMP_Text baseModeText = null;
        TMP_Text coreModeText = null;
        TMP_Text manualModeText = null;
        TMP_Text diningOutText = null;
        TMP_Text heatwaveText = null;
        Image baseModeImage = null;
        Image coreModeImage = null;
        Image manualModeImage = null;
        Image diningOutImage = null;
        Image heatwaveImage = null;
        TMP_Text[] dayTexts = new TMP_Text[PopulationGuestCorrections.DayOfWeekFlags.Length];
        Image[] dayImages = new Image[PopulationGuestCorrections.DayOfWeekFlags.Length];
        TMP_Text[] weatherTexts = new TMP_Text[PopulationGuestCorrections.WeatherBaseFlags.Length];
        Image[] weatherImages = new Image[PopulationGuestCorrections.WeatherBaseFlags.Length];

        void RefreshVisuals()
        {
            bool isBase = mode == PopulationGuestCalculator.SourceModeBase;
            bool isCore = mode == PopulationGuestCalculator.SourceModeCore;
            bool isManual = mode == PopulationGuestCalculator.SourceModeManual;
            bool diningOut = corrections.Contains(PopulationGuestCorrections.DiningOutFlag);
            bool heatwave = corrections.Contains(PopulationGuestCorrections.WeatherHeatwaveFlag);

            baseModeText.text = (isBase ? "* " : string.Empty) + "기본";
            baseModeImage.color = isBase
                ? new Color32(20, 199, 120, 255)
                : new Color32(69, 116, 154, 255);

            coreModeText.text = (isCore ? "* " : string.Empty) + "핵심고객층";
            coreModeImage.color = isCore
                ? new Color32(20, 199, 120, 255)
                : new Color32(69, 116, 154, 255);

            manualModeText.text = (isManual ? "* " : string.Empty) + "직접선택";
            manualModeImage.color = isManual
                ? new Color32(20, 199, 120, 255)
                : new Color32(69, 116, 154, 255);

            for (int i = 0; i < PopulationGuestCorrections.DayOfWeekFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.DayOfWeekFlags[i];
                bool selected = corrections.Contains(flag);
                string label = PopulationGuestCorrections.GetDayOfWeekLabel(flag);
                dayTexts[i].text = (selected ? "* " : string.Empty) + label;
                dayImages[i].color = selected
                    ? new Color32(20, 199, 120, 255)
                    : new Color32(112, 146, 176, 255);
            }

            for (int i = 0; i < PopulationGuestCorrections.WeatherBaseFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.WeatherBaseFlags[i];
                bool selected = corrections.Contains(flag);
                string label = PopulationGuestCorrections.GetWeatherLabel(flag);
                weatherTexts[i].text = (selected ? "* " : string.Empty) + label;
                weatherImages[i].color = selected
                    ? new Color32(20, 199, 120, 255)
                    : new Color32(112, 146, 176, 255);
            }

            heatwaveText.text = (heatwave ? "* " : string.Empty) + "폭염";
            heatwaveImage.color = heatwave
                ? new Color32(20, 199, 120, 255)
                : new Color32(112, 146, 176, 255);

            diningOutText.text = (diningOut ? "* " : string.Empty) + "외식률";
            diningOutImage.color = diningOut
                ? new Color32(20, 199, 120, 255)
                : new Color32(112, 146, 176, 255);

            UpdatePopulationCalculation();
            valueText.text = FormatBaseGuestValueLabel() + "  ▼";
        }

        void Persist()
        {
            PlayerPrefs.SetString(GuestSourceModeKey, mode);
            SaveGuestCorrectionFlags(corrections);
            BlockEditorProjectStorage.ScheduleAutoSave();
            RefreshVisuals();
        }

        void ToggleExclusiveFlag(string flag, string[] groupFlags)
        {
            bool wasSelected = corrections.Contains(flag);
            for (int i = 0; i < groupFlags.Length; i++)
                corrections.Remove(groupFlags[i]);
            if (!wasSelected)
                corrections.Add(flag);
            Persist();
        }

        void ToggleWeatherBaseFlag(string flag)
        {
            bool wasSelected = corrections.Contains(flag);
            for (int i = 0; i < PopulationGuestCorrections.WeatherBaseFlags.Length; i++)
                corrections.Remove(PopulationGuestCorrections.WeatherBaseFlags[i]);
            if (!wasSelected)
            {
                corrections.Add(flag);
                if (flag == PopulationGuestCorrections.WeatherHeavySnowFlag)
                    corrections.Remove(PopulationGuestCorrections.WeatherHeatwaveFlag);
            }
            Persist();
        }

        void ToggleHeatwaveFlag()
        {
            if (corrections.Contains(PopulationGuestCorrections.WeatherHeatwaveFlag))
            {
                corrections.Remove(PopulationGuestCorrections.WeatherHeatwaveFlag);
            }
            else
            {
                corrections.Remove(PopulationGuestCorrections.WeatherHeavySnowFlag);
                corrections.Add(PopulationGuestCorrections.WeatherHeatwaveFlag);
            }
            Persist();
        }

        Button baseModeButton = CreateButton("Mode_Base", popup, "기본",
            new Color32(69, 116, 154, 255), () =>
            {
                mode = PopulationGuestCalculator.SourceModeBase;
                Persist();
            }, OverlayFontSize(17f));
        SetRect(baseModeButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.74f), new Vector2(0.36f, 0.83f));
        baseModeText = baseModeButton.GetComponentInChildren<TMP_Text>();
        baseModeImage = baseModeButton.GetComponent<Image>();

        Button coreModeButton = CreateButton("Mode_Core", popup, "핵심고객층",
            new Color32(69, 116, 154, 255), () =>
            {
                mode = PopulationGuestCalculator.SourceModeCore;
                Persist();
            }, OverlayFontSize(16f));
        SetRect(coreModeButton.GetComponent<RectTransform>(),
            new Vector2(0.38f, 0.74f), new Vector2(0.66f, 0.83f));
        coreModeText = coreModeButton.GetComponentInChildren<TMP_Text>();
        coreModeImage = coreModeButton.GetComponent<Image>();

        Button manualModeButton = CreateButton("Mode_Manual", popup, "직접선택",
            new Color32(69, 116, 154, 255), () =>
            {
                mode = PopulationGuestCalculator.SourceModeManual;
                PlayerPrefs.SetString(GuestSourceModeKey, mode);
                SaveGuestCorrectionFlags(corrections);
                BlockEditorProjectStorage.ScheduleAutoSave();
                Destroy(overlay.gameObject);
                ShowDirectGuestCountInput(valueText);
            }, OverlayFontSize(17f));
        SetRect(manualModeButton.GetComponent<RectTransform>(),
            new Vector2(0.68f, 0.74f), new Vector2(0.92f, 0.83f));
        manualModeText = manualModeButton.GetComponentInChildren<TMP_Text>();
        manualModeImage = manualModeButton.GetComponent<Image>();

        TMP_Text coreHint = CreateText("CoreHint", popup,
            "핵심고객층: 20~60대 기본, 전국 대비 3%p 이상인 0·10·70대 이상을 포함합니다",
            OverlayFontSize(13f), new Color32(70, 76, 91, 255),
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(coreHint.rectTransform,
            new Vector2(0.08f, 0.68f), new Vector2(0.92f, 0.73f));

        TMP_Text dayHint = CreateText("DayHint", popup, "요일 (하나만)",
            OverlayFontSize(14f), new Color32(70, 76, 91, 255),
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(dayHint.rectTransform,
            new Vector2(0.08f, 0.62f), new Vector2(0.92f, 0.67f));

        string[] dayFlags = PopulationGuestCorrections.DayOfWeekFlags;
        Vector2[] dayRects =
        {
            new Vector2(0.08f, 0.52f), new Vector2(0.48f, 0.61f),
            new Vector2(0.52f, 0.52f), new Vector2(0.92f, 0.61f)
        };
        for (int i = 0; i < dayFlags.Length; i++)
        {
            string flag = dayFlags[i];
            string label = PopulationGuestCorrections.GetDayOfWeekLabel(flag);
            Button dayButton = CreateButton("Day_" + flag, popup, label,
                new Color32(112, 146, 176, 255),
                () => ToggleExclusiveFlag(flag, PopulationGuestCorrections.DayOfWeekFlags),
                OverlayFontSize(16f));
            SetRect(dayButton.GetComponent<RectTransform>(),
                dayRects[i * 2], dayRects[i * 2 + 1]);
            dayTexts[i] = dayButton.GetComponentInChildren<TMP_Text>();
            dayImages[i] = dayButton.GetComponent<Image>();
        }

        TMP_Text weatherHint = CreateText("WeatherHint", popup,
            "날씨 (하나만 · 폭염은 폭설 제외 병행)",
            OverlayFontSize(13f), new Color32(70, 76, 91, 255),
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(weatherHint.rectTransform,
            new Vector2(0.08f, 0.46f), new Vector2(0.92f, 0.51f));

        RectTransform weatherViewport = CreatePanel("WeatherScroll", popup,
            new Color32(210, 216, 226, 255));
        SetRect(weatherViewport, new Vector2(0.08f, 0.28f), new Vector2(0.92f, 0.45f));
        weatherViewport.gameObject.AddComponent<RectMask2D>();

        string[] weatherFlags = PopulationGuestCorrections.WeatherBaseFlags;
        const float weatherRowGap = 0.04f;
        float weatherRowHeight = (1f - weatherRowGap * (weatherFlags.Length + 1))
            / weatherFlags.Length;
        float weatherContentHeight = Mathf.Max(280f, weatherFlags.Length * 64f);

        RectTransform weatherContent = CreateRect("Content", weatherViewport);
        weatherContent.anchorMin = new Vector2(0f, 1f);
        weatherContent.anchorMax = new Vector2(1f, 1f);
        weatherContent.pivot = new Vector2(0.5f, 1f);
        weatherContent.sizeDelta = new Vector2(0f, weatherContentHeight);
        weatherContent.anchoredPosition = Vector2.zero;

        // alpha 0 Image는 레이캐스트가 안 잡히는 경우가 있어 아주 약한 알파 사용
        Image weatherHitArea = weatherContent.gameObject.AddComponent<Image>();
        weatherHitArea.color = new Color(1f, 1f, 1f, 0.01f);
        weatherHitArea.raycastTarget = true;

        ScrollRect weatherScroll = weatherViewport.gameObject.AddComponent<ScrollRect>();
        weatherScroll.content = weatherContent;
        weatherScroll.viewport = weatherViewport;
        weatherScroll.horizontal = false;
        weatherScroll.vertical = true;
        weatherScroll.movementType = ScrollRect.MovementType.Clamped;
        weatherScroll.scrollSensitivity = 40f;

        weatherScroll.verticalScrollbar =
            CreateThinVerticalScrollbar("Scrollbar", weatherViewport, weatherScroll);
        weatherScroll.verticalScrollbarVisibility =
            ScrollRect.ScrollbarVisibility.Permanent;

        AttachScrollWheelForwarder(weatherContent.gameObject, weatherScroll);
        AttachScrollWheelForwarder(weatherViewport.gameObject, weatherScroll);

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(weatherViewport);
        LayoutRebuilder.ForceRebuildLayoutImmediate(weatherContent);

        for (int i = 0; i < weatherFlags.Length; i++)
        {
            string flag = weatherFlags[i];
            string label = PopulationGuestCorrections.GetWeatherLabel(flag);
            float top = 1f - weatherRowGap - i * (weatherRowHeight + weatherRowGap);
            float bottom = top - weatherRowHeight;
            Button weatherButton = CreateButton("Weather_" + flag, weatherContent, label,
                new Color32(112, 146, 176, 255),
                () => ToggleWeatherBaseFlag(flag),
                OverlayFontSize(15f));
            SetRect(weatherButton.GetComponent<RectTransform>(),
                new Vector2(0.04f, bottom), new Vector2(0.90f, top));
            weatherTexts[i] = weatherButton.GetComponentInChildren<TMP_Text>();
            weatherImages[i] = weatherButton.GetComponent<Image>();
            AttachScrollWheelForwarder(weatherButton.gameObject, weatherScroll);
        }

        Button heatwaveButton = CreateButton("Weather_Heatwave", popup, "폭염",
            new Color32(112, 146, 176, 255), ToggleHeatwaveFlag, OverlayFontSize(16f));
        SetRect(heatwaveButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.19f), new Vector2(0.92f, 0.26f));
        heatwaveText = heatwaveButton.GetComponentInChildren<TMP_Text>();
        heatwaveImage = heatwaveButton.GetComponent<Image>();

        Button diningOutButton = CreateButton("Correction_DiningOut", popup, "외식률",
            new Color32(112, 146, 176, 255), () =>
            {
                if (!corrections.Add(PopulationGuestCorrections.DiningOutFlag))
                    corrections.Remove(PopulationGuestCorrections.DiningOutFlag);
                Persist();
            }, OverlayFontSize(16f));
        SetRect(diningOutButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.11f), new Vector2(0.92f, 0.18f));
        diningOutText = diningOutButton.GetComponentInChildren<TMP_Text>();
        diningOutImage = diningOutButton.GetComponent<Image>();

        Button close = CreateButton("Close", popup, "확인",
            new Color32(20, 199, 120, 255), () =>
            {
                Destroy(overlay.gameObject);
                if (currentStep == 0) RefreshCurrentStep();
            },
            OverlayFontSize(18f));
        SetRect(close.GetComponent<RectTransform>(),
            new Vector2(0.30f, 0.02f), new Vector2(0.70f, 0.09f));

        // mode hint was set earlier at high Y — keep title/modeHint as originally placed
        SetRect(modeHint.rectTransform, new Vector2(0.08f, 0.84f), new Vector2(0.92f, 0.89f));

        RefreshVisuals();
    }

    private void ShowDirectGuestCountInput(TMP_Text valueText)
    {
        int fallback = PlayerPrefs.GetInt(BaseGuestCountKey,
            PopulationGuestCalculator.MinimumGuests);
        int current = Mathf.Clamp(
            PlayerPrefs.GetInt(ManualGuestCountKey, fallback),
            PopulationGuestCalculator.MinimumGuests,
            PopulationGuestCalculator.MaxGuestsUpperBound);

        RectTransform overlay = CreatePanel(GuestCountInputOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.75f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("GuestCountInputPopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.24f, 0.28f), new Vector2(0.76f, 0.72f));

        TMP_Text title = CreateText("Title", popup,
            $"손님수 직접 입력 ({PopulationGuestCalculator.MinimumGuests}~{PopulationGuestCalculator.MaxGuestsUpperBound}명)",
            OverlayFontSize(20f), new Color32(14, 42, 83, 255),
            TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.06f, 0.72f), new Vector2(0.94f, 0.92f));

        RectTransform inputBox = CreatePanel("Input", popup,
            new Color32(255, 255, 255, 255));
        SetRect(inputBox, new Vector2(0.18f, 0.42f), new Vector2(0.82f, 0.66f));
        TMP_Text inputText = CreateText("Text", inputBox, current.ToString(),
            OverlayFontSize(22f), new Color32(40, 40, 45, 255),
            TextAlignmentOptions.Center, FontStyles.Normal);
        TMP_InputField input = ConfigureWizardNumericInput(
            inputBox,
            inputText as TextMeshProUGUI,
            current.ToString(),
            TMP_InputField.ContentType.IntegerNumber);

        Button cancel = CreateButton("Cancel", popup, "취소",
            new Color32(126, 135, 151, 255), () =>
            {
                Destroy(overlay.gameObject);
                ShowBaseGuestSourcePanel(valueText);
            }, OverlayFontSize(18f));
        SetRect(cancel.GetComponent<RectTransform>(),
            new Vector2(0.12f, 0.10f), new Vector2(0.43f, 0.30f));

        Button confirm = CreateButton("Confirm", popup, "적용",
            new Color32(20, 199, 120, 255), () =>
            {
                int guests = Mathf.Clamp(
                    ParseNumber(input.text, current),
                    PopulationGuestCalculator.MinimumGuests,
                    PopulationGuestCalculator.MaxGuestsUpperBound);
                PlayerPrefs.SetString(GuestSourceModeKey,
                    PopulationGuestCalculator.SourceModeManual);
                PlayerPrefs.SetInt(ManualGuestCountKey, guests);
                BlockEditorProjectStorage.ScheduleAutoSave();
                UpdatePopulationCalculation();
                valueText.text = FormatBaseGuestValueLabel() + "  ▼";
                Destroy(overlay.gameObject);
                if (currentStep == 0) RefreshCurrentStep();
            }, OverlayFontSize(18f));
        SetRect(confirm.GetComponent<RectTransform>(),
            new Vector2(0.57f, 0.10f), new Vector2(0.88f, 0.30f));
    }

    private static string GetGuestSourceMode()
    {
        string mode = PlayerPrefs.GetString(GuestSourceModeKey,
            PopulationGuestCalculator.SourceModeBase);
        if (mode != PopulationGuestCalculator.SourceModeBase &&
            mode != PopulationGuestCalculator.SourceModeCore &&
            mode != PopulationGuestCalculator.SourceModeManual)
            return PopulationGuestCalculator.SourceModeBase;
        return mode;
    }

    private static string FormatTimeSlotLabel()
    {
        EnsureDefaultTimeSlotFlag();
        HashSet<string> flags = LoadGuestCorrectionFlags();
        if (flags.Contains(PopulationGuestCorrections.TimeAllFlag))
            return "종일";

        List<string> labels = new List<string>();
        for (int i = 0; i < PopulationGuestCorrections.TimePartialFlags.Length; i++)
        {
            string flag = PopulationGuestCorrections.TimePartialFlags[i];
            if (!flags.Contains(flag)) continue;
            labels.Add(PopulationGuestCorrections.GetTimeSlotLabel(flag));
        }

        if (labels.Count == 0) return "종일";
        if (labels.Count <= 2) return string.Join(", ", labels);
        return $"{labels.Count}개 선택";
    }

    private void ShowTimeSlotPanel(TMP_Text valueText)
    {
        EnsureDefaultTimeSlotFlag();
        HashSet<string> flags = LoadGuestCorrectionFlags();

        CloseWizardModals();
        RectTransform overlay = CreatePanel(SelectionOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("TimeSlotPopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.22f, 0.18f), new Vector2(0.78f, 0.82f));

        TMP_Text title = CreateText("Title", popup, "시간대 선택", OverlayFontSize(22f),
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.97f));

        TMP_Text hint = CreateText("Hint", popup,
            "종일은 단독 · 아침/점심/저녁/심야는 최대 3개",
            OverlayFontSize(14f), new Color32(70, 76, 91, 255),
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(hint.rectTransform, new Vector2(0.08f, 0.78f), new Vector2(0.92f, 0.86f));

        Button allDayButton = null;
        Dictionary<string, Button> partialButtons = new Dictionary<string, Button>();

        void PersistAndRefresh()
        {
            SaveGuestCorrectionFlags(flags);
            BlockEditorProjectStorage.ScheduleAutoSave();
            UpdatePopulationCalculation();
            valueText.text = FormatTimeSlotLabel() + "  ▼";

            bool isAll = flags.Contains(PopulationGuestCorrections.TimeAllFlag);
            allDayButton.GetComponentInChildren<TMP_Text>().text =
                (isAll ? "* " : string.Empty) + "종일";
            allDayButton.GetComponent<Image>().color = isAll
                ? new Color32(20, 199, 120, 255)
                : new Color32(69, 116, 154, 255);

            for (int i = 0; i < PopulationGuestCorrections.TimePartialFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.TimePartialFlags[i];
                bool on = !isAll && flags.Contains(flag);
                Button button = partialButtons[flag];
                button.GetComponentInChildren<TMP_Text>().text =
                    (on ? "* " : string.Empty) +
                    PopulationGuestCorrections.GetTimeSlotLabel(flag);
                button.GetComponent<Image>().color = on
                    ? new Color32(20, 199, 120, 255)
                    : new Color32(112, 146, 176, 255);
            }
        }

        void ClearTimeFlags()
        {
            for (int i = 0; i < PopulationGuestCorrections.TimeSlotFlags.Length; i++)
                flags.Remove(PopulationGuestCorrections.TimeSlotFlags[i]);
        }

        allDayButton = CreateButton("Time_All", popup, "종일",
            new Color32(69, 116, 154, 255), () =>
            {
                ClearTimeFlags();
                flags.Add(PopulationGuestCorrections.TimeAllFlag);
                PersistAndRefresh();
            }, OverlayFontSize(17f));
        SetRect(allDayButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.64f), new Vector2(0.92f, 0.76f));

        string[] partialFlags = PopulationGuestCorrections.TimePartialFlags;
        float listTop = 0.60f;
        float listBottom = 0.20f;
        float rowH = (listTop - listBottom) / Mathf.Max(1, partialFlags.Length);
        for (int i = 0; i < partialFlags.Length; i++)
        {
            string flag = partialFlags[i];
            string label = PopulationGuestCorrections.GetTimeSlotLabel(flag);
            float top = listTop - i * rowH;
            float bottom = top - rowH;
            Button option = CreateButton("Time_" + flag, popup, label,
                new Color32(112, 146, 176, 255), () =>
                {
                    const int maxPartialSlots = 3;
                    int CountPartial()
                    {
                        int count = 0;
                        for (int j = 0; j < partialFlags.Length; j++)
                            if (flags.Contains(partialFlags[j])) count++;
                        return count;
                    }

                    bool hadAll = flags.Contains(PopulationGuestCorrections.TimeAllFlag);
                    if (hadAll)
                    {
                        ClearTimeFlags();
                        flags.Add(flag);
                    }
                    else if (flags.Contains(flag))
                    {
                        if (CountPartial() <= 1) return;
                        flags.Remove(flag);
                    }
                    else
                    {
                        if (CountPartial() >= maxPartialSlots) return;
                        flags.Remove(PopulationGuestCorrections.TimeAllFlag);
                        flags.Add(flag);
                    }

                    PersistAndRefresh();
                }, OverlayFontSize(16f));
            SetRect(option.GetComponent<RectTransform>(),
                new Vector2(0.08f, bottom + 0.01f), new Vector2(0.92f, top - 0.01f));
            partialButtons[flag] = option;
        }

        Button close = CreateButton("Close", popup, "확인",
            new Color32(20, 199, 120, 255), () =>
            {
                Destroy(overlay.gameObject);
                if (currentStep == 0) RefreshCurrentStep();
            }, OverlayFontSize(18f));
        SetRect(close.GetComponent<RectTransform>(),
            new Vector2(0.30f, 0.05f), new Vector2(0.70f, 0.16f));

        PersistAndRefresh();
    }

    private static void EnsureDefaultTimeSlotFlag()
    {
        HashSet<string> flags = LoadGuestCorrectionFlags();
        bool hasTime = false;
        for (int i = 0; i < PopulationGuestCorrections.TimeSlotFlags.Length; i++)
        {
            if (!flags.Contains(PopulationGuestCorrections.TimeSlotFlags[i])) continue;
            hasTime = true;
            break;
        }

        if (hasTime) return;

        flags.Add(PopulationGuestCorrections.TimeAllFlag);
        SaveGuestCorrectionFlags(flags);
        BlockEditorProjectStorage.ScheduleAutoSave();
    }


    private static HashSet<string> LoadGuestCorrectionFlags()
    {
        HashSet<string> flags = new HashSet<string>();
        string raw = PlayerPrefs.GetString(GuestCorrectionFlagsKey, string.Empty);
        if (string.IsNullOrWhiteSpace(raw)) return flags;
        foreach (string part in raw.Split(','))
        {
            string flag = part.Trim();
            if (!string.IsNullOrEmpty(flag)) flags.Add(flag);
        }
        return flags;
    }

    private static void SaveGuestCorrectionFlags(HashSet<string> flags)
    {
        if (flags == null || flags.Count == 0)
        {
            PlayerPrefs.DeleteKey(GuestCorrectionFlagsKey);
            return;
        }

        PlayerPrefs.SetString(GuestCorrectionFlagsKey,
            string.Join(",", flags.OrderBy(value => value)));
    }

    private static string FormatBaseGuestValueLabel()
    {
        string mode = GetGuestSourceMode();
        if (mode == PopulationGuestCalculator.SourceModeManual)
        {
            int manual = Mathf.Clamp(
                PlayerPrefs.GetInt(ManualGuestCountKey,
                    PlayerPrefs.GetInt(BaseGuestCountKey,
                        PopulationGuestCalculator.MinimumGuests)),
                PopulationGuestCalculator.MinimumGuests,
                PopulationGuestCalculator.MaxGuestsUpperBound);
            return $"{manual:N0}명 (직접)";
        }

        int population = PlayerPrefs.GetInt(
            BlockEditorPopulationConnector.PopulationKey, 0);
        if (population <= 0)
        {
            return PlayerPrefs.GetString(
                BlockEditorPopulationConnector.PopulationStatusKey,
                "왼쪽에서 시·군·구를 선택해 주세요");
        }

        string suffix = mode == PopulationGuestCalculator.SourceModeCore
            ? " (핵심)"
            : string.Empty;
        return $"{PlayerPrefs.GetInt(BaseGuestCountKey, 0):N0}명{suffix}";
    }

    private static string FormatGuestSourceSummary()
    {
        string mode = GetGuestSourceMode();
        string modeLabel = mode == PopulationGuestCalculator.SourceModeManual
            ? "직접선택"
            : mode == PopulationGuestCalculator.SourceModeCore
                ? "핵심고객층"
                : "기본";
        HashSet<string> flags = LoadGuestCorrectionFlags();
        List<string> parts = new List<string> { modeLabel };
        if (flags.Contains(PopulationGuestCorrections.TimeAllFlag))
        {
            parts.Add("종일");
        }
        else
        {
            for (int i = 0; i < PopulationGuestCorrections.TimePartialFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.TimePartialFlags[i];
                if (!flags.Contains(flag)) continue;
                parts.Add(PopulationGuestCorrections.GetTimeSlotLabel(flag));
            }
        }
        for (int i = 0; i < PopulationGuestCorrections.DayOfWeekFlags.Length; i++)
        {
            string flag = PopulationGuestCorrections.DayOfWeekFlags[i];
            if (!flags.Contains(flag)) continue;
            parts.Add(PopulationGuestCorrections.GetDayOfWeekLabel(flag));
            break;
        }
        for (int i = 0; i < PopulationGuestCorrections.WeatherBaseFlags.Length; i++)
        {
            string flag = PopulationGuestCorrections.WeatherBaseFlags[i];
            if (!flags.Contains(flag)) continue;
            parts.Add(PopulationGuestCorrections.GetWeatherLabel(flag));
            break;
        }
        if (flags.Contains(PopulationGuestCorrections.WeatherHeatwaveFlag))
            parts.Add(PopulationGuestCorrections.GetWeatherLabel(
                PopulationGuestCorrections.WeatherHeatwaveFlag));
        if (flags.Contains(PopulationGuestCorrections.DiningOutFlag))
            parts.Add("외식률");
        return string.Join(" · ", parts);
    }

    private void ShowTeamSizePanel(string key, TMP_Text valueText)
    {
        HashSet<int> selected = new HashSet<int>();
        foreach (string part in PlayerPrefs.GetString(key, "3,4").Split(','))
            if (int.TryParse(part, out int size) && size >= 1 && size <= 6)
                selected.Add(size);
        if (selected.Count == 0) { selected.Add(3); selected.Add(4); }

        CloseWizardModals();
        RectTransform overlay = CreatePanel(SelectionOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("TeamSizePopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.25f, 0.18f), new Vector2(0.75f, 0.82f));
        TMP_Text title = CreateText("Title", popup, "팀 크기 복수 선택 (1~6명)",
            OverlayFontSize(22f),
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.96f));

        for (int i = 1; i <= 6; i++)
        {
            int size = i;
            Button option = CreateButton($"Team_{size}", popup,
                (selected.Contains(size) ? "* " : string.Empty) + size + "명",
                selected.Contains(size) ? new Color32(20, 199, 120, 255) :
                    new Color32(69, 116, 154, 255), null, OverlayFontSize(18f));
            TMP_Text optionText = option.GetComponentInChildren<TMP_Text>();
            Image optionImage = option.GetComponent<Image>();
            int column = (i - 1) % 3;
            int row = (i - 1) / 3;
            SetRect(option.GetComponent<RectTransform>(),
                new Vector2(0.08f + column * 0.30f, 0.53f - row * 0.25f),
                new Vector2(0.32f + column * 0.30f, 0.72f - row * 0.25f));
            option.onClick.AddListener(() =>
            {
                if (!selected.Add(size) && selected.Count > 1) selected.Remove(size);
                PlayerPrefs.SetString(key, string.Join(",", selected.OrderBy(v => v)));
                valueText.text = FormatTeamSizes(PlayerPrefs.GetString(key)) + "  ▼";
                BlockEditorProjectStorage.ScheduleAutoSave();
                bool isSelected = selected.Contains(size);
                optionText.text = (isSelected ? "* " : string.Empty) + size + "명";
                optionImage.color = isSelected
                    ? new Color32(20, 199, 120, 255)
                    : new Color32(69, 116, 154, 255);
            });
        }

        Button close = CreateButton("Close", popup, "확인",
            new Color32(20, 199, 120, 255), () => Destroy(overlay.gameObject),
            OverlayFontSize(18f));
        SetRect(close.GetComponent<RectTransform>(),
            new Vector2(0.30f, 0.08f), new Vector2(0.70f, 0.22f));
    }

    private static string FormatTeamSizes(string csv)
    {
        List<string> values = new List<string>();
        foreach (string part in csv.Split(','))
            if (int.TryParse(part, out int size)) values.Add(size + "명");
        return values.Count > 0 ? string.Join(", ", values) : "3명, 4명";
    }

    private void ShowSelectionPanel(string title, string[] options,
        int selectedIndex, Action<int> onSelected, string description = null)
    {
        CloseWizardModals();

        RectTransform overlay = CreatePanel(SelectionOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("SelectionPopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.20f, 0.12f), new Vector2(0.80f, 0.88f));

        RectTransform popupHeader = CreatePanel("Header", popup,
            new Color32(183, 144, 67, 255));
        SetRect(popupHeader, new Vector2(0f, 0.84f), Vector2.one);
        CreateText("Title", popupHeader, title + " 선택", OverlayFontSize(22f), Color.white,
            TextAlignmentOptions.Center, FontStyles.Normal);

        Button close = CreateButton("Close", popupHeader, "×",
            new Color32(231, 76, 105, 255), () => Destroy(overlay.gameObject),
            OverlayFontSize(18f));
        SetRect(close.GetComponent<RectTransform>(),
            new Vector2(0.90f, 0.18f), new Vector2(0.98f, 0.82f));

        bool hasDescription = !string.IsNullOrEmpty(description);
        if (hasDescription)
        {
            TMP_Text hint = CreateText("SelectionDescription", popup, description,
                OverlayFontSize(14f), new Color32(70, 76, 91, 255),
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            SetRect(hint.rectTransform, new Vector2(0.08f, 0.76f), new Vector2(0.92f, 0.83f));
        }

        RectTransform list = CreateRect("Options", popup);
        SetRect(list,
            new Vector2(0.08f, 0.07f),
            new Vector2(0.92f, hasDescription ? 0.75f : 0.80f));

        int count = Mathf.Max(1, options.Length);
        float rowHeight = 1f / count;
        for (int i = 0; i < options.Length; i++)
        {
            int optionIndex = i;
            bool selected = i == selectedIndex;
            Button optionButton = CreateButton(
                $"Option_{i}",
                list,
                (selected ? "*  " : string.Empty) + options[i],
                selected
                    ? new Color32(20, 199, 120, 255)
                    : new Color32(112, 146, 176, 255),
                () =>
                {
                    onSelected(optionIndex);
                    Destroy(overlay.gameObject);
                },
                OverlayFontSize(18f));

            float top = 1f - i * rowHeight;
            SetRect(optionButton.GetComponent<RectTransform>(),
                new Vector2(0f, top - rowHeight + 0.02f),
                new Vector2(1f, top - 0.02f));
        }
    }

    private void ShowNoticeOverlay(string message)
    {
        if (wizardRoot == null) return;

        CloseWizardModals();

        RectTransform overlay = CreatePanel(PopulationNoticeOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("NoticePopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.10f, 0.46f), new Vector2(0.90f, 0.54f));

        RectTransform popupHeader = CreatePanel("Header", popup,
            new Color32(183, 144, 67, 255));
        SetRect(popupHeader, new Vector2(0f, 0.50f), Vector2.one);

        CreateText("NoticeTitle", popupHeader, "알림", OverlayFontSize(16f), Color.white,
            TextAlignmentOptions.Center, FontStyles.Normal);

        Button close = CreateButton("Close", popupHeader, "×",
            new Color32(231, 76, 105, 255), () => Destroy(overlay.gameObject),
            OverlayFontSize(18f));
        SetRect(close.GetComponent<RectTransform>(),
            new Vector2(0.92f, 0.12f), new Vector2(0.985f, 0.88f));

        TMP_Text body = CreateText("NoticeMessage", popup, message, OverlayFontSize(17f),
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(body.rectTransform, new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.48f));
    }

    private void UpdatePopulationCalculation()
    {
        if (populationResultText == null) return;

        EnsureDefaultTimeSlotFlag();

        int databasePopulation = PlayerPrefs.GetInt(
            BlockEditorPopulationConnector.PopulationKey, 0);
        int totalPopulation = databasePopulation > 0 ? databasePopulation : 0;
        int corePopulation = Mathf.Max(0, PlayerPrefs.GetInt(
            PopulationGuestCalculator.CorePopulationKey, 0));
        string sourceMode = GetGuestSourceMode();
        int populationBasis = sourceMode == PopulationGuestCalculator.SourceModeCore
            ? corePopulation
            : totalPopulation;

        int interval = Mathf.Clamp(ReadWizardNumber(3, 8), 1, 30);
        int restaurantCount = PlayerPrefs.GetInt("RestaurantCount", 0);
        int maximumGuests = PopulationGuestCalculator.MaxGuestsUpperBound;
        PopulationGuestCorrections corrections = PopulationGuestCorrections.FromFlags(
            LoadGuestCorrectionFlags());
        PopulationGuestCalculation calculation = PopulationGuestCalculator.Calculate(
            populationBasis, restaurantCount, maximumGuests, corrections);
        int totalGuests = calculation.GuestCount;
        if (sourceMode == PopulationGuestCalculator.SourceModeManual)
        {
            int manualBase = Mathf.Clamp(
                PlayerPrefs.GetInt(ManualGuestCountKey,
                    Mathf.Max(calculation.BaseGuestCount,
                        PopulationGuestCalculator.MinimumGuests)),
                PopulationGuestCalculator.MinimumGuests,
                PopulationGuestCalculator.MaxGuestsUpperBound);
            float adjusted = manualBase;
            float[] multipliers = corrections.Multipliers;
            if (multipliers != null)
            {
                for (int i = 0; i < multipliers.Length; i++)
                    adjusted *= multipliers[i];
            }

            totalGuests = Mathf.Clamp(Mathf.RoundToInt(adjusted),
                PopulationGuestCalculator.MinimumGuests,
                PopulationGuestCalculator.MaxGuestsUpperBound);
            PlayerPrefs.SetInt(ManualGuestCountKey, manualBase);
        }

        string region = PlayerPrefs.GetString(
            BlockEditorPopulationConnector.PopulationRegionNameKey, string.Empty);
        if (databasePopulation <= 0 &&
            sourceMode != PopulationGuestCalculator.SourceModeManual)
        {
            populationResultText.text = PlayerPrefs.GetString(
                BlockEditorPopulationConnector.PopulationStatusKey,
                "왼쪽에서 지역을 선택하면 실제 인구수를 불러옵니다.");
        }
        else
        {
            string source = !string.IsNullOrEmpty(region) ? $"{region} · " : string.Empty;
            string correctionLabel = FormatGuestSourceSummary();
            if (sourceMode == PopulationGuestCalculator.SourceModeManual)
            {
                int manual = PlayerPrefs.GetInt(ManualGuestCountKey, totalGuests);
                populationResultText.text =
                    $"{source}직접 입력 손님 {manual:N0}명 · 적용 손님 {totalGuests:N0}명 ({correctionLabel})";
            }
            else if (sourceMode == PopulationGuestCalculator.SourceModeCore)
            {
                populationResultText.text =
                    $"{source}총인구 {totalPopulation:N0}명 · " +
                    $"핵심고객층({PopulationGuestCalculator.FormatCoreAgeDisplay()}) " +
                    $"{corePopulation:N0}명\n" +
                    $"가맹점 {restaurantCount:N0}개 · 기본 손님 {calculation.BaseGuestCount:N0}명 " +
                    $"-> 적용 손님 {totalGuests:N0}명 ({correctionLabel})";
            }
            else
            {
                populationResultText.text =
                    $"{source}총인구 {totalPopulation:N0}명 (전체 연령)\n" +
                    $"가맹점 {restaurantCount:N0}개 · 기본 손님 {calculation.BaseGuestCount:N0}명 " +
                    $"-> 적용 손님 {totalGuests:N0}명 ({correctionLabel})";
            }
        }

        PlayerPrefs.SetInt("WizardTotalPopulation", totalPopulation);
        PlayerPrefs.DeleteKey("WizardGuestPercent");
        PlayerPrefs.SetFloat("WizardSpawnInterval", interval);
        PlayerPrefs.SetInt("WizardTotalGuestCount", totalGuests);
        PlayerPrefs.SetInt(BaseGuestCountKey, calculation.BaseGuestCount);
        PlayerPrefs.SetString(GuestSourceModeKey, sourceMode);
        BlockEditorProjectStorage.ScheduleAutoSave();
    }

    private static int ReadWizardNumber(int row, int fallback)
    {
        string key = $"RestaurantWizard_S0_R{row}_Value";
        string value = PlayerPrefs.GetString(key, fallback.ToString());
        string digits = new string(value.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out int result) ? result : fallback;
    }

    private RectTransform CreatePanel(string name, Transform parent, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return rect;
    }

    private static TMP_InputField ConfigureWizardNumericInput(
        RectTransform inputBox,
        TextMeshProUGUI label,
        string initialValue,
        TMP_InputField.ContentType contentType)
    {
        if (inputBox.GetComponent<RectMask2D>() == null)
            inputBox.gameObject.AddComponent<RectMask2D>();

        TMP_InputField input = inputBox.gameObject.AddComponent<TMP_InputField>();
        input.enabled = false;
        input.textViewport = inputBox;
        input.textComponent = label;
        input.contentType = contentType;
        input.SetTextWithoutNotify(initialValue);
        input.caretBlinkRate = 0.85f;
        input.customCaretColor = true;
        input.caretColor = label != null ? label.color : new Color32(40, 40, 45, 255);
        input.caretWidth = 2;
        input.enabled = true;
        return input;
    }

    private RectTransform CreateRect(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.layer = gameObject.layer;
        obj.transform.SetParent(parent, false);
        return obj.GetComponent<RectTransform>();
    }

    private static void AttachScrollWheelForwarder(GameObject target, ScrollRect scroll)
    {
        if (target == null || scroll == null) return;

        ScrollRectWheelForwarder forwarder = target.GetComponent<ScrollRectWheelForwarder>();
        if (forwarder == null)
            forwarder = target.AddComponent<ScrollRectWheelForwarder>();
        forwarder.Target = scroll;
    }

    /// <summary>
    /// 스크롤이 가능하다는 것만 보여줄 정도의 얇은 세로 스크롤바를 뷰포트 오른쪽 안쪽에
    /// 붙입니다. 핸들 길이는 ScrollRect가 내용 비율에 맞춰 조절합니다.
    /// </summary>
    private Scrollbar CreateThinVerticalScrollbar(
        string name, RectTransform viewport, ScrollRect scroll)
    {
        const float barWidth = 6f;
        const float barInset = 3f;

        RectTransform barRect = CreatePanel(name, viewport,
            new Color32(188, 196, 210, 255));
        barRect.anchorMin = new Vector2(1f, 0f);
        barRect.anchorMax = new Vector2(1f, 1f);
        barRect.pivot = new Vector2(1f, 0.5f);
        barRect.sizeDelta = new Vector2(barWidth, -barInset * 2f);
        barRect.anchoredPosition = new Vector2(-barInset, 0f);

        RectTransform slidingArea = CreateRect("SlidingArea", barRect);
        Stretch(slidingArea, 0f, 0f, 0f, 0f);

        RectTransform handle = CreatePanel("Handle", slidingArea,
            new Color32(96, 118, 145, 255));
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = Vector2.one;
        handle.offsetMin = Vector2.zero;
        handle.offsetMax = Vector2.zero;

        Scrollbar scrollbar = barRect.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.transition = Selectable.Transition.None;
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handle.GetComponent<Image>();
        AttachScrollWheelForwarder(barRect.gameObject, scroll);
        AttachScrollWheelForwarder(handle.gameObject, scroll);
        return scrollbar;
    }

    private TMP_Text CreateText(string name, Transform parent, string value,
        float size, Color color, TextAlignmentOptions alignment, FontStyles style)
    {
        RectTransform rect = CreateRect(name, parent);
        Stretch(rect, 0f, 0f, 0f, 0f);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (uiFont != null) text.font = uiFont;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = style;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateSpriteSwapButton(
        string name, Transform parent, string label, Sprite normal, Sprite pressed)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = normal;
        image.color = Color.white;
        image.raycastTarget = true;
        image.type = Image.Type.Sliced;
        image.fillCenter = true;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        SpriteState spriteState = button.spriteState;
        spriteState.pressedSprite = pressed;
        button.spriteState = spriteState;

        CreateText("Text", rect, label, 20f, Color.white,
            TextAlignmentOptions.Center, FontStyles.Normal);
        return button;
    }

    private void EnsureButtonSprites()
    {
#if UNITY_EDITOR
        if (minusNormalSprite == null)
            minusNormalSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/CaptoneUI/Buttons/bar_square_gloss_large_square.png");
        if (minusPressedSprite == null)
            minusPressedSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/CaptoneUI/Buttons/bar_square_large_square.png");
        if (plusNormalSprite == null)
            plusNormalSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/CaptoneUI/Buttons/button_green_unpushed.png");
        if (plusPressedSprite == null)
            plusPressedSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/CaptoneUI/Buttons/button_green.png");
#endif
    }

    private Button CreateButton(string name, Transform parent, string label,
        Color color, UnityEngine.Events.UnityAction action, float fontSize = 18f)
    {
        RectTransform rect = CreatePanel(name, parent, color);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        ApplyBlockButtonStyle(rect.gameObject, color);
        if (action != null) button.onClick.AddListener(action);
        AudioManager.BindButtonClick(button);
        CreateText("Text", rect, label, fontSize, Color.white,
            TextAlignmentOptions.Center, FontStyles.Normal);
        return button;
    }

    private static Color GetStepColor(int step)
    {
        Color32[] colors =
        {
            new Color32(69, 116, 154, 255),
            new Color32(66, 128, 111, 255),
            new Color32(166, 128, 54, 255),
            new Color32(87, 91, 112, 255),
            new Color32(139, 82, 132, 255),
            new Color32(183, 90, 90, 255)
        };
        return colors[Mathf.Clamp(step, 0, colors.Length - 1)];
    }

    private static void ApplyBlockButtonStyle(GameObject target, Color color)
    {
        Image image = target.GetComponent<Image>();
        if (image != null) image.color = color;

        Color borderColor = new Color(
            color.r * 0.42f,
            color.g * 0.42f,
            color.b * 0.42f,
            1f);

        Outline outline = target.GetComponent<Outline>();
        if (outline == null) outline = target.AddComponent<Outline>();
        outline.effectColor = borderColor;
        outline.effectDistance = new Vector2(3f, -3f);
        outline.useGraphicAlpha = true;

        Shadow shadow = target.GetComponents<Shadow>()
            .FirstOrDefault(component => component.GetType() == typeof(Shadow));
        if (shadow == null) shadow = target.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.06f, 0.09f, 0.14f, 0.48f);
        shadow.effectDistance = new Vector2(0f, -5f);
        shadow.useGraphicAlpha = true;
    }

    private static void SetRect(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void EnsureParentCanvasUsable()
    {
        Canvas canvas = GetComponentInParent<Canvas>(true);
        if (canvas == null) return;

        Transform canvasTransform = canvas.transform;
        if (canvasTransform.localScale.sqrMagnitude < 0.01f)
            canvasTransform.localScale = Vector3.one;
    }

    private static void Stretch(RectTransform rect, float left, float right,
        float bottom, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            GameObject child = parent.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
    }

    /// <summary>
    /// Button 등 ScrollRect 자식이 휠 이벤트를 먹을 때, 뒤쪽 ScrollRect로 넘깁니다.
    /// </summary>
    private sealed class ScrollRectWheelForwarder : MonoBehaviour, IScrollHandler
    {
        public ScrollRect Target;

        public void OnScroll(PointerEventData eventData)
        {
            if (Target == null) return;
            Target.OnScroll(eventData);
        }
    }
}

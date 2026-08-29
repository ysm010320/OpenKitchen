using System;
using System.Collections.Generic;
using System.Linq;
using NodeSystem;
using TMPro;
using UnityEngine;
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
        "음식 조리 설정",
        "서빙 및 식사 설정",
        "기다리기 설정",
        "돌발상황 설정"
    };

    private static readonly string[] StepDescriptions =
    {
        "전체 손님 수에 생성 비율을 적용해 실제 생성 인원을 계산해요.",
        "입장한 손님을 빈 테이블에 자동으로 배정해요.",
        "왼쪽에서 등록한 메뉴와 메뉴별 조리시간을 확인해요.",
        "음식을 만드는 최소·최대 조리시간을 정해요.",
        "음식을 서빙한 뒤 손님이 식사하는 시간을 정해요.",
        "다음 동작 전까지 기다리는 시간을 정해요.",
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
    }

    private TMP_FontAsset uiFont;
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
        Transform existing = transform.Find("WizardSettingsRoot");
        if (existing != null)
        {
            if (!Application.isPlaying)
            {
                // 편집 상태에서도 최신 디자인이 바로 보이도록 재구성합니다.
                DestroyImmediate(existing.gameObject);
            }
            else
            {
                // 편집 모드에서 생성된 UI의 Button 이벤트는 씬에 직렬화되지
                // 않으므로 플레이 진입 시 새로 만들어 런타임 이벤트를 연결합니다.
                DestroyImmediate(existing.gameObject);
            }
        }

        NodeWorkspaceManager manager = GetComponent<NodeWorkspaceManager>();
        if (manager != null)
        {
            uiFont = manager.blockEditorFont;
            manager.enabled = false;
        }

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
        if (PlayerPrefs.GetInt(BlockEditorPopulationConnector.PopulationKey, 0) <= 0)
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

    private void ShowStep(int index)
    {
        currentStep = Mathf.Clamp(index, 0, StepTitles.Length - 1);
        stepCounter.text = $"{currentStep + 1} / {StepTitles.Length}";
        cardTitle.text = StepTitles[currentStep];
        cardDescription.text = StepDescriptions[currentStep];
        previousButton.interactable = currentStep > 0;
        nextButtonText.text = currentStep == StepTitles.Length - 1
            ? "시뮬레이션 테스트"
            : "다음";
        populationResultText.gameObject.SetActive(currentStep == 0);
        selectionHintText.gameObject.SetActive(currentStep != 0);

        EnsureButtonSprites();
        ClearChildren(cardContent);
        List<string[]> rows = GetRows(currentStep);
        for (int i = 0; i < rows.Count; i++)
            CreateSettingRow(cardContent, rows[i], i, rows.Count);
        if (currentStep == 0) UpdatePopulationCalculation();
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
                    new[] { "생성 비율", "30%", "0%", "10%", "20%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" },
                    new[] { "팀 크기 복수 선택", "1명", "2명", "3명", "4명", "5명", "6명" },
                    new[] { "다음 팀 최대 간격", "8초", "1초", "3초", "5초", "10초", "15초", "20초", "25초", "30초" }
                };
            case 1:
                return new List<string[]> {
                    new[] { "자동 착석", "빈 테이블을 찾아 자동 착석" }
                };
            case 2:
                string[] menus = BlockEditorRestaurantProfile.GetSavedSimulationMenuOptions();
                string[] menuNames = Array.ConvertAll(menus,
                    value => value.Split(':')[0]);
                string menuText = menuNames.Length == 0 ? "등록된 메뉴 없음" :
                    $"전체 메뉴 보기 ({menuNames.Length}개)";
                List<string> menuDefinition = new List<string> { "등록 메뉴", menuText };
                menuDefinition.AddRange(menuNames);
                return new List<string[]> {
                    menuDefinition.ToArray(),
                    new[] { "메뉴별 조리시간", "10초", "5초", "15초", "20초", "30초", "45초", "60초", "직접 입력" }
                };
            case 3:
                return new List<string[]> {
                    new[] { "최소·최대 조리시간", "5-10초", "1-5초", "5-15초", "10-20초", "20-30초" }
                };
            case 4:
                return new List<string[]> {
                    new[] { "식사시간", "5초", "10초", "15초", "20초", "30초", "60초" }
                };
            case 5:
                return new List<string[]> {
                    new[] { "대기시간", "5초", "10초", "15초", "20초", "30초", "60초" }
                };
            default:
                return new List<string[]> {
                    new[] { "대상 손님", "현재 손님" },
                    new[] { "불만 유형", "음식 지연" },
                    new[] { "발생 확률", "20%", "10%", "30%", "50%", "75%", "100%" },
                    new[] { "제한 시간", "30초", "10초", "20초", "45초", "60초" },
                    new[] { "불만 메시지", "음식이 너무 늦게 나와요!" }
                };
        }
    }

    private void CreateSettingRow(RectTransform parent, string[] definition,
        int index, int count)
    {
        string label = definition[0];
        bool isBaseGuestRow = label == "기본 손님수";
        bool isTeamMultiSelect = label == "팀 크기 복수 선택";
        bool isComplaintMessage = label == "불만 메시지";
        bool isMenuCookTime = label == "메뉴별 조리시간";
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
        int selectedIndex = Mathf.Clamp(PlayerPrefs.GetInt(key, 0), 0,
            Mathf.Max(0, options.Length - 1));

        Action<int> applySelection = newIndex =>
        {
            selectedIndex = (newIndex + options.Length) % options.Length;
            valueText.text = options[selectedIndex] + "  ▼";
            PlayerPrefs.SetInt(key, selectedIndex);
            PlayerPrefs.SetString(key + "_Value", options[selectedIndex]);
            if (isComplaintMessage)
                PlayerPrefs.SetString("WizardComplaintMessage", options[selectedIndex]);
            PlayerPrefs.Save();
            if (currentStep == 0) UpdatePopulationCalculation();
        };

        valueText.text = options[selectedIndex] + "  ▼";
        PlayerPrefs.SetString(key + "_Value", options[selectedIndex]);
        if (isComplaintMessage)
            PlayerPrefs.SetString("WizardComplaintMessage", options[selectedIndex]);
        minusButton.onClick.AddListener(() => applySelection(selectedIndex - 1));
        plusButton.onClick.AddListener(() => applySelection(selectedIndex + 1));
        valueButton.onClick.AddListener(() => ShowSelectionPanel(
            label,
            options,
            selectedIndex,
            applySelection));
        bool adjustable = options.Length > 1;
        minusButton.interactable = adjustable;
        plusButton.interactable = adjustable;

        if (isBaseGuestRow)
        {
            valueText.text = FormatBaseGuestValueLabel() + "  ▼";
            valueButton.onClick.RemoveAllListeners();
            valueButton.onClick.AddListener(() => ShowBaseGuestSourcePanel(valueText));
            minusButton.interactable = false;
            plusButton.interactable = false;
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
            minusButton.interactable = false;
            plusButton.interactable = false;
        }
        else if (isMenuCookTime)
        {
            valueButton.onClick.RemoveAllListeners();
            valueButton.onClick.AddListener(() => ShowCookingTimePanel(
                key,
                options,
                valueText));

            int presetCount = Mathf.Max(1, options.Length - 1);
            minusButton.onClick.RemoveAllListeners();
            plusButton.onClick.RemoveAllListeners();
            minusButton.onClick.AddListener(() =>
                applySelection((selectedIndex - 1 + presetCount) % presetCount));
            plusButton.onClick.AddListener(() =>
                applySelection((selectedIndex + 1) % presetCount));
        }
    }

    private void ShowCookingTimePanel(string key, string[] options,
        TMP_Text valueText)
    {
        string saved = PlayerPrefs.GetString(key + "_Value", options[0]);
        int selected = Array.FindIndex(options, option => option == saved);
        if (selected < 0) selected = 0;

        ShowSelectionPanel("메뉴별 조리시간", options, selected, index =>
        {
            if (options[index] == "직접 입력")
            {
                ShowDirectCookingTimeInput(key, valueText);
                return;
            }

            PlayerPrefs.SetInt(key, index);
            PlayerPrefs.SetString(key + "_Value", options[index]);
            PlayerPrefs.SetInt("WizardMenuCookTime",
                ParseNumber(options[index], 10));
            PlayerPrefs.Save();
            valueText.text = options[index] + "  ▼";
        });
    }

    private void ShowDirectCookingTimeInput(string key, TMP_Text targetText)
    {
        RectTransform overlay = CreatePanel("CookingTimeInputOverlay", wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.75f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("CookingTimeInputPopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.28f, 0.30f), new Vector2(0.72f, 0.70f));

        TMP_Text title = CreateText("Title", popup, "조리시간 직접 입력 (초)", 22f,
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.08f, 0.72f), new Vector2(0.92f, 0.92f));

        RectTransform inputBox = CreatePanel("Input", popup,
            new Color32(255, 255, 255, 255));
        SetRect(inputBox, new Vector2(0.18f, 0.42f), new Vector2(0.82f, 0.66f));
        TMP_Text inputText = CreateText("Text", inputBox,
            PlayerPrefs.GetInt("WizardMenuCookTime", 10).ToString(), 22f,
            new Color32(40, 40, 45, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        TMP_InputField input = inputBox.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = inputBox;
        input.textComponent = inputText as TextMeshProUGUI;
        input.contentType = TMP_InputField.ContentType.IntegerNumber;
        input.SetTextWithoutNotify(PlayerPrefs.GetInt("WizardMenuCookTime", 10).ToString());

        Button cancel = CreateButton("Cancel", popup, "취소",
            new Color32(126, 135, 151, 255), () => Destroy(overlay.gameObject));
        SetRect(cancel.GetComponent<RectTransform>(),
            new Vector2(0.12f, 0.10f), new Vector2(0.43f, 0.30f));

        Button confirm = CreateButton("Confirm", popup, "적용",
            new Color32(20, 199, 120, 255), () =>
            {
                int seconds = Mathf.Clamp(ParseNumber(input.text, 10), 1, 600);
                string display = seconds + "초";
                PlayerPrefs.SetString(key + "_Value", display);
                PlayerPrefs.SetInt("WizardMenuCookTime", seconds);
                PlayerPrefs.Save();
                targetText.text = display + "  ▼";
                Destroy(overlay.gameObject);
            });
        SetRect(confirm.GetComponent<RectTransform>(),
            new Vector2(0.57f, 0.10f), new Vector2(0.88f, 0.30f));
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

        CloseWizardModals();
        RectTransform overlay = CreatePanel(SelectionOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("BaseGuestSourcePopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.22f, 0.16f), new Vector2(0.78f, 0.84f));

        TMP_Text title = CreateText("Title", popup, "기본 손님수 설정", OverlayFontSize(22f),
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.96f));

        TMP_Text modeHint = CreateText("ModeHint", popup, "모드 (하나만 선택)",
            OverlayFontSize(15f), new Color32(70, 76, 91, 255),
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(modeHint.rectTransform, new Vector2(0.08f, 0.76f), new Vector2(0.92f, 0.84f));

        TMP_Text baseModeText = null;
        TMP_Text manualModeText = null;
        TMP_Text diningOutText = null;
        Image baseModeImage = null;
        Image manualModeImage = null;
        Image diningOutImage = null;

        void RefreshVisuals()
        {
            bool isBase = mode == PopulationGuestCalculator.SourceModeBase;
            bool isManual = mode == PopulationGuestCalculator.SourceModeManual;
            bool diningOut = corrections.Contains(PopulationGuestCorrections.DiningOutFlag);

            baseModeText.text = (isBase ? "✓ " : string.Empty) + "기본";
            baseModeImage.color = isBase
                ? new Color32(20, 199, 120, 255)
                : new Color32(69, 116, 154, 255);

            manualModeText.text = (isManual ? "✓ " : string.Empty) + "직접선택";
            manualModeImage.color = isManual
                ? new Color32(20, 199, 120, 255)
                : new Color32(69, 116, 154, 255);

            diningOutText.text = (diningOut ? "✓ " : string.Empty) + "외식률";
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
            PlayerPrefs.Save();
            RefreshVisuals();
        }

        Button baseModeButton = CreateButton("Mode_Base", popup, "기본",
            new Color32(69, 116, 154, 255), () =>
            {
                mode = PopulationGuestCalculator.SourceModeBase;
                Persist();
            }, OverlayFontSize(18f));
        SetRect(baseModeButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.60f), new Vector2(0.48f, 0.74f));
        baseModeText = baseModeButton.GetComponentInChildren<TMP_Text>();
        baseModeImage = baseModeButton.GetComponent<Image>();

        Button manualModeButton = CreateButton("Mode_Manual", popup, "직접선택",
            new Color32(69, 116, 154, 255), () =>
            {
                mode = PopulationGuestCalculator.SourceModeManual;
                PlayerPrefs.SetString(GuestSourceModeKey, mode);
                SaveGuestCorrectionFlags(corrections);
                PlayerPrefs.Save();
                Destroy(overlay.gameObject);
                ShowDirectGuestCountInput(valueText);
            }, OverlayFontSize(18f));
        SetRect(manualModeButton.GetComponent<RectTransform>(),
            new Vector2(0.52f, 0.60f), new Vector2(0.92f, 0.74f));
        manualModeText = manualModeButton.GetComponentInChildren<TMP_Text>();
        manualModeImage = manualModeButton.GetComponent<Image>();

        TMP_Text correctionHint = CreateText("CorrectionHint", popup,
            "보정치 (중복 선택 가능)", OverlayFontSize(15f),
            new Color32(70, 76, 91, 255), TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(correctionHint.rectTransform,
            new Vector2(0.08f, 0.48f), new Vector2(0.92f, 0.56f));

        Button diningOutButton = CreateButton("Correction_DiningOut", popup, "외식률",
            new Color32(112, 146, 176, 255), () =>
            {
                if (!corrections.Add(PopulationGuestCorrections.DiningOutFlag))
                    corrections.Remove(PopulationGuestCorrections.DiningOutFlag);
                Persist();
            }, OverlayFontSize(18f));
        SetRect(diningOutButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.46f));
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
            new Vector2(0.30f, 0.08f), new Vector2(0.70f, 0.22f));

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
        TMP_InputField input = inputBox.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = inputBox;
        input.textComponent = inputText as TextMeshProUGUI;
        input.contentType = TMP_InputField.ContentType.IntegerNumber;
        input.SetTextWithoutNotify(current.ToString());

        Button cancel = CreateButton("Cancel", popup, "취소",
            new Color32(126, 135, 151, 255), () =>
            {
                Destroy(overlay.gameObject);
                if (currentStep == 0) RefreshCurrentStep();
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
                PlayerPrefs.Save();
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
            mode != PopulationGuestCalculator.SourceModeManual)
            return PopulationGuestCalculator.SourceModeBase;
        return mode;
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
        if (GetGuestSourceMode() == PopulationGuestCalculator.SourceModeManual)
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

        return $"{PlayerPrefs.GetInt(BaseGuestCountKey, 0):N0}명";
    }

    private static string FormatGuestSourceSummary()
    {
        string modeLabel = GetGuestSourceMode() == PopulationGuestCalculator.SourceModeManual
            ? "직접선택"
            : "기본";
        HashSet<string> flags = LoadGuestCorrectionFlags();
        List<string> parts = new List<string> { modeLabel };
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
                (selected.Contains(size) ? "✓ " : string.Empty) + size + "명",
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
                PlayerPrefs.Save();
                bool isSelected = selected.Contains(size);
                optionText.text = (isSelected ? "✓ " : string.Empty) + size + "명";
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
        int selectedIndex, Action<int> onSelected)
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

        RectTransform list = CreateRect("Options", popup);
        SetRect(list, new Vector2(0.08f, 0.07f), new Vector2(0.92f, 0.80f));

        int count = Mathf.Max(1, options.Length);
        float rowHeight = 1f / count;
        for (int i = 0; i < options.Length; i++)
        {
            int optionIndex = i;
            bool selected = i == selectedIndex;
            Button optionButton = CreateButton(
                $"Option_{i}",
                list,
                (selected ? "✓  " : string.Empty) + options[i],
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

        int databasePopulation = PlayerPrefs.GetInt(
            BlockEditorPopulationConnector.PopulationKey, 0);
        int population = databasePopulation > 0
            ? databasePopulation
            : 0;
        int guestPercent = Mathf.Clamp(ReadWizardNumber(1, 30), 0, 100);
        int interval = Mathf.Clamp(ReadWizardNumber(3, 8), 1, 30);
        int restaurantCount = PlayerPrefs.GetInt("RestaurantCount", 0);
        int maximumGuests = PopulationGuestCalculator.MaxGuestsUpperBound;
        PopulationGuestCorrections corrections = PopulationGuestCorrections.FromFlags(
            LoadGuestCorrectionFlags());
        PopulationGuestCalculation calculation = PopulationGuestCalculator.Calculate(
            population, restaurantCount, guestPercent, maximumGuests, corrections);
        string sourceMode = GetGuestSourceMode();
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
            else
            {
                populationResultText.text =
                    $"{source}총인구 {population:N0}명 · 핵심 고객층 {calculation.CorePopulation:N0}명\n" +
                    $"가맹점 {restaurantCount:N0}개 · 기본 손님 {calculation.BaseGuestCount:N0}명 " +
                    $"-> 적용 손님 {totalGuests:N0}명 ({correctionLabel})";
            }
        }

        PlayerPrefs.SetInt("WizardTotalPopulation", population);
        PlayerPrefs.SetFloat("WizardGuestPercent", guestPercent);
        PlayerPrefs.SetFloat("WizardSpawnInterval", interval);
        PlayerPrefs.SetInt("WizardTotalGuestCount", totalGuests);
        PlayerPrefs.SetInt(BaseGuestCountKey, calculation.BaseGuestCount);
        PlayerPrefs.SetString(GuestSourceModeKey, sourceMode);
        PlayerPrefs.Save();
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

    private RectTransform CreateRect(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.layer = gameObject.layer;
        obj.transform.SetParent(parent, false);
        return obj.GetComponent<RectTransform>();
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
            new Color32(139, 82, 132, 255)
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
}

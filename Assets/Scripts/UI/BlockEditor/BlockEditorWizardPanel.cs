using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NodeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
        "주문 및 결제방식",
        "조리 설정",
        "서빙 및 식사 설정",
        "돌발상황 설정"
    };

    private static readonly string[] StepDescriptions =
    {
        "왼쪽에서 지역을 고르면 손님 수를 계산해요.",
        "주문·결제 방식과 손님이 줄에서 기다리는 시간을 정해요.",
        "메뉴별 조리시간을 확인해요.",
        "서빙 방식과 손님이 식사하는 시간을 정해요.",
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
    private const string DaejeonOpenQuarterKey = "WizardDaejeonOpenQuarter";
    private const string DaejeonCloseQuarterKey = "WizardDaejeonCloseQuarter";
    private const string TimeInputModeKey = "WizardTimeInputMode";
    private const string TimeInputModeSlots = "Slots";
    private const string TimeInputModeRange = "Range";
    private const string DayInputModeKey = "WizardDayInputMode";
    private const string DayInputModeWeekPart = "WeekPart";
    private const string DayInputModeWeekday = "Weekday";
    private const int HourQuarterCount = 96;
    private const int DefaultOpenQuarter = 11 * 4;
    private const int DefaultCloseQuarter = 21 * 4;
    private const string BaseGuestCountKey = "WizardBaseGuestCount";
    private const string ManualGuestCountKey = "WizardManualGuestCount";
    private const string GuestCountInputOverlayName = "GuestCountInputOverlay";
    private const string MenuCookTimeOverlayName = "MenuCookTimeOverlay";
    private const string MenuEatTimeOverlayName = "MenuEatTimeOverlay";
    private const string MenuCookTimesJsonKey = "WizardMenuCookTimesJson";
    private const string MenuEatTimesJsonKey = "WizardMenuEatTimesJson";
    /// <summary>조리·식사·운영시간에 모두 적용되는 시간압축(1분=1초) 설정입니다. 시간대 창에서만 바꿉니다.</summary>
    private const string TimeCompressKey = "WizardTimeCompress";
    private const string SalesLevelPercentKey = "WizardSalesLevelPercent";
    private const string SalesUseDirectTeamsKey = "WizardSalesUseDirectTeams";
    private const string SalesDirectTeamsKey = "WizardSalesDirectTeams";
    private const int DefaultSalesLevelPercent = 100;
    /// <summary>데이터 값이 아니라 사용자가 고르는 가정입니다. 근거 자료가 생기면 % 값을 바꿉니다.</summary>
    private static readonly string[] SalesLevelLabels = { "한산한 편", "평균", "잘되는 편" };
    private const string BaseModeDescription = "기본: 지역 인구를 음식점 수로 나눠 손님 수(명)를 계산해요";
    private const string CoreModeDescription = "핵심고객층: 20~60대 기본, 전국 대비 3%p 이상인 0·10·70대 이상을 포함합니다";
    private const string ManualModeDescription = "직접선택: 손님 수(명)를 직접 입력해요";
    private const string SalesModeDescription = "매출기반: 지역 백반집 평균 매출로 손님 팀 수를 계산해요. 가게 수준은 가정이에요";
    private static readonly int[] SalesLevelPercents = { 60, 100, 150 };
    private const string SpawnIntervalValueKey = "RestaurantWizard_S0_R3_Value";
    private const string AutoArrivalOption = "시간대별 자동";
    private const float SecondsPerQuarterCompressed = 15f;
    private const float SecondsPerQuarterRealTime = 900f;
    private const int MinCookMinutes = 1;
    private const int MaxCookMinutes = 1440;
    private const int DefaultCookMinutes = 10;
    // 이름은 Seconds지만 저장 값은 분이다. 시간 입력(0~24시간)에 맞춰 최대 24시간.
    private const int MinEatSeconds = 1;
    private const int MaxEatSeconds = 1440;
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
    private TMP_Text liveGuestText;
    // 팀 크기 창처럼 체험시간과 상관없는 창에서는 손님 수만 보여 준다.
    private bool liveGuestShowsExperience = true;
    /// <summary>직접 입력 창에서 아직 적용하지 않은 값입니다. 입력 중이 아니면 -1입니다.</summary>
    private int manualGuestPreview = -1;
    private TMP_Text populationResultText;
    private RectTransform populationSpinner;
    private RectTransform guestRowSpinner;
    private TMP_Text selectionHintText;
    private Button previousButton;
    private Button nextButton;
    private TMP_Text nextButtonText;
    private TMP_Text sectionLabel;
    private RectTransform noteBox;
    private Image noteBarImage;
    private Image[] stepperDots;
    private Image[] stepperRings;
    private Image[] stepperLinks;
    private TMP_Text[] stepperNumbers;
    private TMP_Text[] stepperLabels;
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
        SpinPopulationLoader();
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

        // 오른쪽 패널 바탕은 페이지 색으로 깔고, 위저드는 흰 설문지 카드로 올린다.
        Image panelBackground = GetComponent<Image>();
        if (panelBackground != null)
        {
            panelBackground.sprite = null;
            panelBackground.color = WizardSkin.Page;
        }

        wizardRoot = CreatePanel("WizardSettingsRoot", transform, WizardSkin.Surface);
        Stretch(wizardRoot, 22f, 22f, 22f, 22f);
        WizardSkin.MakeRounded(wizardRoot.GetComponent<Image>(), 14);
        WizardSkin.AddBorder(wizardRoot, WizardSkin.Line, 14);

        // 머리말: 영문 아이브로 + 제목(왼쪽), 진행 단계(오른쪽), 아래 굵은 구분선
        RectTransform header = CreateRect("WizardHeader", wizardRoot);
        SetRect(header, new Vector2(0.04f, 0.865f), new Vector2(0.96f, 0.97f));
        TMP_Text eyebrow = CreateText("Eyebrow", header, "RESTAURANT OPERATION SURVEY", 18f,
            WizardSkin.Blue, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
        eyebrow.characterSpacing = 12f;
        SetRect(eyebrow.rectTransform, new Vector2(0f, 0.60f), new Vector2(0.75f, 1f));
        TMP_Text headerTitle = CreateText("Title", header, "레스토랑 운영 설정", 36f,
            WizardSkin.Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetRect(headerTitle.rectTransform, new Vector2(0f, 0f), new Vector2(0.75f, 0.62f));

        stepCounter = CreateText("StepCounter", header, "1 / 5", 30f,
            WizardSkin.Ink, TextAlignmentOptions.BottomRight, FontStyles.Normal);
        SetRect(stepCounter.rectTransform, new Vector2(0.70f, 0.05f), new Vector2(1f, 1f));
        stepCounter.richText = true;

        RectTransform headerLine = CreatePanel("HeaderLine", wizardRoot, WizardSkin.Ink);
        SetRect(headerLine, new Vector2(0.04f, 0.855f), new Vector2(0.96f, 0.855f));
        headerLine.offsetMin = new Vector2(0f, -1f);
        headerLine.offsetMax = new Vector2(0f, 1f);

        // 단계 표시줄(①~⑤)
        BuildStepper(wizardRoot);

        // 설문지 본문 카드
        RectTransform card = CreatePanel("StepCard", wizardRoot, WizardSkin.Surface);
        SetRect(card, new Vector2(0.04f, 0.165f), new Vector2(0.96f, 0.75f));
        WizardSkin.MakeRounded(card.GetComponent<Image>(), 8);
        WizardSkin.AddBorder(card, WizardSkin.Line, 8);

        sectionLabel = CreateText("SectionLabel", card, "SECTION 01", 19f,
            WizardSkin.StepAccent(0), TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        sectionLabel.characterSpacing = 10f;
        SetRect(sectionLabel.rectTransform, new Vector2(0.05f, 0.885f), new Vector2(0.95f, 0.97f));

        cardTitle = CreateText("StepTitle", card, string.Empty, 32f,
            WizardSkin.Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetRect(cardTitle.rectTransform, new Vector2(0.05f, 0.785f),
            new Vector2(0.95f, 0.89f));

        cardDescription = CreateText("StepDescription", card, string.Empty, 22f,
            WizardSkin.InkSub, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(cardDescription.rectTransform, new Vector2(0.05f, 0.715f),
            new Vector2(0.95f, 0.79f));

        // 안내 박스(왼쪽 색 띠): 인구 결과 / 블록 설정 안내를 같은 자리에서 보여준다.
        noteBox = CreatePanel("NoteBox", card, WizardSkin.BlueSoft);
        SetRect(noteBox, new Vector2(0.05f, 0.585f), new Vector2(0.95f, 0.70f));
        WizardSkin.MakeRounded(noteBox.GetComponent<Image>(), 4);
        RectTransform noteBar = CreatePanel("NoteBar", noteBox, WizardSkin.Blue);
        noteBar.anchorMin = new Vector2(0f, 0f);
        noteBar.anchorMax = new Vector2(0f, 1f);
        noteBar.offsetMin = Vector2.zero;
        noteBar.offsetMax = new Vector2(4f, 0f);
        noteBarImage = noteBar.GetComponent<Image>();

        populationResultText = CreateText("PopulationResult", noteBox, string.Empty, 20f,
            WizardSkin.Red, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        Stretch(populationResultText.rectTransform, 18f, 12f, 4f, 4f);
        populationSpinner = CreateLoadingSpinner("PopulationSpinner", noteBox, 28f);
        populationSpinner.gameObject.SetActive(false);
        populationResultText.enableAutoSizing = true;
        populationResultText.fontSizeMin = 11f;
        populationResultText.fontSizeMax = 20f;

        selectionHintText = CreateText("SelectionHint", noteBox,
            "※ 각 항목의 선택 버튼을 누르면 원본 블록의 설정 목록을 볼 수 있습니다.", 20f,
            WizardSkin.BlueDeep, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        Stretch(selectionHintText.rectTransform, 18f, 12f, 4f, 4f);

        RectTransform questionsLine = CreatePanel("QuestionsTopLine", card, WizardSkin.Ink);
        SetRect(questionsLine, new Vector2(0.05f, 0.555f), new Vector2(0.95f, 0.555f));
        questionsLine.offsetMin = new Vector2(0f, -0.5f);
        questionsLine.offsetMax = new Vector2(0f, 0.5f);

        cardContent = CreateRect("Settings", card);
        SetRect(cardContent, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.55f));

        previousButton = CreateButton("PreviousButton", wizardRoot, "‹  이전 단계",
            WizardSkin.Field, PreviousStep, 20f);
        WizardSkin.AddBorder(previousButton.GetComponent<RectTransform>(),
            WizardSkin.LineStrong, 8);
        SetRect(previousButton.GetComponent<RectTransform>(),
            new Vector2(0.04f, 0.04f), new Vector2(0.27f, 0.13f));

        nextButton = CreateButton("NextButton", wizardRoot, "다음 단계  ›",
            WizardSkin.Blue, NextStep, 20f);
        nextButtonText = nextButton.GetComponentInChildren<TMP_Text>();
        SetRect(nextButton.GetComponent<RectTransform>(),
            new Vector2(0.73f, 0.04f), new Vector2(0.96f, 0.13f));

        ShowStep(0);
    }

    private static readonly string[] StepperNames =
    {
        "전체 손님", "주문 · 결제", "조리", "서빙 · 식사", "돌발상황"
    };

    private void BuildStepper(RectTransform parent)
    {
        RectTransform stepper = CreateRect("Stepper", parent);
        SetRect(stepper, new Vector2(0.06f, 0.762f), new Vector2(0.94f, 0.848f));

        int count = StepperNames.Length;
        stepperDots = new Image[count];
        stepperRings = new Image[count];
        stepperNumbers = new TMP_Text[count];
        stepperLabels = new TMP_Text[count];
        stepperLinks = new Image[count];

        for (int i = 0; i < count; i++)
        {
            float center = (i + 0.5f) / count;

            if (i > 0)
            {
                // 이전 단계 원과 현재 원을 잇는 선
                RectTransform link = CreatePanel($"Link_{i}", stepper, WizardSkin.Line);
                link.anchorMin = new Vector2((i - 0.5f) / count, 0.70f);
                link.anchorMax = new Vector2(center, 0.70f);
                // 원(지름 32) 가장자리에서 4px 떨어진 곳까지만 그려 원을 침범하지 않게 한다.
                link.offsetMin = new Vector2(20f, -1f);
                link.offsetMax = new Vector2(-20f, 1f);
                link.SetAsFirstSibling();
                stepperLinks[i] = link.GetComponent<Image>();
            }

            RectTransform dot = CreatePanel($"Step_{i + 1}", stepper, WizardSkin.Surface);
            dot.anchorMin = dot.anchorMax = new Vector2(center, 0.70f);
            dot.sizeDelta = new Vector2(32f, 32f);
            Image dotImage = dot.GetComponent<Image>();
            dotImage.sprite = WizardSkin.Circle();
            dotImage.type = Image.Type.Sliced;
            stepperDots[i] = dotImage;

            Image ring = WizardSkin.AddBorder(dot, WizardSkin.LineStrong, 32, 2);
            ring.sprite = WizardSkin.CircleRing(2);
            stepperRings[i] = ring;

            stepperNumbers[i] = CreateText("Number", dot, (i + 1).ToString(), 18f,
                WizardSkin.InkSub, TextAlignmentOptions.Center, FontStyles.Bold);

            TMP_Text label = CreateText($"Label_{i + 1}", stepper, StepperNames[i], 18f,
                WizardSkin.InkSub, TextAlignmentOptions.Center, FontStyles.Normal);
            label.rectTransform.anchorMin = new Vector2(center - 0.5f / count, 0f);
            label.rectTransform.anchorMax = new Vector2(center + 0.5f / count, 0.36f);
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            stepperLabels[i] = label;
        }
    }

    private void UpdateStepper(int step)
    {
        if (stepperDots == null) return;
        for (int i = 0; i < stepperDots.Length; i++)
        {
            bool done = i < step;
            bool current = i == step;
            stepperDots[i].color = done ? WizardSkin.Blue : WizardSkin.Surface;
            stepperRings[i].color = done || current ? WizardSkin.Blue : WizardSkin.LineStrong;
            stepperNumbers[i].text = done ? "✓" : (i + 1).ToString();
            stepperNumbers[i].color = done ? WizardSkin.Surface
                : current ? WizardSkin.Blue : WizardSkin.InkSub;
            stepperLabels[i].color = current ? WizardSkin.Ink : WizardSkin.InkSub;
            stepperLabels[i].fontStyle = current ? FontStyles.Bold : FontStyles.Normal;
            if (stepperLinks[i] != null)
                stepperLinks[i].color = i <= step ? WizardSkin.Blue : WizardSkin.Line;
        }
    }

    private void SetNoteTone(bool error)
    {
        if (noteBox == null) return;
        // 안내 박스의 띠와 글자는 섹션 색(SECTION 0n, Q 번호와 같은 색)을 쓴다. 오류일 때만 빨강.
        Color accent = WizardSkin.StepAccent(currentStep);
        noteBox.GetComponent<Image>().color = error ? WizardSkin.RedSoft : WizardSkin.BlueSoft;
        if (noteBarImage != null) noteBarImage.color = error ? WizardSkin.Red : accent;
        if (populationResultText != null)
            populationResultText.color = error ? WizardSkin.Red : accent;
        if (selectionHintText != null)
            selectionHintText.color = accent;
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
        string sourceMode = GetGuestSourceMode();
        if (sourceMode == PopulationGuestCalculator.SourceModeSales)
        {
            // 매출기반은 인구 대신 손님 모델로 팀 수를 정합니다.
            if (!TryCalculateSalesTeams(out _))
            {
                ShowNoticeOverlay(BuildSalesGuidance());
                return;
            }
        }
        else if (sourceMode != PopulationGuestCalculator.SourceModeManual &&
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
        LoadingScreen.LoadScene(targetScene, LoadingScreen.Kind.Simulation);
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
        stepCounter.text =
            $"<size=55%><color=#48484A>진행 단계</color></size>\n" +
            $"<b>{currentStep + 1}</b><size=60%><color=#48484A> / {StepTitles.Length}</color></size>";
        cardTitle.text = StepTitles[currentStep];
        string selectedRegion = currentStep == 0 ? GetSelectedRegionLabel() : string.Empty;
        cardDescription.text = string.IsNullOrEmpty(selectedRegion)
            ? StepDescriptions[currentStep]
            : selectedRegion;
        if (sectionLabel != null)
        {
            sectionLabel.text = $"SECTION {currentStep + 1:00}";
            sectionLabel.color = WizardSkin.StepAccent(currentStep);
        }
        UpdateStepper(currentStep);
        previousButton.gameObject.SetActive(currentStep > 0);
        nextButtonText.text = currentStep == StepTitles.Length - 1
            ? "시뮬레이션 테스트  ›"
            : "다음 단계  ›";
        populationResultText.gameObject.SetActive(currentStep == 0);
        selectionHintText.gameObject.SetActive(currentStep != 0);
        if (currentStep != 0) SetNoteTone(false);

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
                string rowSourceMode = GetGuestSourceMode();
                if (rowSourceMode != PopulationGuestCalculator.SourceModeManual &&
                    rowSourceMode != PopulationGuestCalculator.SourceModeSales &&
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
                    // 매출기반은 데이터 기반 선택지(시간대별 자동, 평균 간격)와 직접 입력,
                    // 명 단위 모드는 직접 입력만 둔다.
                    rowSourceMode == PopulationGuestCalculator.SourceModeSales
                        ? new[] { SpawnIntervalLabel, AutoArrivalOption, AverageIntervalOption }
                        : new[] { SpawnIntervalLabel, SpawnDirectOption }
                };
            case 1:
                // 착석은 항상 빈 테이블 자동 착석이라 설정에서 뺐다. 그 자리에 3단계의 주문 방식을 옮겼다.
                // 주문·결제 방식은 시뮬레이션 반영은 나중에. 지금은 고른 값만 저장한다.
                return new List<string[]> {
                    new[] { OrderModeLabel, "직접 받기", "키오스크" },
                    new[] { PaymentModeLabel, "카운터 결제", "키오스크" },
                    GuestWaitTimeRow
                };
            case 2:
                return new List<string[]> {
                    new[] { "조리시간", "조리시간 설정" },
                    // 시뮬레이션 반영은 나중에. 지금은 고른 값만 저장한다.
                    new[] { CookModeLabel, CookModeAuto, CookModeStoreAndCook, CookModeCookOnly }
                };
            case 3:
                return new List<string[]> {
                    // 시뮬레이션 반영은 나중에. 지금은 고른 값만 저장한다.
                    new[] { ServingModeLabel, "직접", "셀프", "자동" },
                    new[] { "메뉴별 식사시간", "식사시간 설정" }
                };
            default:
                return new List<string[]> {
                    new[] { "대상 손님", "현재 손님" },
                    new[] { "불만 유형", "음식 지연" },
                    new[] { "발생 확률", "10%", "20%", "30%", "50%", "75%", "100%" },
                    // 불만 뒤 기다려 주는 시간 = 그 주문 조리시간 × 배율. 랜덤이면 손님마다 0.25~1배.
                    ComplaintLimitRow,
                    new[] { "불만 메시지", "음식이 너무 늦게 나와요!" }
                };
        }
    }

    /// <summary>읍면동까지 고른 지역 이름입니다. 고르는 중이면 빈 문자열입니다.</summary>
    private static string GetSelectedRegionLabel()
    {
        if (string.IsNullOrEmpty(PlayerPrefs.GetString(
                BlockEditorPopulationConnector.RegionCodeKey, string.Empty)))
            return string.Empty;

        List<string> parts = new List<string>();
        string[] keys =
        {
            BlockEditorRestaurantProfile.LocationSidoKey,
            BlockEditorRestaurantProfile.LocationSigunguKey,
            BlockEditorRestaurantProfile.LocationDetailKey
        };
        for (int i = 0; i < keys.Length; i++)
        {
            string part = PlayerPrefs.GetString(keys[i], string.Empty);
            if (!string.IsNullOrWhiteSpace(part))
                parts.Add(part.Trim());
        }
        return string.Join(" ", parts);
    }

    private const string ServingModeLabel = "서빙 방식";
    private const string OrderModeLabel = "주문 방식";
    private const string PaymentModeLabel = "결제 방식";
    private const string CookModeLabel = "조리 방식";
    // 조리 방식: 가상 매장(자동 조리) / 가상 매장 + 실제 주방 조리(패스스루) / 실제 주방 조리만(주문·서빙은 화면 버튼)
    private const string CookModeAuto = "자동 조리";
    private const string CookModeStoreAndCook = "매장 운영 + 직접 조리";
    private const string CookModeCookOnly = "직접 조리만";

    // 돌발상황 제한 시간: 불만을 말한 뒤 음식을 기다려 주는 시간 = 그 주문 조리시간 × 배율.
    // 값은 WizardSimulationCompiler가 "0.5배"/"랜덤" 글자를 읽어 배율로 바꾼다.
    public const string ComplaintLimitLabel = "제한 시간";
    public const string ComplaintLimitDefault = "0.5배";
    public const string ComplaintLimitRandom = "랜덤";
    public const float ComplaintLimitRandomMin = 0.25f;
    public const float ComplaintLimitRandomMax = 1f;
    private static readonly string[] ComplaintLimitRow =
        { ComplaintLimitLabel, "0.25배", ComplaintLimitDefault, "0.75배", "1배", ComplaintLimitRandom };

    private const string ComplaintLimitDescription =
        "불만을 말한 손님이 음식을 더 기다려 주는 시간이에요. 메뉴 조리시간에 맞춰 늘어나요.\n" +
        "· 불만 시점: 평소보다 30% 늦을 때(조리시간의 1.3배). 주문 후 15분이면 손님 76%가 초조해해요 (Oracle 조사, 2021).\n" +
        "· 권장 0.5배: 실제 식당에서 잰 음식 시간(평균 11.5분)의 정상 범위를 넘는 지점이에요 (Kimes 외, 2004).\n" +
        "· 랜덤: 손님마다 0.25~1배 사이에서 정해져요. 참는 시간은 사람마다 달라요.\n" +
        "예) 조리 10분 메뉴 → 13분에 불만 → 5분 안에 음식을 내야 해요.";

    /// <summary>설정 줄에 보일 제한 시간. 예: "조리시간의 0.5배", "랜덤 (0.25~1배)"</summary>
    private static string FormatComplaintLimitValue(string option) =>
        option == ComplaintLimitRandom
            ? $"랜덤 ({ComplaintLimitRandomMin:0.##}~{ComplaintLimitRandomMax:0.##}배)"
            : "조리시간의 " + option;

    /// <summary>선택 창 버튼 글자. 권장 값에 표시를 붙인다.</summary>
    private static string FormatComplaintLimitOption(string option) =>
        option == ComplaintLimitDefault ? option + " (권장)" : option;

    private const string OrderModeDescription =
        "손님이 주문하는 방식이에요.\n" +
        "· 직접 받기: 직원이 테이블이나 카운터에서 주문을 받아요.\n" +
        "· 키오스크: 손님이 키오스크에서 스스로 주문해요.\n" +
        "시뮬레이션에는 아직 반영되지 않아요.";

    private const string PaymentModeDescription =
        "손님이 계산하는 방식이에요.\n" +
        "· 카운터 결제: 손님이 카운터에서 직원에게 계산해요.\n" +
        "· 키오스크: 손님이 키오스크에서 스스로 계산해요.\n" +
        "시뮬레이션에는 아직 반영되지 않아요.";

    private const string CookModeDescription =
        "음식을 누가, 어디서 만드는지 정해요.\n" +
        "· 자동 조리: 가상 매장에서 음식이 자동으로 만들어져요. 손님 흐름과 운영만 지켜봐요.\n" +
        "· 매장 운영 + 직접 조리: 가상 매장을 운영하면서, 헤드셋 너머로 보이는 실제 주방에서 직접 요리해요.\n" +
        "· 직접 조리만: 실제 주방에서 요리에만 집중해요. 주문과 서빙은 화면 버튼으로 처리해요.\n" +
        "시뮬레이션에는 아직 반영되지 않아요.";
    private const string GuestWaitTimeLabel = "손님 대기시간";
    public const string GuestWaitTimeDefault = "30분";
    private static readonly string[] GuestWaitTimeRow =
        { GuestWaitTimeLabel, "5분", "10분", "15분", "20분", "30분", "45분", "60분", "90분", "120분" };

    // 직접 입력한 대기시간(분)과, 직접 입력을 쓰는지 여부. 고른 값(예: 30분)은 행 값 키에 따로 남는다.
    public const string GuestWaitUseDirectKey = "WizardGuestWaitUseDirect";
    public const string GuestWaitDirectMinutesKey = "WizardGuestWaitDirectMinutes";

    // 처음에는 직접 입력(30분)으로 시작한다. 정해진 값을 고르면 꺼진다.
    public static bool UsesGuestWaitDirect() => PlayerPrefs.GetInt(GuestWaitUseDirectKey, 1) == 1;

    public static int GetGuestWaitDirectMinutes() =>
        Mathf.Clamp(PlayerPrefs.GetInt(GuestWaitDirectMinutesKey, 30), 1, 1440);

    /// <summary>설정 줄에 보일 대기시간. 직접 입력이면 "1시간 15분"처럼 보인다.</summary>
    private static string FormatGuestWaitValue(string optionValue) =>
        UsesGuestWaitDirect() ? FormatDuration(GetGuestWaitDirectMinutes() * 60) : optionValue;

    private static string GetGuestWaitTimeDescription()
    {
        return "줄에 선 손님이 이 시간 안에 자리를 못 받으면 돌아가요. " +
               (IsTimeCompressOn()
                   ? "지금 시간압축이 켜져 있어서 1분=1초로 진행해요. (예: 30분 → 30초)"
                   : "지금 시간압축이 꺼져 있어서 실제 시간 그대로 기다려요.") +
               "\n직접 입력: 시간 0~24, 분 0~59 (최소 1분, 최대 24시간)";
    }

    private static string GuideForSelectedOption(string option)
    {
        if (option == "조리시간 설정")
            return StepDescriptions[2];
        return null;
    }

    private void ApplySelectedOptionGuide(string option)
    {
        if (cardDescription == null) return;
        string guide = GuideForSelectedOption(option);
        if (string.IsNullOrEmpty(guide)) return;
        cardDescription.text = guide;
    }

    private void CreateSettingRow(RectTransform parent, string[] definition,
        int index, int count)
    {
        string label = definition[0];
        bool isBaseGuestRow = label == "기본 손님수";
        bool isTimeSlotRow = label == "시간대";
        bool isTeamMultiSelect = label == "팀 크기 복수 선택";
        bool isComplaintMessage = label == "불만 메시지";
        bool isMenuCookTime = label == "조리시간";
        bool isMenuEatTime = label == "메뉴별 식사시간";
        bool hideStepperButtons =
            isBaseGuestRow || isTimeSlotRow || isTeamMultiSelect ||
            isMenuCookTime || isMenuEatTime ||
            isComplaintMessage ||
            label == "대상 손님" || label == "불만 유형";
        string[] options = definition.Length > 1
                ? new ArraySegment<string>(definition, 1, definition.Length - 1).ToArray()
                : new[] { "설정 없음" };
        float rowHeight = 1f / Mathf.Max(1, count);
        float top = 1f - index * rowHeight;
        // 설문 문항 한 줄: 투명 바탕 + 아래 구분선
        RectTransform row = CreatePanel($"SettingRow_{index}", parent,
            new Color(1f, 1f, 1f, 0f));
        SetRect(row, new Vector2(0f, top - rowHeight), new Vector2(1f, top));
        RectTransform rowLine = CreatePanel("RowLine", row, WizardSkin.Line);
        rowLine.anchorMin = new Vector2(0f, 0f);
        rowLine.anchorMax = new Vector2(1f, 0f);
        rowLine.offsetMin = Vector2.zero;
        rowLine.offsetMax = new Vector2(0f, 1f);

        Color stepColor = WizardSkin.StepAccent(currentStep);
        TMP_Text numberText = CreateText("Setting_Number", row,
            $"Q{currentStep + 1}-{index + 1}", 19f, stepColor,
            TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetRect(numberText.rectTransform, new Vector2(0.01f, 0.12f),
            new Vector2(0.10f, 0.88f));

        TMP_Text labelText = CreateText("Setting_Label", row, label, 23f,
            WizardSkin.Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetRect(labelText.rectTransform, new Vector2(0.11f, 0.12f),
            new Vector2(0.45f, 0.88f));

        float controlHeight = Mathf.Min(0.70f, 46f / Mathf.Max(1f, RowPixelHeight(parent, rowHeight)));
        float controlBottom = 0.5f - controlHeight * 0.5f;
        float controlTop = 0.5f + controlHeight * 0.5f;

        Button minusButton = CreateSpriteSwapButton(
            "Minus", row, "−", minusNormalSprite, minusPressedSprite);
        SetRect(minusButton.GetComponent<RectTransform>(),
            new Vector2(0.47f, controlBottom), new Vector2(0.55f, controlTop));

        // 선택 상자: 밝은 바탕 + 회색 테두리 (섹션 색은 양옆 버튼이 맡는다)
        RectTransform valueBox = CreatePanel("ValueBox", row, WizardSkin.Field);
        bool tallValue = rowHeight >= 0.45f;
        SetRect(valueBox,
            new Vector2(0.56f, tallValue ? 0.15f : controlBottom),
            new Vector2(0.86f, tallValue ? 0.85f : controlTop));
        Button valueButton = valueBox.gameObject.AddComponent<Button>();
        valueButton.targetGraphic = valueBox.GetComponent<Image>();
        ApplyBlockButtonStyle(valueBox.gameObject, WizardSkin.Field);
        WizardSkin.AddBorder(valueBox, WizardSkin.LineStrong, 6);
        TMP_Text valueText = CreateText("Value", valueBox, string.Empty, 21f,
            WizardSkin.Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        valueText.margin = new Vector4(14f, 0f, 10f, 0f);
        bool showGuestSpinner = isBaseGuestRow &&
            options.Length > 0 && options[0].Contains("불러오는 중");
        if (showGuestSpinner)
        {
            guestRowSpinner = CreateLoadingSpinner("GuestSpinner", valueBox, 16f);
            valueText.margin = new Vector4(28f, 0f, 8f, 0f);
        }
        valueText.enableAutoSizing = true;
        valueText.fontSizeMin = 11f;
        valueText.fontSizeMax = 21f;

        Button plusButton = CreateSpriteSwapButton(
            "Plus", row, "+", plusNormalSprite, plusPressedSprite);
        SetRect(plusButton.GetComponent<RectTransform>(),
            new Vector2(0.87f, controlBottom), new Vector2(0.95f, controlTop));

        if (options.Length == 0)
        {
            valueText.text = "  ▼";
            valueButton.onClick.AddListener(() =>
                ShowSelectionPanel(label, options, 0, _ => { }, null));
        }
        else
        {
            string key = $"RestaurantWizard_S{currentStep}_R{index}";
            string valueKey = key + "_Value";
            string savedValue = PlayerPrefs.GetString(valueKey, string.Empty);
            int fallbackIndex = 0;
            if (label == SpawnIntervalLabel)
            {
                // 예전에 저장된 "8초" 같은 값은 목록에 없으니 평균 간격으로 연다.
                int defaultIdx = Array.IndexOf(options, AverageIntervalOption);
                fallbackIndex = defaultIdx >= 0 ? defaultIdx : 0;
            }
            else if (label == ComplaintLimitLabel)
            {
                // 예전에 저장된 "30초" 같은 값은 목록에 없으니 권장 배율로 연다.
                int defaultIdx = Array.IndexOf(options, ComplaintLimitDefault);
                fallbackIndex = defaultIdx >= 0 ? defaultIdx : 0;
            }
            else if (label == "발생 확률")
            {
                int defaultIdx = Array.IndexOf(options, "20%");
                fallbackIndex = defaultIdx >= 0 ? defaultIdx : 0;
            }
            else if (label == GuestWaitTimeLabel)
            {
                int defaultIdx = Array.IndexOf(options, GuestWaitTimeDefault);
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

            // 직접 입력 줄이 있는 문항(손님 대기시간, 다음 팀 간격)
            string directUseKey = label == GuestWaitTimeLabel ? GuestWaitUseDirectKey
                : label == SpawnIntervalLabel ? SpawnUseDirectKey
                : null;
            string directMinutesKey = label == GuestWaitTimeLabel ? GuestWaitDirectMinutesKey
                : label == SpawnIntervalLabel ? SpawnDirectMinutesKey
                : null;
            string RowDisplay() => label == GuestWaitTimeLabel ? FormatGuestWaitValue(options[selectedIndex])
                : label == SpawnIntervalLabel ? FormatSpawnIntervalValue(options[selectedIndex])
                : label == ComplaintLimitLabel ? FormatComplaintLimitValue(options[selectedIndex])
                : options[selectedIndex];
            // 창이 열려 있는 동안 불러오기·지역 데이터 도착으로 줄이 다시 만들어졌으면
            // 이 줄은 이미 없으니, 지금 보이는 줄을 다시 그린다.
            void ShowRowValue()
            {
                if (valueText != null)
                    valueText.text = RowDisplay() + "  ▼";
                else
                    RefreshCurrentStep();
            }

            Action<int> applySelection = newIndex =>
            {
                selectedIndex = (newIndex + options.Length) % options.Length;
                // 정해진 값을 고르면(−/+ 포함) 직접 입력은 꺼진다.
                if (directUseKey != null)
                    PlayerPrefs.SetInt(directUseKey, 0);
                PlayerPrefs.SetInt(key, selectedIndex);
                PlayerPrefs.SetString(key + "_Value", options[selectedIndex]);
                if (isComplaintMessage)
                    PlayerPrefs.SetString("WizardComplaintMessage", options[selectedIndex]);
                ShowRowValue();
                ApplySelectedOptionGuide(options[selectedIndex]);
                BlockEditorProjectStorage.ScheduleAutoSave();
                if (currentStep == 0) UpdatePopulationCalculation();
            };

            valueText.text = RowDisplay() + "  ▼";
            string selectedValue = options[selectedIndex];
            if (PlayerPrefs.GetString(valueKey, string.Empty) != selectedValue)
                PlayerPrefs.SetString(valueKey, selectedValue);
            if (isComplaintMessage &&
                PlayerPrefs.GetString("WizardComplaintMessage", string.Empty) != selectedValue)
                PlayerPrefs.SetString("WizardComplaintMessage", selectedValue);
            ApplySelectedOptionGuide(selectedValue);
            DirectTimeInput direct = directUseKey == null ? null : new DirectTimeInput
            {
                IsActive = label == SpawnIntervalLabel
                    ? (Func<bool>)UsesSpawnDirect
                    : UsesGuestWaitDirect,
                GetMinutes = label == GuestWaitTimeLabel
                    ? (Func<int>)GetGuestWaitDirectMinutes
                    : GetSpawnDirectMinutes,
                SetMinutes = minutes =>
                {
                    PlayerPrefs.SetInt(directUseKey, 1);
                    PlayerPrefs.SetInt(directMinutesKey, minutes);
                    ShowRowValue();
                    BlockEditorProjectStorage.ScheduleAutoSave();
                },
                Min = MinCookMinutes,
                Max = MaxCookMinutes
            };
            string livePrefix = label == GuestWaitTimeLabel ? "대기시간 "
                : label == SpawnIntervalLabel ? "간격 "
                : null;
            // 다음 팀 간격: 랜덤 여부 체크 상자. 시간대별 자동일 때는 쓰이지 않아 잠근다.
            SelectionToggle toggle = label != SpawnIntervalLabel ? null : new SelectionToggle
            {
                Label = "그 시간 안에서 랜덤하게 (끄면 정확히 그 간격마다)",
                Get = IsSpawnRandom,
                Set = on =>
                {
                    PlayerPrefs.SetInt(SpawnRandomKey, on ? 1 : 0);
                    ShowRowValue();
                    BlockEditorProjectStorage.ScheduleAutoSave();
                },
                Enabled = () => UsesSpawnDirect() || options[selectedIndex] != AutoArrivalOption
            };
            // 명 단위 모드의 다음 팀 간격은 직접 입력만 있어서 선택 버튼 없이 연다.
            string[] popupOptions = label == SpawnIntervalLabel &&
                                    GetGuestSourceMode() != PopulationGuestCalculator.SourceModeSales
                ? Array.Empty<string>()
                : options;
            valueButton.onClick.AddListener(() => ShowSelectionPanel(
                label,
                popupOptions,
                selectedIndex,
                applySelection,
                label == SpawnIntervalLabel ? GetSpawnIntervalDescription()
                    : label == GuestWaitTimeLabel ? GetGuestWaitTimeDescription()
                    : label == ServingModeLabel ? "음식을 손님에게 전달하는 방식이에요. 시뮬레이션에는 아직 반영되지 않아요."
                    : label == OrderModeLabel ? OrderModeDescription
                    : label == PaymentModeLabel ? PaymentModeDescription
                    : label == CookModeLabel ? CookModeDescription
                    : label == ComplaintLimitLabel ? ComplaintLimitDescription
                    : null,
                direct,
                livePrefix != null ? () => livePrefix + RowDisplay() : (Func<string>)null,
                label == SpawnIntervalLabel ? FormatSpawnIntervalOption
                    : label == ComplaintLimitLabel ? FormatComplaintLimitOption
                    : (Func<string, string>)null,
                toggle));
            // 값 상자 양옆의 작은 섹션 색 버튼. 높이는 값 상자와 같고, 너비는 예전 −/+ 버튼(0.08)의 1/3이다.
            // 기존 −/+ 이미지 버튼은 숨긴다.
            minusButton.gameObject.SetActive(false);
            plusButton.gameObject.SetActive(false);
            const float sideWidth = 0.08f / 3f;
            const float sideGap = 0.005f;
            float boxBottom = valueBox.anchorMin.y;
            float boxTop = valueBox.anchorMax.y;
            Button CreateSideButton(string name, string symbol, bool left, UnityEngine.Events.UnityAction onClick)
            {
                Button button = CreateButton(name, row, symbol, stepColor, onClick, 20f);
                float from = left ? 0.56f - sideGap - sideWidth : 0.86f + sideGap;
                SetRect(button.GetComponent<RectTransform>(),
                    new Vector2(from, boxBottom), new Vector2(from + sideWidth, boxTop));
                return button;
            }

            if (direct != null)
            {
                // 직접 입력이 있는 문항의 −/+는 직접 입력 시간만 1분씩 조절한다(누르고 있으면 점점 빠르게).
                // 누르면 직접 입력이 켜진다. 떼는 순간 한 번 더 움직이지 않게 onClick은 달지 않는다.
                void StepDirect(int delta)
                {
                    direct.SetMinutes(Mathf.Clamp(direct.GetMinutes() + delta, direct.Min, direct.Max));
                }
                CreateSideButton("Minus", "−", true, null)
                    .gameObject.AddComponent<HoldRepeatButton>().OnStep = step => StepDirect(-step);
                CreateSideButton("Plus", "+", false, null)
                    .gameObject.AddComponent<HoldRepeatButton>().OnStep = step => StepDirect(step);
            }
            else if (!hideStepperButtons && options.Length > 1)
            {
                // 선택지만 넘기는 문항은 < > 버튼을 쓴다.
                CreateSideButton("Previous", "<", true, () => applySelection(selectedIndex - 1));
                CreateSideButton("Next", ">", false, () => applySelection(selectedIndex + 1));
            }
        }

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

    private void ShowMenuCookTimePanel(TMP_Text valueText)
    {
        CloseWizardModals();

        string[] menuNames = GetRegisteredMenuNames();

        RectTransform overlay = CreatePanel(MenuCookTimeOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("MenuCookTimePopup", overlay,
            WizardSkin.Surface);
        SetRect(popup, new Vector2(0.16f, 0.12f), new Vector2(0.84f, 0.88f));

        TMP_Text title = CreateText("Title", popup, "조리시간", OverlayFontSize(22f),
            WizardSkin.Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.97f));

        if (menuNames.Length == 0)
        {
            TMP_Text empty = CreateText("Empty", popup, "메뉴판에 메뉴를 추가해주세요!",
                OverlayFontSize(18f), WizardSkin.InkSub,
                TextAlignmentOptions.Center, FontStyles.Normal);
            SetRect(empty.rectTransform, new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.70f));

            Button closeEmpty = CreateButton("Close", popup, "확인",
                WizardSkin.Blue, () => Destroy(overlay.gameObject),
                OverlayFontSize(18f));
            SetRect(closeEmpty.GetComponent<RectTransform>(),
                new Vector2(0.30f, 0.08f), new Vector2(0.70f, 0.20f));
            return;
        }

        Dictionary<string, int> savedMinutes = LoadMenuCookMinutes();
        List<string> orderedNames = new List<string>(menuNames);
        int[] values = new int[menuNames.Length];
        for (int i = 0; i < menuNames.Length; i++)
        {
            values[i] = savedMinutes.TryGetValue(menuNames[i], out int saved)
                ? Mathf.Clamp(saved, MinCookMinutes, MaxCookMinutes)
                : DefaultCookMinutes;
        }

        TMP_Text unitHint = CreateText("UnitHint", popup,
            MenuTimeHint("조리시간"),
            OverlayFontSize(14f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(unitHint.rectTransform, new Vector2(0.08f, 0.80f), new Vector2(0.92f, 0.87f));

        List<Func<int>> totals = CreateMenuTimeList(popup, menuNames, values,
            MinCookMinutes, MaxCookMinutes, new Vector2(0.06f, 0.27f), new Vector2(0.94f, 0.79f));

        TMP_Text compressNote = CreateText("CompressNote", popup,
            $"시간압축은 시간대 창에서 정해요 (지금: {(IsTimeCompressOn() ? "켜짐 · 1분=1초" : "꺼짐 · 실제 시간")})",
            OverlayFontSize(13f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(compressNote.rectTransform, new Vector2(0.08f, 0.17f), new Vector2(0.92f, 0.25f));

        Button cancel = CreateButton("Cancel", popup, "취소",
            WizardSkin.Mute, () => Destroy(overlay.gameObject),
            OverlayFontSize(17f));
        SetRect(cancel.GetComponent<RectTransform>(),
            new Vector2(0.12f, 0.04f), new Vector2(0.43f, 0.14f));

        Button confirm = CreateButton("Confirm", popup, "적용",
            WizardSkin.Blue, () =>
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
                    int minutes = totals[i]();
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

        string[] menuNames = GetRegisteredMenuNames();

        RectTransform overlay = CreatePanel(MenuEatTimeOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("MenuEatTimePopup", overlay,
            WizardSkin.Surface);
        SetRect(popup, new Vector2(0.16f, 0.12f), new Vector2(0.84f, 0.88f));

        TMP_Text title = CreateText("Title", popup, "메뉴별 식사시간", OverlayFontSize(22f),
            WizardSkin.Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.97f));

        if (menuNames.Length == 0)
        {
            TMP_Text empty = CreateText("Empty", popup, "메뉴판에 메뉴를 추가해주세요!",
                OverlayFontSize(18f), WizardSkin.InkSub,
                TextAlignmentOptions.Center, FontStyles.Normal);
            SetRect(empty.rectTransform, new Vector2(0.08f, 0.30f), new Vector2(0.92f, 0.70f));

            Button closeEmpty = CreateButton("Close", popup, "확인",
                WizardSkin.Blue, () => Destroy(overlay.gameObject),
                OverlayFontSize(18f));
            SetRect(closeEmpty.GetComponent<RectTransform>(),
                new Vector2(0.30f, 0.08f), new Vector2(0.70f, 0.20f));
            return;
        }

        Dictionary<string, int> savedSeconds = LoadMenuEatSeconds();
        List<string> orderedNames = new List<string>(menuNames);
        int[] values = new int[menuNames.Length];
        for (int i = 0; i < menuNames.Length; i++)
        {
            values[i] = savedSeconds.TryGetValue(menuNames[i], out int saved)
                ? Mathf.Clamp(saved, MinEatSeconds, MaxEatSeconds)
                : DefaultEatSeconds;
        }

        TMP_Text unitHint = CreateText("UnitHint", popup,
            MenuTimeHint("식사시간"),
            OverlayFontSize(14f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(unitHint.rectTransform, new Vector2(0.08f, 0.80f), new Vector2(0.92f, 0.87f));

        List<Func<int>> totals = CreateMenuTimeList(popup, menuNames, values,
            MinEatSeconds, MaxEatSeconds, new Vector2(0.06f, 0.27f), new Vector2(0.94f, 0.79f));

        TMP_Text compressNote = CreateText("CompressNote", popup,
            $"시간압축은 시간대 창에서 정해요 (지금: {(IsTimeCompressOn() ? "켜짐 · 1분=1초" : "꺼짐 · 실제 시간")})",
            OverlayFontSize(13f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(compressNote.rectTransform, new Vector2(0.08f, 0.17f), new Vector2(0.92f, 0.25f));

        Button cancel = CreateButton("Cancel", popup, "취소",
            WizardSkin.Mute, () => Destroy(overlay.gameObject),
            OverlayFontSize(17f));
        SetRect(cancel.GetComponent<RectTransform>(),
            new Vector2(0.12f, 0.04f), new Vector2(0.43f, 0.14f));

        Button confirm = CreateButton("Confirm", popup, "적용",
            WizardSkin.Blue, () =>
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
                    int seconds = totals[i]();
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
            WizardSkin.Surface);
        SetRect(popup, new Vector2(0.18f, 0.10f), new Vector2(0.82f, 0.90f));

        TMP_Text title = CreateText("Title", popup, "기본 손님수 설정", OverlayFontSize(22f),
            WizardSkin.Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.90f), new Vector2(0.95f, 0.98f));
        CreateLiveGuestLabel(popup, 0.98f);

        TMP_Text modeHint = CreateText("ModeHint", popup, "모드 (하나만 선택)",
            OverlayFontSize(15f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(modeHint.rectTransform, new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.89f));

        TMP_Text baseModeText = null;
        TMP_Text coreModeText = null;
        TMP_Text manualModeText = null;
        TMP_Text salesModeText = null;
        TMP_Text heatwaveText = null;
        Image baseModeImage = null;
        Image coreModeImage = null;
        Image manualModeImage = null;
        Image salesModeImage = null;
        Image heatwaveImage = null;
        TMP_Text[] dayTexts = new TMP_Text[PopulationGuestCorrections.DayOfWeekFlags.Length];
        Image[] dayImages = new Image[PopulationGuestCorrections.DayOfWeekFlags.Length];
        TMP_Text[] regionDayTexts = new TMP_Text[PopulationGuestCorrections.DaejeonDayFlags.Length];
        Image[] regionDayImages = new Image[PopulationGuestCorrections.DaejeonDayFlags.Length];
        RectTransform weekPartPanel = null;
        RectTransform weekdayPanel = null;
        Image weekPartPanelImage = null;
        Image weekdayPanelImage = null;
        Color weekPartFrom = WizardSkin.Surface;
        Color weekPartTo = WizardSkin.Surface;
        float weekPartFade = 1f;
        Color weekdayFrom = WizardSkin.Surface;
        Color weekdayTo = WizardSkin.Surface;
        float weekdayFade = 1f;
        TimeInputPanelHover dayPanelHover = null;
        GameObject coreHintObject = null;
        TMP_Text modeDescriptionText = null;
        RectTransform salesLevelPanel = null;
        TMP_Text[] salesLevelTexts = new TMP_Text[SalesLevelPercents.Length];
        Image[] salesLevelImages = new Image[SalesLevelPercents.Length];
        TMP_Text salesDirectText = null;
        Image salesDirectImage = null;
        string dayMode = UsesWeekdayInput() ? DayInputModeWeekday : DayInputModeWeekPart;
        TMP_Text[] weatherTexts = new TMP_Text[PopulationGuestCorrections.WeatherBaseFlags.Length];
        Image[] weatherImages = new Image[PopulationGuestCorrections.WeatherBaseFlags.Length];

        void RefreshVisuals()
        {
            bool isBase = mode == PopulationGuestCalculator.SourceModeBase;
            bool isCore = mode == PopulationGuestCalculator.SourceModeCore;
            bool isManual = mode == PopulationGuestCalculator.SourceModeManual;
            bool isSales = mode == PopulationGuestCalculator.SourceModeSales;
            dayMode = isSales ? DayInputModeWeekday : DayInputModeWeekPart;
            bool heatwave = corrections.Contains(PopulationGuestCorrections.WeatherHeatwaveFlag);

            baseModeText.text = (isBase ? "* " : string.Empty) + "기본";
            baseModeImage.color = isBase
                ? WizardSkin.Blue
                : WizardSkin.Option;

            coreModeText.text = (isCore ? "* " : string.Empty) + "핵심고객층";
            coreModeImage.color = isCore
                ? WizardSkin.Blue
                : WizardSkin.Option;

            manualModeText.text = (isManual ? "* " : string.Empty) + "직접선택";
            manualModeImage.color = isManual
                ? WizardSkin.Blue
                : WizardSkin.Option;

            salesModeText.text = (isSales ? "* " : string.Empty) + "매출기반";
            salesModeImage.color = isSales
                ? WizardSkin.Blue
                : WizardSkin.Option;

            // 매출기반은 평일·주말 대신 가게 수준과 요일을, 나머지 모드는 평일·주말만 보여 준다.
            weekPartPanel.gameObject.SetActive(!isSales);
            weekdayPanel.gameObject.SetActive(isSales);
            coreHintObject.SetActive(!isSales);
            modeDescriptionText.text = isCore ? CoreModeDescription
                : isManual ? ManualModeDescription
                : BaseModeDescription;
            salesLevelPanel.gameObject.SetActive(isSales);
            bool useDirectTeams = UsesSalesDirectTeams();
            int levelPercent = GetSalesLevelPercent();
            for (int i = 0; i < SalesLevelPercents.Length; i++)
            {
                bool selected = !useDirectTeams && levelPercent == SalesLevelPercents[i];
                salesLevelTexts[i].text = (selected ? "* " : string.Empty) +
                    $"{SalesLevelLabels[i]} {SalesLevelPercents[i]}%";
                salesLevelImages[i].color = selected ? WizardSkin.Blue : WizardSkin.Option;
            }
            salesDirectText.text = (useDirectTeams ? "* " : string.Empty) + "직접 입력";
            salesDirectImage.color = useDirectTeams ? WizardSkin.Blue : WizardSkin.Option;

            bool weekPart = dayMode != DayInputModeWeekday;

            for (int i = 0; i < PopulationGuestCorrections.DayOfWeekFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.DayOfWeekFlags[i];
                bool selected = weekPart && corrections.Contains(flag);
                string label = PopulationGuestCorrections.GetDayOfWeekLabel(flag);
                dayTexts[i].text = (selected ? "* " : string.Empty) + label;
                dayImages[i].color = selected
                    ? WizardSkin.Blue
                    : WizardSkin.Option;
            }

            for (int i = 0; i < PopulationGuestCorrections.DaejeonDayFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.DaejeonDayFlags[i];
                bool selected = !weekPart && corrections.Contains(flag);
                string label = PopulationGuestCorrections.GetDaejeonDayLabel(flag);
                if (regionDayTexts[i] == null) continue;
                regionDayTexts[i].text = (selected ? "* " : string.Empty) + label;
                regionDayImages[i].color = selected
                    ? WizardSkin.Blue
                    : WizardSkin.Option;
            }

            for (int i = 0; i < PopulationGuestCorrections.WeatherBaseFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.WeatherBaseFlags[i];
                bool selected = corrections.Contains(flag);
                string label = PopulationGuestCorrections.GetWeatherLabel(flag);
                weatherTexts[i].text = (selected ? "* " : string.Empty) + label;
                weatherImages[i].color = selected
                    ? WizardSkin.Blue
                    : WizardSkin.Option;
            }

            heatwaveText.text = (heatwave ? "* " : string.Empty) + "폭염";
            heatwaveImage.color = heatwave
                ? WizardSkin.Blue
                : WizardSkin.Option;

            PaintDayPanels(true);
            UpdatePopulationCalculation();
            valueText.text = FormatBaseGuestValueLabel() + "  ▼";
        }

        void PaintDayPanels(bool snap = false)
        {
            if (weekPartPanelImage == null || weekdayPanelImage == null)
                return;

            bool weekPart = dayMode != DayInputModeWeekday;
            bool weekPartHot = dayPanelHover != null && dayPanelHover.SlotsHot;
            bool weekdayHot = dayPanelHover != null && dayPanelHover.RangeHot;
            Color surface = WizardSkin.Surface;
            Color hover = new Color(surface.r * 0.94f, surface.g * 0.96f, surface.b, surface.a);
            MoveDayPanelColor(weekPartPanelImage, ref weekPartFrom, ref weekPartTo, ref weekPartFade,
                weekPart ? WizardSkin.Field : weekPartHot ? hover : surface, snap);
            MoveDayPanelColor(weekdayPanelImage, ref weekdayFrom, ref weekdayTo, ref weekdayFade,
                !weekPart ? WizardSkin.Field : weekdayHot ? hover : surface, snap);
            if (weekPart) WizardSkin.SoftShadow(weekPartPanel.gameObject, 0.32f, 4f);
            else WizardSkin.NoEffects(weekPartPanel.gameObject);
            if (!weekPart) WizardSkin.SoftShadow(weekdayPanel.gameObject, 0.32f, 4f);
            else WizardSkin.NoEffects(weekdayPanel.gameObject);
        }

        void MoveDayPanelColor(Image image, ref Color from, ref Color to, ref float fade, Color target, bool snap)
        {
            if (image == null) return;
            if (snap)
            {
                image.color = target;
                from = target;
                to = target;
                fade = 1f;
                return;
            }
            if (to == target) return;
            from = image.color;
            to = target;
            fade = 0f;
        }

        void TickDayPanels()
        {
            AdvanceDayPanelColor(weekPartPanelImage, weekPartFrom, weekPartTo, ref weekPartFade);
            AdvanceDayPanelColor(weekdayPanelImage, weekdayFrom, weekdayTo, ref weekdayFade);
        }

        static void AdvanceDayPanelColor(Image image, Color from, Color to, ref float fade)
        {
            if (image == null || fade >= 1f) return;
            fade += Time.unscaledDeltaTime / 0.08f;
            image.color = Color.Lerp(from, to, Mathf.Clamp01(fade));
        }

        void Persist()
        {
            PlayerPrefs.SetString(GuestSourceModeKey, mode);
            PlayerPrefs.SetString(DayInputModeKey,
                mode == PopulationGuestCalculator.SourceModeSales
                    ? DayInputModeWeekday
                    : DayInputModeWeekPart);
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
            WizardSkin.Option, () =>
            {
                mode = PopulationGuestCalculator.SourceModeBase;
                Persist();
            }, OverlayFontSize(17f));
        SetRect(baseModeButton.GetComponent<RectTransform>(),
            new Vector2(0.08f, 0.74f), new Vector2(0.28f, 0.83f));
        baseModeText = baseModeButton.GetComponentInChildren<TMP_Text>();
        baseModeImage = baseModeButton.GetComponent<Image>();

        Button coreModeButton = CreateButton("Mode_Core", popup, "핵심고객층",
            WizardSkin.Option, () =>
            {
                mode = PopulationGuestCalculator.SourceModeCore;
                Persist();
            }, OverlayFontSize(16f));
        SetRect(coreModeButton.GetComponent<RectTransform>(),
            new Vector2(0.293f, 0.74f), new Vector2(0.493f, 0.83f));
        coreModeText = coreModeButton.GetComponentInChildren<TMP_Text>();
        coreModeImage = coreModeButton.GetComponent<Image>();

        Button manualModeButton = CreateButton("Mode_Manual", popup, "직접선택",
            WizardSkin.Option, () =>
            {
                mode = PopulationGuestCalculator.SourceModeManual;
                PlayerPrefs.SetString(GuestSourceModeKey, mode);
                SaveGuestCorrectionFlags(corrections);
                BlockEditorProjectStorage.ScheduleAutoSave();
                Destroy(overlay.gameObject);
                ShowDirectGuestCountInput(valueText);
            }, OverlayFontSize(17f));
        SetRect(manualModeButton.GetComponent<RectTransform>(),
            new Vector2(0.507f, 0.74f), new Vector2(0.707f, 0.83f));
        manualModeText = manualModeButton.GetComponentInChildren<TMP_Text>();
        manualModeImage = manualModeButton.GetComponent<Image>();

        Button salesModeButton = CreateButton("Mode_Sales", popup, "매출기반",
            WizardSkin.Option, () =>
            {
                mode = PopulationGuestCalculator.SourceModeSales;
                Persist();
            }, OverlayFontSize(17f));
        SetRect(salesModeButton.GetComponent<RectTransform>(),
            new Vector2(0.72f, 0.74f), new Vector2(0.92f, 0.83f));
        salesModeText = salesModeButton.GetComponentInChildren<TMP_Text>();
        salesModeImage = salesModeButton.GetComponent<Image>();

        // 고른 모드의 설명. 매출기반은 가게 수준 칸 제목 줄에 설명이 뜬다.
        TMP_Text coreHint = CreateText("CoreHint", popup, BaseModeDescription,
            OverlayFontSize(13f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(coreHint.rectTransform,
            new Vector2(0.08f, 0.68f), new Vector2(0.92f, 0.73f));
        coreHintObject = coreHint.gameObject;
        modeDescriptionText = coreHint;

        salesLevelPanel = CreatePanel("SalesLevelPanel", popup, WizardSkin.Field);
        SetRect(salesLevelPanel, new Vector2(0.06f, 0.545f), new Vector2(0.94f, 0.73f));
        WizardSkin.MakeRounded(salesLevelPanel.GetComponent<Image>(), 10);

        TMP_Text salesLevelHint = CreateText("SalesLevelHint", salesLevelPanel,
            SalesModeDescription,
            OverlayFontSize(14f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(salesLevelHint.rectTransform, new Vector2(0.04f, 0.74f), new Vector2(0.96f, 0.97f));

        for (int i = 0; i < SalesLevelPercents.Length; i++)
        {
            int percent = SalesLevelPercents[i];
            Button levelButton = CreateButton("SalesLevel_" + percent, salesLevelPanel,
                SalesLevelLabels[i], WizardSkin.Option, () =>
                {
                    PlayerPrefs.SetInt(SalesLevelPercentKey, percent);
                    PlayerPrefs.SetInt(SalesUseDirectTeamsKey, 0);
                    Persist();
                }, OverlayFontSize(15f));
            float left = 0.04f + i * 0.31f;
            SetRect(levelButton.GetComponent<RectTransform>(),
                new Vector2(left, 0.40f), new Vector2(left + 0.30f, 0.72f));
            salesLevelTexts[i] = levelButton.GetComponentInChildren<TMP_Text>();
            salesLevelImages[i] = levelButton.GetComponent<Image>();
        }

        RectTransform salesDirectBox = CreatePanel("SalesDirectInput", salesLevelPanel, WizardSkin.Surface);
        SetRect(salesDirectBox, new Vector2(0.35f, 0.06f), new Vector2(0.86f, 0.36f));
        TMP_Text salesDirectValue = CreateText("Text", salesDirectBox, string.Empty,
            OverlayFontSize(16f), new Color32(40, 40, 45, 255),
            TextAlignmentOptions.Center, FontStyles.Normal);
        TMP_InputField salesDirectInput = ConfigureWizardNumericInput(
            salesDirectBox,
            salesDirectValue as TextMeshProUGUI,
            GetSalesDirectTeams().ToString(),
            TMP_InputField.ContentType.IntegerNumber);
        // 포커스를 빼기 전에도 입력하는 대로 팀 수에 반영한다.
        salesDirectInput.onValueChanged.AddListener(text =>
        {
            int saved = GetSalesDirectTeams();
            int entered = Mathf.Clamp(ParseNumber(text, saved), MinimumSalesTeams,
                PopulationGuestCalculator.ManualGuestsUpperBound);
            if (entered == saved)
                return;
            PlayerPrefs.SetInt(SalesDirectTeamsKey, entered);
            PlayerPrefs.SetInt(SalesUseDirectTeamsKey, 1);
            Persist();
        });
        salesDirectInput.onEndEdit.AddListener(_ =>
            salesDirectInput.SetTextWithoutNotify(GetSalesDirectTeams().ToString()));

        TMP_Text salesDirectUnit = CreateText("Unit", salesLevelPanel, "팀",
            OverlayFontSize(15f), WizardSkin.InkSub,
            TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(salesDirectUnit.rectTransform, new Vector2(0.87f, 0.06f), new Vector2(0.96f, 0.36f));

        Button salesDirectButton = CreateButton("SalesDirect", salesLevelPanel, "직접 입력",
            WizardSkin.Option, () =>
            {
                if (!UsesSalesDirectTeams() && TryCalculateSalesTeams(out int currentTeams))
                {
                    PlayerPrefs.SetInt(SalesDirectTeamsKey, currentTeams);
                    salesDirectInput.SetTextWithoutNotify(currentTeams.ToString());
                }
                PlayerPrefs.SetInt(SalesUseDirectTeamsKey, 1);
                Persist();
                salesDirectInput.ActivateInputField();
            }, OverlayFontSize(15f));
        SetRect(salesDirectButton.GetComponent<RectTransform>(),
            new Vector2(0.04f, 0.06f), new Vector2(0.34f, 0.36f));
        salesDirectText = salesDirectButton.GetComponentInChildren<TMP_Text>();
        salesDirectImage = salesDirectButton.GetComponent<Image>();

        // 평일·주말은 매출기반이 아닐 때만 보인다. 모드 설명과 날씨 사이 가운데에 두고,
        // 버튼 높이는 모드 버튼(0.09)과 맞춘다.
        weekPartPanel = CreatePanel("WeekPartPanel", popup, WizardSkin.Surface);
        SetRect(weekPartPanel, new Vector2(0.06f, 0.455f), new Vector2(0.94f, 0.615f));
        weekPartPanelImage = weekPartPanel.GetComponent<Image>();
        WizardSkin.MakeRounded(weekPartPanelImage, 10);
        WizardSkin.NoEffects(weekPartPanel.gameObject);

        weekdayPanel = CreatePanel("WeekdayPanel", popup, WizardSkin.Surface);
        SetRect(weekdayPanel, new Vector2(0.06f, 0.40f), new Vector2(0.94f, 0.53f));
        weekdayPanelImage = weekdayPanel.GetComponent<Image>();
        WizardSkin.MakeRounded(weekdayPanelImage, 10);
        WizardSkin.NoEffects(weekdayPanel.gameObject);

        TMP_Text weekPartHint = CreateText("WeekPartHint", weekPartPanel,
            "평일·주말",
            OverlayFontSize(14f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(weekPartHint.rectTransform,
            new Vector2(0.04f, 0.68f), new Vector2(0.96f, 0.97f));

        string[] dayFlags = PopulationGuestCorrections.DayOfWeekFlags;
        Vector2[] dayRects =
        {
            new Vector2(0.04f, 0.08f), new Vector2(0.49f, 0.64f),
            new Vector2(0.51f, 0.08f), new Vector2(0.96f, 0.64f)
        };
        for (int i = 0; i < dayFlags.Length; i++)
        {
            string flag = dayFlags[i];
            string label = PopulationGuestCorrections.GetDayOfWeekLabel(flag);
            Button dayButton = CreateButton("Day_" + flag, weekPartPanel, label,
                WizardSkin.Option,
                () => ToggleExclusiveFlag(flag, PopulationGuestCorrections.DayOfWeekFlags),
                OverlayFontSize(16f));
            SetRect(dayButton.GetComponent<RectTransform>(),
                dayRects[i * 2], dayRects[i * 2 + 1]);
            dayTexts[i] = dayButton.GetComponentInChildren<TMP_Text>();
            dayImages[i] = dayButton.GetComponent<Image>();
        }

        TMP_Text regionDayHint = CreateText("RegionDayHint", weekdayPanel, "요일",
            OverlayFontSize(14f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(regionDayHint.rectTransform,
            new Vector2(0.04f, 0.62f), new Vector2(0.96f, 0.92f));

        string[] regionDayFlags = PopulationGuestCorrections.DaejeonDayFlags;
        const float regionDayLeft = 0.04f;
        const float regionDayRight = 0.96f;
        const float regionDayGap = 0.008f;
        float regionDayWidth = (regionDayRight - regionDayLeft - regionDayGap * (regionDayFlags.Length - 1))
            / regionDayFlags.Length;
        for (int i = 0; i < regionDayFlags.Length; i++)
        {
            string flag = regionDayFlags[i];
            string label = PopulationGuestCorrections.GetDaejeonDayLabel(flag);
            float x = regionDayLeft + i * (regionDayWidth + regionDayGap);
            Button regionDayButton = CreateButton("RegionDay_" + flag, weekdayPanel, label,
                WizardSkin.Option, null, OverlayFontSize(15f));
            SetRect(regionDayButton.GetComponent<RectTransform>(),
                new Vector2(x, 0.12f), new Vector2(x + regionDayWidth, 0.55f));
            regionDayTexts[i] = regionDayButton.GetComponentInChildren<TMP_Text>();
            regionDayImages[i] = regionDayButton.GetComponent<Image>();
            regionDayButton.onClick.AddListener(() =>
                ToggleExclusiveFlag(flag, PopulationGuestCorrections.DaejeonDayFlags));
        }

        dayPanelHover = popup.gameObject.AddComponent<TimeInputPanelHover>();
        dayPanelHover.Slots = weekPartPanel;
        dayPanelHover.Range = weekdayPanel;
        dayPanelHover.Refresh = () => PaintDayPanels();
        dayPanelHover.Tick = TickDayPanels;

        TMP_Text weatherHint = CreateText("WeatherHint", popup,
            "날씨 (하나만 · 폭염은 폭설 제외 병행)",
            OverlayFontSize(13f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(weatherHint.rectTransform,
            new Vector2(0.08f, 0.345f), new Vector2(0.92f, 0.39f));

        string[] weatherFlags = PopulationGuestCorrections.WeatherBaseFlags;
        const float weatherBottom = 0.26f;
        const float weatherTop = 0.33f;
        const float weatherLeft = 0.08f;
        const float weatherGroupRight = 0.74f;
        const float weatherGap = 0.01f;
        float weatherWidth = (weatherGroupRight - weatherLeft - weatherGap * (weatherFlags.Length - 1))
            / weatherFlags.Length;
        for (int i = 0; i < weatherFlags.Length; i++)
        {
            string flag = weatherFlags[i];
            string label = PopulationGuestCorrections.GetWeatherLabel(flag);
            float x = weatherLeft + i * (weatherWidth + weatherGap);
            Button weatherButton = CreateButton("Weather_" + flag, popup, label,
                WizardSkin.Option,
                () => ToggleWeatherBaseFlag(flag),
                OverlayFontSize(15f));
            SetRect(weatherButton.GetComponent<RectTransform>(),
                new Vector2(x, weatherBottom), new Vector2(x + weatherWidth, weatherTop));
            weatherTexts[i] = weatherButton.GetComponentInChildren<TMP_Text>();
            weatherImages[i] = weatherButton.GetComponent<Image>();
        }

        RectTransform weatherDivider = CreatePanel("WeatherDivider", popup, WizardSkin.Line);
        SetRect(weatherDivider, new Vector2(0.755f, 0.275f), new Vector2(0.762f, 0.315f));
        weatherDivider.GetComponent<Image>().raycastTarget = false;

        Button heatwaveButton = CreateButton("Weather_Heatwave", popup, "폭염",
            WizardSkin.Option, ToggleHeatwaveFlag, OverlayFontSize(15f));
        SetRect(heatwaveButton.GetComponent<RectTransform>(),
            new Vector2(0.78f, weatherBottom), new Vector2(0.92f, weatherTop));
        heatwaveText = heatwaveButton.GetComponentInChildren<TMP_Text>();
        heatwaveImage = heatwaveButton.GetComponent<Image>();

        Button close = CreateButton("Close", popup, "확인",
            WizardSkin.Blue, () =>
            {
                Destroy(overlay.gameObject);
                if (currentStep == 0) RefreshCurrentStep();
            },
            OverlayFontSize(18f));
        SetRect(close.GetComponent<RectTransform>(),
            new Vector2(0.30f, 0.15f), new Vector2(0.70f, 0.23f));

        // mode hint was set earlier at high Y — keep title/modeHint as originally placed
        SetRect(modeHint.rectTransform, new Vector2(0.08f, 0.84f), new Vector2(0.92f, 0.89f));

        // 확인 버튼 아래 빈 공간을 줄인다. 내용은 화면에서 같은 크기로 두고 창 아래쪽만 잘라 낸다.
        TrimPopupBottom(popup, 0.115f);

        RefreshVisuals();
    }

    /// <summary>
    /// 창 아래쪽 <paramref name="cut"/> 비율만큼을 잘라 냅니다. 안의 요소는 화면에서 크기와 간격이
    /// 그대로이고, 줄어든 창은 세로 가운데에 다시 놓입니다.
    /// </summary>
    private static void TrimPopupBottom(RectTransform popup, float cut)
    {
        float keep = 1f - cut;
        foreach (Transform child in popup)
        {
            if (!(child is RectTransform rect)) continue;
            rect.anchorMin = new Vector2(rect.anchorMin.x, (rect.anchorMin.y - cut) / keep);
            rect.anchorMax = new Vector2(rect.anchorMax.x, (rect.anchorMax.y - cut) / keep);
        }

        float height = (popup.anchorMax.y - popup.anchorMin.y) * keep;
        float center = (popup.anchorMin.y + popup.anchorMax.y) * 0.5f;
        popup.anchorMin = new Vector2(popup.anchorMin.x, center - height * 0.5f);
        popup.anchorMax = new Vector2(popup.anchorMax.x, center + height * 0.5f);
    }

    private void ShowDirectGuestCountInput(TMP_Text valueText)
    {
        int fallback = PlayerPrefs.GetInt(BaseGuestCountKey,
            PopulationGuestCalculator.ManualGuestsLowerBound);
        int current = Mathf.Clamp(
            PlayerPrefs.GetInt(ManualGuestCountKey, fallback),
            PopulationGuestCalculator.ManualGuestsLowerBound,
            PopulationGuestCalculator.ManualGuestsUpperBound);

        RectTransform overlay = CreatePanel(GuestCountInputOverlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.75f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("GuestCountInputPopup", overlay,
            WizardSkin.Surface);
        SetRect(popup, new Vector2(0.24f, 0.28f), new Vector2(0.76f, 0.72f));

        TMP_Text title = CreateText("Title", popup,
            $"손님수 직접 입력 ({PopulationGuestCalculator.ManualGuestsLowerBound}~{PopulationGuestCalculator.ManualGuestsUpperBound}명)",
            OverlayFontSize(20f), WizardSkin.Ink,
            TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.06f, 0.72f), new Vector2(0.94f, 0.92f));
        CreateLiveGuestLabel(popup, 0.98f);

        RectTransform inputBox = CreatePanel("Input", popup,
            WizardSkin.Field);
        SetRect(inputBox, new Vector2(0.18f, 0.42f), new Vector2(0.82f, 0.66f));
        TMP_Text inputText = CreateText("Text", inputBox, current.ToString(),
            OverlayFontSize(22f), new Color32(40, 40, 45, 255),
            TextAlignmentOptions.Center, FontStyles.Normal);
        TMP_InputField input = ConfigureWizardNumericInput(
            inputBox,
            inputText as TextMeshProUGUI,
            current.ToString(),
            TMP_InputField.ContentType.IntegerNumber);
        // 입력하는 동안 적용될 인원을 미리 보여 준다.
        void PreviewManualGuests(string text)
        {
            // 자동 저장이 저장된 값으로 덮어쓰지 않도록 입력 중인 값을 따로 기억한다.
            manualGuestPreview = Mathf.Clamp(ParseNumber(text, current),
                PopulationGuestCalculator.ManualGuestsLowerBound,
                PopulationGuestCalculator.ManualGuestsUpperBound);
            RefreshLiveGuestLabel();
        }
        input.onValueChanged.AddListener(PreviewManualGuests);
        PreviewManualGuests(current.ToString());

        Button cancel = CreateButton("Cancel", popup, "취소",
            WizardSkin.Mute, () =>
            {
                Destroy(overlay.gameObject);
                ShowBaseGuestSourcePanel(valueText);
            }, OverlayFontSize(18f));
        SetRect(cancel.GetComponent<RectTransform>(),
            new Vector2(0.12f, 0.10f), new Vector2(0.43f, 0.30f));

        Button confirm = CreateButton("Confirm", popup, "적용",
            WizardSkin.Blue, () =>
            {
                int guests = Mathf.Clamp(
                    ParseNumber(input.text, current),
                    PopulationGuestCalculator.ManualGuestsLowerBound,
                    PopulationGuestCalculator.ManualGuestsUpperBound);
                PlayerPrefs.SetString(GuestSourceModeKey,
                    PopulationGuestCalculator.SourceModeManual);
                PlayerPrefs.SetInt(ManualGuestCountKey, guests);
                manualGuestPreview = -1;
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
            mode != PopulationGuestCalculator.SourceModeManual &&
            mode != PopulationGuestCalculator.SourceModeSales)
            return PopulationGuestCalculator.SourceModeBase;
        return mode;
    }

    public static string FormatTimeSlotLabel()
    {
        EnsureDefaultTimeSlotFlag();
        if (UsesHourRangeInput())
        {
            if (!TryGetSavedHourRange(out int openQuarter, out int closeQuarter))
            {
                openQuarter = DefaultOpenQuarter;
                closeQuarter = DefaultCloseQuarter;
            }
            return FormatHourRange(openQuarter, closeQuarter);
        }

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

    /// <summary>운영시간은 매출기반 모드에서만 쓰고, 명 단위 모드는 시간대 버튼 배율만 씁니다.</summary>
    private static bool UsesHourRangeInput()
    {
        return GetGuestSourceMode() == PopulationGuestCalculator.SourceModeSales &&
               PlayerPrefs.GetString(TimeInputModeKey, TimeInputModeRange) != TimeInputModeSlots;
    }

    /// <summary>요일은 매출기반 모드에서만 쓰고, 나머지 모드는 평일·주말만 씁니다.</summary>
    private static bool UsesWeekdayInput()
    {
        return GetGuestSourceMode() == PopulationGuestCalculator.SourceModeSales;
    }

    public static void ApplyTimeInputMode(HashSet<string> flags)
    {
        if (flags == null || !UsesHourRangeInput()) return;
        for (int i = 0; i < PopulationGuestCorrections.TimeSlotFlags.Length; i++)
            flags.Remove(PopulationGuestCorrections.TimeSlotFlags[i]);
    }

    public static void ApplyDayInputMode(HashSet<string> flags)
    {
        if (flags == null) return;
        string[] unused = UsesWeekdayInput()
            ? PopulationGuestCorrections.DayOfWeekFlags
            : PopulationGuestCorrections.DaejeonDayFlags;
        for (int i = 0; i < unused.Length; i++)
            flags.Remove(unused[i]);
    }

    private static bool TryGetSavedHourRange(out int openQuarter, out int closeQuarter)
    {
        openQuarter = PlayerPrefs.GetInt(DaejeonOpenQuarterKey, -1);
        closeQuarter = PlayerPrefs.GetInt(DaejeonCloseQuarterKey, -1);
        return IsHourQuarter(openQuarter) && IsHourQuarter(closeQuarter) && openQuarter != closeQuarter;
    }

    private static bool IsHourQuarter(int quarter)
    {
        return quarter >= 0 && quarter < HourQuarterCount;
    }

    private static int SeparateHourQuarter(int moving, int other, int previous)
    {
        if (moving != other) return moving;
        int direction = moving > previous ? 1 : moving < previous ? -1 : 1;
        int pushed = moving + direction;
        if (pushed < 0 || pushed >= HourQuarterCount)
            pushed = moving - direction;
        return Mathf.Clamp(pushed, 0, HourQuarterCount - 1);
    }

    private static string FormatHourQuarter(int quarter)
    {
        int hour = quarter / 4;
        int minute = (quarter % 4) * 15;
        return hour.ToString("00") + ":" + minute.ToString("00");
    }

    private static string FormatHourRange(int openQuarter, int closeQuarter)
    {
        return FormatHourQuarter(openQuarter) + "–" + FormatHourQuarter(closeQuarter);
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
            WizardSkin.Surface);
        // 시간압축 버튼과 설명 줄이 있어 창을 위아래로 늘린다.
        SetRect(popup, new Vector2(0.22f, 0.12f), new Vector2(0.78f, 0.88f));

        TMP_Text title = CreateText("Title", popup, "시간대 선택", OverlayFontSize(22f),
            WizardSkin.Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.90f), new Vector2(0.95f, 0.98f));
        CreateLiveGuestLabel(popup, 0.98f);

        string inputMode = UsesHourRangeInput() ? TimeInputModeRange : TimeInputModeSlots;
        bool rangeLocked = GetGuestSourceMode() != PopulationGuestCalculator.SourceModeSales;
        bool hourFlashing = false;
        TimeInputPanelHover panelHover = null;
        Color slotsFrom = WizardSkin.Surface;
        Color slotsTo = WizardSkin.Surface;
        float slotsFade = 1f;
        Color rangeFrom = WizardSkin.Surface;
        Color rangeTo = WizardSkin.Surface;
        float rangeFade = 1f;

        RectTransform slotsPanel = CreatePanel("SlotsPanel", popup, WizardSkin.Surface);
        SetRect(slotsPanel, new Vector2(0.06f, 0.55f), new Vector2(0.94f, 0.88f));
        Image slotsImage = slotsPanel.GetComponent<Image>();
        WizardSkin.MakeRounded(slotsImage, 10);
        WizardSkin.NoEffects(slotsPanel.gameObject);

        RectTransform rangePanel = CreatePanel("RangePanel", popup, WizardSkin.Surface);
        SetRect(rangePanel, new Vector2(0.06f, 0.31f), new Vector2(0.94f, 0.53f));
        Image rangeImage = rangePanel.GetComponent<Image>();
        WizardSkin.MakeRounded(rangeImage, 10);
        WizardSkin.NoEffects(rangePanel.gameObject);

        TMP_Text hint = CreateText("Hint", slotsPanel,
            rangeLocked
                ? "종일은 단독 · 최대 3개 · 손님 수 배율로 적용돼요"
                : "종일은 단독 · 아침/점심/저녁/심야는 최대 3개",
            OverlayFontSize(14f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(hint.rectTransform, new Vector2(0.06f, 0.78f), new Vector2(0.94f, 0.96f));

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
                ? WizardSkin.Blue
                : WizardSkin.Option;

            for (int i = 0; i < PopulationGuestCorrections.TimePartialFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.TimePartialFlags[i];
                bool on = !isAll && flags.Contains(flag);
                Button button = partialButtons[flag];
                button.GetComponentInChildren<TMP_Text>().text =
                    (on ? "* " : string.Empty) +
                    PopulationGuestCorrections.GetTimeSlotLabel(flag);
                button.GetComponent<Image>().color = on
                    ? WizardSkin.Blue
                    : WizardSkin.Option;
            }
        }

        void ClearTimeFlags()
        {
            for (int i = 0; i < PopulationGuestCorrections.TimeSlotFlags.Length; i++)
                flags.Remove(PopulationGuestCorrections.TimeSlotFlags[i]);
        }

        allDayButton = CreateButton("Time_All", slotsPanel, "종일",
            WizardSkin.Option, () =>
            {
                ClearTimeFlags();
                flags.Add(PopulationGuestCorrections.TimeAllFlag);
                SelectSlots();
                PersistAndRefresh();
            }, OverlayFontSize(17f));
        SetRect(allDayButton.GetComponent<RectTransform>(),
            new Vector2(0.06f, 0.50f), new Vector2(0.94f, 0.74f));

        string[] partialFlags = PopulationGuestCorrections.TimePartialFlags;
        const float partialLeft = 0.06f;
        const float partialRight = 0.94f;
        const float partialGap = 0.012f;
        const float partialBottom = 0.10f;
        const float partialTop = 0.44f;
        float partialWidth = (partialRight - partialLeft - partialGap * (partialFlags.Length - 1))
            / partialFlags.Length;
        for (int i = 0; i < partialFlags.Length; i++)
        {
            string flag = partialFlags[i];
            string label = PopulationGuestCorrections.GetTimeSlotLabel(flag);
            float x = partialLeft + i * (partialWidth + partialGap);
            Button option = CreateButton("Time_" + flag, slotsPanel, label,
                WizardSkin.Option, () =>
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
                    SelectSlots();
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
                new Vector2(x, partialBottom), new Vector2(x + partialWidth, partialTop));
            partialButtons[flag] = option;
        }

        int openQuarter = DefaultOpenQuarter;
        int closeQuarter = DefaultCloseQuarter;
        if (TryGetSavedHourRange(out int savedOpen, out int savedClose))
        {
            openQuarter = savedOpen;
            closeQuarter = savedClose;
        }

        TMP_Text hourHint = CreateText("HourHint", rangePanel,
            rangeLocked ? "운영시간 (매출기반 모드에서만 선택)" : "운영시간 (15분 단위)",
            OverlayFontSize(14f), WizardSkin.InkSub,
            TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetRect(hourHint.rectTransform, new Vector2(0.06f, 0.68f), new Vector2(0.94f, 0.92f));

        TMP_Text hourRangeText = CreateText("HourRange", rangePanel,
            FormatHourRange(openQuarter, closeQuarter),
            OverlayFontSize(16f), WizardSkin.Ink,
            TextAlignmentOptions.Center, FontStyles.Bold);
        SetRect(hourRangeText.rectTransform, new Vector2(0.06f, 0.38f), new Vector2(0.94f, 0.64f));

        RectTransform hourRow = CreateRect("HourTrack", rangePanel);
        hourRow.anchorMin = new Vector2(0.06f, 0.28f);
        hourRow.anchorMax = new Vector2(0.94f, 0.28f);
        hourRow.pivot = new Vector2(0.5f, 0.5f);
        hourRow.sizeDelta = new Vector2(0f, 28f);
        hourRow.anchoredPosition = Vector2.zero;

        Image hourTrackImage = CreateHourGraphic(hourRow, "Background", WizardSkin.Field, 6);
        Stretch(hourTrackImage.rectTransform, 0f, 0f, 8f, 8f);
        hourTrackImage.raycastTarget = false;

        RectTransform hourFillArea = CreateRect("Fill Area", hourRow);
        Stretch(hourFillArea, 0f, 0f, 8f, 8f);
        Image hourFillEarly = CreateHourFill(hourFillArea, "FillEarly");
        Image hourFillLate = CreateHourFill(hourFillArea, "FillLate");

        RectTransform hourHandleArea = CreateRect("Handle Slide Area", hourRow);
        Stretch(hourHandleArea, 0f, 0f, 0f, 0f);
        RectTransform openHandle = CreateHourHandle(hourHandleArea, "OpenHandle");
        RectTransform closeHandle = CreateHourHandle(hourHandleArea, "CloseHandle");
        bool hourMoved = false;

        void PaintHourRange()
        {
            hourRangeText.text = FormatHourRange(openQuarter, closeQuarter);
            Color hourFillColor = rangeLocked ? WizardSkin.Option : WizardSkin.Blue;
            hourFillEarly.color = hourFillColor;
            hourFillLate.color = hourFillColor;
            if (openQuarter < closeQuarter)
            {
                PlaceHourSpan(hourFillEarly.rectTransform,
                    openQuarter / (float)HourQuarterCount, closeQuarter / (float)HourQuarterCount);
                hourFillLate.gameObject.SetActive(false);
            }
            else
            {
                PlaceHourSpan(hourFillEarly.rectTransform,
                    openQuarter / (float)HourQuarterCount, 1f);
                PlaceHourSpan(hourFillLate.rectTransform,
                    0f, closeQuarter / (float)HourQuarterCount);
            }

            PlaceHourHandle(openHandle, openQuarter);
            PlaceHourHandle(closeHandle, closeQuarter);
        }

        void PaintModePanels(bool snap = false)
        {
            bool slotsSelected = inputMode == TimeInputModeSlots;
            bool rangeSelected = inputMode == TimeInputModeRange;
            bool slotsHot = panelHover != null && panelHover.SlotsHot;
            bool rangeHot = panelHover != null && panelHover.RangeHot;
            Color surface = WizardSkin.Surface;
            Color hover = new Color(surface.r * 0.94f, surface.g * 0.96f, surface.b, surface.a);
            MovePanelColor(slotsImage, ref slotsFrom, ref slotsTo, ref slotsFade,
                slotsSelected ? WizardSkin.Field : slotsHot ? hover : surface, snap);
            if (!hourFlashing)
            {
                MovePanelColor(rangeImage, ref rangeFrom, ref rangeTo, ref rangeFade,
                    rangeSelected ? WizardSkin.Field : rangeHot && !rangeLocked ? hover : surface, snap);
            }
            if (slotsSelected) WizardSkin.SoftShadow(slotsPanel.gameObject, 0.32f, 4f);
            else WizardSkin.NoEffects(slotsPanel.gameObject);
            if (rangeSelected) WizardSkin.SoftShadow(rangePanel.gameObject, 0.32f, 4f);
            else WizardSkin.NoEffects(rangePanel.gameObject);
        }

        void MovePanelColor(Image image, ref Color from, ref Color to, ref float fade, Color target, bool snap)
        {
            if (image == null) return;
            if (snap)
            {
                image.color = target;
                from = target;
                to = target;
                fade = 1f;
                return;
            }
            if (to == target) return;
            from = image.color;
            to = target;
            fade = 0f;
        }

        void TickPanelColors()
        {
            AdvancePanelColor(slotsImage, slotsFrom, slotsTo, ref slotsFade);
            if (!hourFlashing)
                AdvancePanelColor(rangeImage, rangeFrom, rangeTo, ref rangeFade);
        }

        void RejectRangePanel()
        {
            if (hourFlashing) return;
            hourFlashing = true;
            StartCoroutine(FlashRangePanel());
        }

        IEnumerator FlashRangePanel()
        {
            rangeImage.color = WizardSkin.Red;
            yield return new WaitForSecondsRealtime(0.18f);
            hourFlashing = false;
            if (rangePanel != null)
                PaintModePanels(true);
        }

        static void AdvancePanelColor(Image image, Color from, Color to, ref float fade)
        {
            if (image == null || fade >= 1f) return;
            fade += Time.unscaledDeltaTime / 0.08f;
            image.color = Color.Lerp(from, to, Mathf.Clamp01(fade));
        }

        void RememberInputMode()
        {
            PlayerPrefs.SetString(TimeInputModeKey, inputMode);
            BlockEditorProjectStorage.ScheduleAutoSave();
            PaintModePanels();
            UpdatePopulationCalculation();
            valueText.text = FormatTimeSlotLabel() + "  ▼";
        }

        void SelectSlots()
        {
            inputMode = TimeInputModeSlots;
            RememberInputMode();
        }

        void SelectRange()
        {
            if (rangeLocked)
            {
                RejectRangePanel();
                return;
            }
            inputMode = TimeInputModeRange;
            RememberInputMode();
        }

        void MoveHourHandle(bool isOpen, int quarter)
        {
            if (rangeLocked)
            {
                RejectRangePanel();
                return;
            }

            if (inputMode != TimeInputModeRange)
                SelectRange();

            int previous = isOpen ? openQuarter : closeQuarter;
            int resolved = isOpen
                ? SeparateHourQuarter(quarter, closeQuarter, previous)
                : SeparateHourQuarter(quarter, openQuarter, previous);
            if (resolved == previous) return;
            if (isOpen) openQuarter = resolved;
            else closeQuarter = resolved;
            hourMoved = true;
            (isOpen ? openHandle : closeHandle).SetAsLastSibling();
            PaintHourRange();
            // 끄는 동안에도 손님 수가 바로 바뀌게 값을 먼저 반영한다.
            PlayerPrefs.SetInt(DaejeonOpenQuarterKey, openQuarter);
            PlayerPrefs.SetInt(DaejeonCloseQuarterKey, closeQuarter);
            UpdatePopulationCalculation();
        }

        void ReleaseHourHandle()
        {
            if (!hourMoved) return;
            PlayerPrefs.SetInt(DaejeonOpenQuarterKey, openQuarter);
            PlayerPrefs.SetInt(DaejeonCloseQuarterKey, closeQuarter);
            BlockEditorProjectStorage.ScheduleAutoSave();
            // 운영시간은 매출기반 손님 수에 쓰이므로 안내 칸도 함께 갱신한다.
            UpdatePopulationCalculation();
            valueText.text = FormatTimeSlotLabel() + "  ▼";
        }

        HourHandleDrag openDrag = openHandle.gameObject.AddComponent<HourHandleDrag>();
        openDrag.Track = hourRow;
        openDrag.OnMove = quarter => MoveHourHandle(true, quarter);
        openDrag.OnRelease = ReleaseHourHandle;
        HourHandleDrag closeDrag = closeHandle.gameObject.AddComponent<HourHandleDrag>();
        closeDrag.Track = hourRow;
        closeDrag.OnMove = quarter => MoveHourHandle(false, quarter);
        closeDrag.OnRelease = ReleaseHourHandle;
        PaintHourRange();

        panelHover = popup.gameObject.AddComponent<TimeInputPanelHover>();
        panelHover.Slots = slotsPanel;
        panelHover.Range = rangePanel;
        panelHover.Refresh = () => PaintModePanels();
        panelHover.Tick = TickPanelColors;

        TimeInputPanelClick slotsClick = slotsPanel.gameObject.AddComponent<TimeInputPanelClick>();
        slotsClick.OnClick = SelectSlots;
        TimeInputPanelClick rangeClick = rangePanel.gameObject.AddComponent<TimeInputPanelClick>();
        rangeClick.OnClick = SelectRange;

        // 시간압축은 여기서만 정하고, 조리·식사 시간과 운영시간에 모두 적용한다.
        bool timeCompress = IsTimeCompressOn();
        Button timeCompressButton = null;
        void RefreshTimeCompressVisual()
        {
            timeCompressButton.GetComponentInChildren<TMP_Text>().text =
                timeCompress ? "* 시간압축 (1분=1초)" : "시간압축 (1분=1초)";
            timeCompressButton.GetComponent<Image>().color = timeCompress
                ? WizardSkin.Blue
                : WizardSkin.Option;
        }

        timeCompressButton = CreateButton("Compress", popup, "시간압축 (1분=1초)",
            WizardSkin.Option, () =>
            {
                timeCompress = !timeCompress;
                PlayerPrefs.SetInt(TimeCompressKey, timeCompress ? 1 : 0);
                BlockEditorProjectStorage.ScheduleAutoSave();
                RefreshTimeCompressVisual();
                // 체험시간이 바뀌므로 왼쪽 위 표시도 갱신한다.
                RefreshLiveGuestLabel();
            }, OverlayFontSize(16f));
        SetRect(timeCompressButton.GetComponent<RectTransform>(),
            new Vector2(0.06f, 0.125f), new Vector2(0.94f, 0.225f));
        RefreshTimeCompressVisual();

        TMP_Text timeCompressNote = CreateText("CompressNote", popup,
            rangeLocked
                ? "1분을 1초로 줄여 진행해요. 조리·식사 시간에 적용돼요. 끄면 실제 시간 그대로예요."
                : "1분을 1초로 줄여 진행해요. 조리·식사 시간과 운영시간에 적용돼요. 운영시간이 다 지나야 끝나요. 끄면 실제 시간 그대로예요.",
            OverlayFontSize(13f), WizardSkin.InkSub,
            TextAlignmentOptions.TopLeft, FontStyles.Normal);
        SetRect(timeCompressNote.rectTransform, new Vector2(0.07f, 0.235f), new Vector2(0.93f, 0.305f));

        Button close = CreateButton("Close", popup, "확인",
            WizardSkin.Blue, () =>
            {
                Destroy(overlay.gameObject);
                if (currentStep == 0) RefreshCurrentStep();
            }, OverlayFontSize(18f));
        SetRect(close.GetComponent<RectTransform>(),
            new Vector2(0.30f, 0.03f), new Vector2(0.70f, 0.115f));

        PaintModePanels(true);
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
        if (mode == PopulationGuestCalculator.SourceModeSales)
        {
            return TryCalculateSalesTeams(out int salesTeams)
                ? $"{salesTeams:N0}팀 (매출기반{(UsesSalesDirectTeams() ? " · 직접" : string.Empty)})"
                : "매출기반";
        }

        if (mode == PopulationGuestCalculator.SourceModeManual)
        {
            int manual = Mathf.Clamp(
                PlayerPrefs.GetInt(ManualGuestCountKey,
                    PlayerPrefs.GetInt(BaseGuestCountKey,
                        PopulationGuestCalculator.ManualGuestsLowerBound)),
                PopulationGuestCalculator.ManualGuestsLowerBound,
                PopulationGuestCalculator.ManualGuestsUpperBound);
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

    private const int MinimumSalesTeams = 1;

    /// <summary>매출기반 손님 팀 수. 표 값에 날씨 배율만 곱해 반올림하고, 최소 1팀으로 맞춥니다.</summary>
    public static bool TryCalculateSalesTeams(out int teams)
    {
        teams = 0;
        if (UsesSalesDirectTeams())
        {
            teams = GetSalesDirectTeams();
            return true;
        }

        if (!TryCalculateSalesAverage(out double average))
            return false;

        teams = RoundSalesTeams(average * GetSalesLevelPercent() / 100d);
        return true;
    }

    private static int RoundSalesTeams(double value)
    {
        return Mathf.Max(MinimumSalesTeams, (int)Math.Round(value, MidpointRounding.AwayFromZero));
    }

    private static bool UsesSalesDirectTeams()
    {
        return PlayerPrefs.GetInt(SalesUseDirectTeamsKey, 0) == 1;
    }

    private static int GetSalesDirectTeams()
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(SalesDirectTeamsKey, MinimumSalesTeams),
            MinimumSalesTeams, PopulationGuestCalculator.ManualGuestsUpperBound);
    }

    private static int GetSalesLevelPercent()
    {
        int percent = PlayerPrefs.GetInt(SalesLevelPercentKey, DefaultSalesLevelPercent);
        return Array.IndexOf(SalesLevelPercents, percent) >= 0 ? percent : DefaultSalesLevelPercent;
    }

    /// <summary>가게 수준을 곱하기 전의 데이터 평균 팀 수입니다. 날씨 배율은 포함합니다.</summary>
    private static bool TryCalculateSalesAverage(out double value)
    {
        value = 0d;
        CustomerModel model = BlockEditorPopulationConnector.CurrentCustomerModel;
        if (model == null)
            return false;

        EnsureDefaultTimeSlotFlag();
        HashSet<string> flags = LoadGuestCorrectionFlags();
        int[] days = GetSalesDays(flags);

        bool found;
        if (UsesHourRangeInput())
        {
            if (!TryGetSavedHourRange(out int openQuarter, out int closeQuarter))
            {
                openQuarter = DefaultOpenQuarter;
                closeQuarter = DefaultCloseQuarter;
            }
            found = CustomerCalc.TryGetTeamsForHours(model, CustomerCalc.BaekbanCode,
                days, openQuarter, closeQuarter, out value);
        }
        else
        {
            found = CustomerCalc.TryGetTeamsForBands(model, CustomerCalc.BaekbanCode,
                days, GetSlotBands(flags), out value);
        }

        if (!found)
            return false;

        value *= PopulationGuestCorrections.GetCombinedWeatherMultiplier(flags);
        return true;
    }

    /// <summary>손님 수에 영향을 주는 창의 왼쪽 위에 적용될 손님 수를 실시간으로 보여 줍니다.</summary>
    private void CreateLiveGuestLabel(RectTransform popup, float top, bool showExperience = true)
    {
        manualGuestPreview = -1;
        liveGuestShowsExperience = showExperience;
        // 손님 수 아래에 체험시간을 같은 양식으로 한 줄 더 보여 준다.
        liveGuestText = CreateText("LiveGuestCount", popup, FormatLiveGuestLabel(),
            OverlayFontSize(17f), WizardSkin.Blue,
            TextAlignmentOptions.TopLeft, FontStyles.Bold);
        SetRect(liveGuestText.rectTransform, new Vector2(0.03f, top - 0.10f), new Vector2(0.36f, top));
        liveGuestText.raycastTarget = false;
    }

    private void RefreshLiveGuestLabel()
    {
        if (liveGuestText == null)
        {
            manualGuestPreview = -1;
            return;
        }
        liveGuestText.text = FormatLiveGuestLabel();
    }

    private string FormatLiveGuestLabel()
    {
        return liveGuestShowsExperience
            ? FormatLiveGuestCount() + "\n" + FormatExperienceLabel()
            : FormatLiveGuestCount();
    }

    /// <summary>시뮬레이션에서 체험하는 시간입니다. 매출기반은 운영시간이고, 명 단위 모드는 제한이 없습니다.</summary>
    private static string FormatExperienceLabel()
    {
        if (!TryGetExperienceDuration(out float duration))
            return "체험시간 제한 없음";

        // duration은 실제로 걸리는 초다. 압축(1분=1초)을 켜면 30분 운영이 30초가 된다.
        return $"체험시간 {FormatDuration(Mathf.RoundToInt(duration))}";
    }

    private const float MenuTimeRowHeight = 58f;
    private const float MenuTimeInputHeight = 40f;
    private static Sprite fadedLineSprite;

    /// <summary>
    /// 조리·식사시간 창의 메뉴 목록. 둥근 상자 안에 줄을 위에서부터 쌓고, 줄 사이에는
    /// 양 끝이 흐려지는 얇은 선을 넣는다. 상자를 넘으면 세로로 스크롤된다.
    /// 줄마다 시간·분을 따로 받고, 합친 분을 돌려주는 함수를 메뉴 순서대로 돌려준다.
    /// </summary>
    private List<Func<int>> CreateMenuTimeList(RectTransform popup, string[] menuNames,
        int[] values, int min, int max, Vector2 boxMin, Vector2 boxMax)
    {
        RectTransform box = CreatePanel("MenuTimeList", popup, WizardSkin.Field);
        WizardSkin.MakeRounded(box.GetComponent<Image>(), 10);
        SetRect(box, boxMin, boxMax);

        RectTransform viewport = CreateRect("Viewport", box);
        Stretch(viewport, 10f, 22f, 6f, 6f); // 오른쪽은 스크롤바 자리
        viewport.gameObject.AddComponent<RectMask2D>();
        Image hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0f); // 휠 스크롤을 받기 위한 투명 영역

        RectTransform content = CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;
        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 0f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 입력칸이 휠 스크롤을 부모 ScrollRect로 넘기도록 줄보다 먼저 붙인다.
        ScrollRect scroll = box.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        scroll.verticalScrollbar = CreateMenuTimeScrollbar(box);
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        List<Func<int>> totals = new List<Func<int>>(menuNames.Length);
        for (int i = 0; i < menuNames.Length; i++)
        {
            RectTransform row = CreateRect($"Row_{i}", content);
            LayoutElement rowLayout = row.gameObject.AddComponent<LayoutElement>();
            rowLayout.preferredHeight = MenuTimeRowHeight;
            rowLayout.minHeight = MenuTimeRowHeight;

            if (i > 0)
            {
                RectTransform divider = CreateRect("Divider", row);
                divider.anchorMin = new Vector2(0f, 1f);
                divider.anchorMax = new Vector2(1f, 1f);
                divider.offsetMin = new Vector2(0f, -1f);
                divider.offsetMax = Vector2.zero;
                Image line = divider.gameObject.AddComponent<Image>();
                line.sprite = FadedLineSprite();
                line.color = new Color32(142, 142, 147, 130);
                line.raycastTarget = false;
            }

            TMP_Text nameText = CreateText($"Menu_{i}", row, menuNames[i],
                OverlayFontSize(16f), WizardSkin.Ink,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            SetRect(nameText.rectTransform, new Vector2(0.03f, 0f), new Vector2(0.42f, 1f));

            // 시간(0~24)과 분(0~59)을 따로 받아 합친 분으로 저장한다.
            int value = Mathf.Clamp(values[i], min, max);
            TMP_InputField hourInput = CreateMenuTimeInput(row, $"Hour_{i}",
                value / 60, MaxMenuTimeHours, 0.44f, 0.56f);
            CreateMenuTimeUnit(row, $"HourUnit_{i}", "시간", 0.565f, 0.635f);
            TMP_InputField minuteInput = CreateMenuTimeInput(row, $"Minute_{i}",
                value % 60, MaxMenuTimeMinutes, 0.645f, 0.765f);
            CreateMenuTimeUnit(row, $"MinuteUnit_{i}", "분", 0.77f, 0.82f);

            int Total()
            {
                int hours = Mathf.Clamp(ParseNumber(hourInput.text, 0), 0, MaxMenuTimeHours);
                int minutes = Mathf.Clamp(ParseNumber(minuteInput.text, 0), 0, MaxMenuTimeMinutes);
                return Mathf.Clamp(hours * 60 + minutes, min, max);
            }

            // 입력을 마치면 합친 값으로 칸을 다시 맞춘다. 예: 24시간 30분 → 24시간 0분, 0시간 0분 → 0시간 1분
            void Normalize(string _)
            {
                int total = Total();
                hourInput.SetTextWithoutNotify((total / 60).ToString());
                minuteInput.SetTextWithoutNotify((total % 60).ToString());
            }
            hourInput.onEndEdit.AddListener(Normalize);
            minuteInput.onEndEdit.AddListener(Normalize);

            totals.Add(Total);
            AddCompressedTimeLabel(row, hourInput, minuteInput, Total, i);
        }
        return totals;
    }

    private const int MaxMenuTimeHours = 24;
    private const int MaxMenuTimeMinutes = 59;

    /// <summary>초를 "1시간 2분 3초" 꼴로 바꾼다. 0인 단위는 빼고, 0초는 "0초".</summary>
    private static string FormatDuration(int totalSeconds)
    {
        totalSeconds = Mathf.Max(0, totalSeconds);
        int hours = totalSeconds / 3600;
        int minutes = totalSeconds % 3600 / 60;
        int seconds = totalSeconds % 60;
        List<string> parts = new List<string>(3);
        if (hours > 0) parts.Add($"{hours:N0}시간");
        if (minutes > 0) parts.Add($"{minutes}분");
        if (seconds > 0 || parts.Count == 0) parts.Add($"{seconds}초");
        return string.Join(" ", parts);
    }

    private static string MenuTimeHint(string label) =>
        $"{label} (시간 0~{MaxMenuTimeHours}, 분 0~{MaxMenuTimeMinutes} · 최소 1분, 최대 24시간)";

    /// <summary>두 자리 숫자 입력칸. 최대값을 넘게 치면 바로 최대값으로 바꾼다.</summary>
    private TMP_InputField CreateMenuTimeInput(RectTransform row, string name, int value,
        int maxValue, float left, float right, bool fillHeight = false)
    {
        RectTransform inputBox = CreatePanel(name, row, WizardSkin.Surface);
        WizardSkin.MakeRounded(inputBox.GetComponent<Image>(), 6);
        WizardSkin.AddBorder(inputBox, WizardSkin.LineStrong, 6);
        if (fillHeight)
        {
            // 줄 높이를 꽉 채운다. 선택 창에서는 옆 버튼과 위아래가 같아진다.
            SetRect(inputBox, new Vector2(left, 0f), new Vector2(right, 1f));
        }
        else
        {
            inputBox.anchorMin = new Vector2(left, 0.5f);
            inputBox.anchorMax = new Vector2(right, 0.5f);
            inputBox.offsetMin = new Vector2(0f, -MenuTimeInputHeight * 0.5f);
            inputBox.offsetMax = new Vector2(0f, MenuTimeInputHeight * 0.5f);
        }
        TMP_Text inputLabel = CreateText("Text", inputBox, value.ToString(),
            OverlayFontSize(16f), new Color32(40, 40, 45, 255),
            TextAlignmentOptions.Center, FontStyles.Normal);
        TMP_InputField input = ConfigureWizardNumericInput(
            inputBox,
            inputLabel as TextMeshProUGUI,
            value.ToString(),
            TMP_InputField.ContentType.IntegerNumber);
        input.characterLimit = 2;
        input.onValueChanged.AddListener(text =>
        {
            if (ParseNumber(text, 0) > maxValue)
                input.text = maxValue.ToString();
        });
        return input;
    }

    private void CreateMenuTimeUnit(RectTransform row, string name, string unit, float left, float right,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        TMP_Text unitText = CreateText(name, row, unit,
            OverlayFontSize(14f), WizardSkin.InkSub,
            alignment, FontStyles.Normal);
        SetRect(unitText.rectTransform, new Vector2(left, 0f), new Vector2(right, 1f));
    }

    /// <summary>목록 상자 안쪽 오른쪽의 얇은 세로 스크롤바. 메인메뉴 목록 스크롤바와 같은 모양.</summary>
    private Scrollbar CreateMenuTimeScrollbar(RectTransform box)
    {
        RectTransform bar = CreateRect("Scrollbar", box);
        bar.anchorMin = new Vector2(1f, 0f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(1f, 0.5f);
        bar.sizeDelta = new Vector2(6f, -16f);
        bar.anchoredPosition = new Vector2(-8f, 0f);
        Image track = bar.gameObject.AddComponent<Image>();
        track.color = new Color(0f, 0f, 0f, 0.05f);
        WizardSkin.MakeRounded(track, 3);

        RectTransform area = CreateRect("SlidingArea", bar);
        Stretch(area, 0f, 0f, 0f, 0f);
        RectTransform handle = CreateRect("Handle", area);
        Stretch(handle, 0f, 0f, 0f, 0f);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color32(160, 160, 166, 255);
        WizardSkin.MakeRounded(handleImage, 3);

        Scrollbar scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImage;
        return scrollbar;
    }

    /// <summary>가운데는 진하고 양 끝 15%에서 점점 투명해지는 가로선 그림.</summary>
    private static Sprite FadedLineSprite()
    {
        if (fadedLineSprite != null) return fadedLineSprite;

        const int width = 128;
        const int height = 2;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "WizardFadedLine",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        Color32[] pixels = new Color32[width * height];
        for (int x = 0; x < width; x++)
        {
            float t = (x + 0.5f) / width;
            float edge = Mathf.Min(t, 1f - t) / 0.15f;
            byte alpha = (byte)Mathf.RoundToInt(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge)) * 255f);
            for (int y = 0; y < height; y++)
                pixels[y * width + x] = new Color32(255, 255, 255, alpha);
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        fadedLineSprite = Sprite.Create(texture, new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f), 100f);
        fadedLineSprite.hideFlags = HideFlags.HideAndDontSave;
        return fadedLineSprite;
    }

    /// <summary>
    /// 시간압축이 켜져 있으면 시뮬레이션에서 걸리는 시간을 메뉴 줄 끝에 보여 줍니다.
    /// 압축은 1분=1초라서 시간·분을 합친 분이 같은 숫자의 초가 됩니다. 예: 1시간 30분 → 체험 90초
    /// </summary>
    private void AddCompressedTimeLabel(RectTransform row, TMP_InputField hourInput,
        TMP_InputField minuteInput, Func<int> totalMinutes, int index)
    {
        TMP_Text label = CreateText($"SimTime_{index}", row, string.Empty,
            OverlayFontSize(14f), WizardSkin.Blue,
            TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetRect(label.rectTransform, new Vector2(0.83f, 0f), new Vector2(1f, 1f));
        label.raycastTarget = false;
        // "체험 23분 59초"처럼 길어지면 글자를 줄여 한 줄에 맞춘다.
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMin = OverlayFontSize(10f);
        label.fontSizeMax = OverlayFontSize(14f);

        void Refresh(string _)
        {
            // 압축하면 입력한 분이 같은 숫자의 초가 된다. 예: 1시간 30분(90분) → 90초 → 체험 1분 30초
            label.text = IsTimeCompressOn() ? $"체험 {FormatDuration(totalMinutes())}" : string.Empty;
        }

        hourInput.onValueChanged.AddListener(Refresh);
        minuteInput.onValueChanged.AddListener(Refresh);
        hourInput.onEndEdit.AddListener(Refresh);
        minuteInput.onEndEdit.AddListener(Refresh);
        Refresh(null);
    }

    private string FormatLiveGuestCount()
    {
        if (manualGuestPreview >= 0)
            return $"손님 {CalculateManualAppliedGuests(manualGuestPreview):N0}명";

        string mode = GetGuestSourceMode();
        if (mode == PopulationGuestCalculator.SourceModeSales)
        {
            return TryCalculateSalesTeams(out int teams) ? $"손님 {teams:N0}팀" : "손님 -";
        }
        if (mode != PopulationGuestCalculator.SourceModeManual &&
            PlayerPrefs.GetInt(BlockEditorPopulationConnector.PopulationKey, 0) <= 0)
            return "손님 -";
        return $"손님 {PlayerPrefs.GetInt("WizardTotalGuestCount", 0):N0}명";
    }

    private static int CalculateManualAppliedGuests(int manualBase)
    {
        HashSet<string> flags = LoadGuestCorrectionFlags();
        ApplyTimeInputMode(flags);
        ApplyDayInputMode(flags);
        float adjusted = manualBase;
        float[] multipliers = PopulationGuestCorrections.FromFlags(flags).Multipliers;
        if (multipliers != null)
        {
            for (int i = 0; i < multipliers.Length; i++)
                adjusted *= multipliers[i];
        }
        // 입력은 1명부터 받지만, 고른 팀 크기보다 적으면 팀 크기에 맞춘다.
        return Mathf.Clamp(Mathf.RoundToInt(adjusted),
            PopulationGuestCalculator.GetMinimumGuests(),
            PopulationGuestCalculator.ManualGuestsUpperBound);
    }

    /// <summary>시간압축(1분=1초)이 켜져 있는지입니다. 조리·식사·운영시간에 모두 적용됩니다.</summary>
    public static bool IsTimeCompressOn()
    {
        return PlayerPrefs.GetInt(TimeCompressKey, 1) == 1;
    }

    private const string SpawnIntervalLabel = "다음 팀 간격";
    private const string AverageIntervalOption = "평균 간격";
    // 명 단위 모드의 다음 팀 간격은 직접 입력 하나뿐이라, 행 값으로 이 글자를 저장한다.
    private const string SpawnDirectOption = "직접 입력";
    public const string SpawnUseDirectKey = "WizardSpawnUseDirect";
    public const string SpawnDirectMinutesKey = "WizardSpawnDirectMinutes";
    public const string SpawnRandomKey = "WizardSpawnRandom";

    private static string GetSpawnIntervalDescription()
    {
        bool sales = GetGuestSourceMode() == PopulationGuestCalculator.SourceModeSales;
        string choices = sales
            ? $"평균 간격: 운영시간 ÷ 계산된 팀 수예요. {AutoArrivalOption}: 손님 많은 시간대에 더 몰리게 들어와요."
            : "다음 팀이 들어오는 간격을 직접 정해요.";
        return choices +
               (IsTimeCompressOn() ? " 시간압축이 켜져 있어서 1분=1초로 진행해요." : string.Empty) +
               "\n직접 입력: 시간 0~24, 분 0~59 (최소 1분, 최대 24시간)";
    }

    /// <summary>
    /// 다음 팀 간격을 직접 입력한 값으로 쓰는지. 명 단위 모드는 직접 입력뿐이라 항상 true이고,
    /// 매출기반도 처음에는 직접 입력으로 시작한다(시간대별 자동·평균 간격을 고르면 꺼진다).
    /// </summary>
    public static bool UsesSpawnDirect() =>
        GetGuestSourceMode() != PopulationGuestCalculator.SourceModeSales ||
        PlayerPrefs.GetInt(SpawnUseDirectKey, 1) == 1;

    /// <summary>다음 팀 간격을 그 시간 안에서 랜덤하게 할지(기본), 정확히 그 간격마다 할지.</summary>
    public static bool IsSpawnRandom() => PlayerPrefs.GetInt(SpawnRandomKey, 1) == 1;

    /// <summary>
    /// 시뮬레이션에서 다음 팀을 기다리는 시간의 범위(초).
    /// 랜덤이면 0~간격 사이, 평균 간격이면 평균이 그대로 남게 0~평균의 2배 사이. 랜덤을 끄면 정확히 그 간격.
    /// </summary>
    public static void GetTeamIntervalRange(out float minSeconds, out float maxSeconds)
    {
        float seconds = GetTeamIntervalSimSeconds();
        if (!IsSpawnRandom())
        {
            minSeconds = maxSeconds = seconds;
            return;
        }
        minSeconds = 0f;
        maxSeconds = UsesSpawnDirect() ? seconds : seconds * 2f;
    }

    /// <summary>직접 입력한 다음 팀 간격(분). 아직 안 넣었으면 지금 평균 간격을 반올림한 값으로 시작한다.</summary>
    public static int GetSpawnDirectMinutes() => Mathf.Clamp(
        PlayerPrefs.GetInt(SpawnDirectMinutesKey, Mathf.RoundToInt(GetAverageIntervalMinutes())),
        MinCookMinutes, MaxCookMinutes);

    /// <summary>
    /// 평균 간격의 기준 시간(실제 분). 매출기반은 운영시간,
    /// 명 단위 모드는 고른 시간대 길이이고 종일(또는 아무것도 안 고름)은 기본 운영시간이다.
    /// 명 단위 모드는 이 시간에 끝나지 않는다. 손님이 들어오는 빠르기에만 쓴다.
    /// </summary>
    private static int GetIntervalBasisMinutes()
    {
        if (TryGetExperienceDuration(out _, out int[] salesQuarters))
            return salesQuarters.Length * 15;

        EnsureDefaultTimeSlotFlag();
        bool[] bands = GetSlotBands(LoadGuestCorrectionFlags());
        int[] quarters = bands.All(band => band)
            ? CustomerCalc.GetQuartersForHours(DefaultOpenQuarter, DefaultCloseQuarter)
            : CustomerCalc.GetQuartersForBands(bands);
        return quarters.Length * 15;
    }

    /// <summary>예상 팀 수. 매출기반은 계산된 팀 수, 명 단위 모드는 손님 수 ÷ 고른 팀 크기 평균.</summary>
    private static float GetExpectedTeamCount()
    {
        if (GetGuestSourceMode() == PopulationGuestCalculator.SourceModeSales &&
            TryCalculateSalesTeams(out int salesTeams))
            return Mathf.Max(1, salesTeams);

        List<int> sizes = new List<int>();
        foreach (string part in PlayerPrefs.GetString("WizardSelectedTeamSizes", "3,4").Split(','))
            if (int.TryParse(part, out int size) && size >= 1 && size <= 6)
                sizes.Add(size);
        float averageTeam = sizes.Count > 0 ? (float)sizes.Average() : 3.5f;
        int guests = Mathf.Max(1, PlayerPrefs.GetInt("WizardTotalGuestCount", 0));
        return Mathf.Max(1f, guests / averageTeam);
    }

    /// <summary>데이터로 계산한 평균 팀 간격(실제 분). 최소 1초(1/60분), 최대 24시간.</summary>
    public static float GetAverageIntervalMinutes() =>
        Mathf.Clamp(GetIntervalBasisMinutes() / GetExpectedTeamCount(), 1f / 60f, MaxCookMinutes);

    /// <summary>다음 팀 간격(실제 분). 직접 입력이면 그 값, 아니면 평균 간격.</summary>
    public static float GetTeamIntervalMinutes() =>
        UsesSpawnDirect() ? GetSpawnDirectMinutes() : GetAverageIntervalMinutes();

    /// <summary>시뮬레이션에서 쓰는 다음 팀 간격(초). 시간압축이면 1분=1초.</summary>
    public static float GetTeamIntervalSimSeconds() =>
        GetTeamIntervalMinutes() * (IsTimeCompressOn() ? 1f : 60f);

    private static string FormatIntervalMinutes(float minutes) =>
        FormatDuration(Mathf.Max(1, Mathf.RoundToInt(minutes * 60f)));

    /// <summary>선택 창 버튼 글자. 평균 간격은 계산한 값을 같이 보여 준다.</summary>
    private static string FormatSpawnIntervalOption(string option) =>
        option == AverageIntervalOption
            ? "평균 " + FormatIntervalMinutes(GetAverageIntervalMinutes())
            : option;

    /// <summary>
    /// 시뮬레이션에서 실제로 쓰는 간격 시간. 시간압축이 켜져 있으면 1분=1초라 초로 보인다.
    /// 예: 압축 켬 5분 → "5초", 1분 24초 → "1.4초" / 압축 끔 5분 → "5분"
    /// </summary>
    private static string FormatIntervalActual(float storeMinutes)
    {
        if (!IsTimeCompressOn()) return FormatIntervalMinutes(storeMinutes);
        float realSeconds = storeMinutes; // 1분=1초
        return realSeconds < 10f
            ? $"{Mathf.Max(0.1f, realSeconds):0.#}초"
            : FormatDuration(Mathf.RoundToInt(realSeconds));
    }

    /// <summary>
    /// 설정 줄에 보일 간격. 간격 시간만 보인다(랜덤 여부는 선택 창의 체크 상자에서 본다).
    /// 예: 압축 켬 "5초", 압축 끔 "5분", 시간대별 자동은 "시간대별 자동"
    /// </summary>
    private static string FormatSpawnIntervalValue(string option)
    {
        if (UsesSpawnDirect())
            return FormatIntervalActual(GetSpawnDirectMinutes());
        if (option == AverageIntervalOption)
            return FormatIntervalActual(GetAverageIntervalMinutes());
        return option;
    }

    /// <summary>
    /// 매출기반 모드에서 다음 팀 간격이 시간대별 자동이면 입장 시간과 시간대 비중을 돌려줍니다.
    /// 지역 데이터가 없으면 비중은 null이고, 이때는 시간 전체에 고르게 나눕니다.
    /// </summary>
    public static bool TryGetArrivalSchedule(out float durationSeconds, out float[] weights)
    {
        weights = null;
        if (PlayerPrefs.GetString(SpawnIntervalValueKey, string.Empty) != AutoArrivalOption ||
            UsesSpawnDirect() ||
            !TryGetExperienceDuration(out durationSeconds, out int[] quarters))
        {
            durationSeconds = 0f;
            return false;
        }

        weights = CustomerCalc.GetArrivalWeights(
            BlockEditorPopulationConnector.CurrentCustomerModel,
            CustomerCalc.BaekbanCode, GetSalesDays(LoadGuestCorrectionFlags()), quarters);
        return true;
    }

    /// <summary>
    /// 매출기반 모드의 체험시간(운영시간)입니다. 다음 팀 간격과 상관없이 정해지고,
    /// 시뮬레이션은 손님이 일찍 다 나가도 이 시간이 끝날 때까지 진행합니다.
    /// </summary>
    public static bool TryGetExperienceDuration(out float durationSeconds)
    {
        return TryGetExperienceDuration(out durationSeconds, out _);
    }

    private static bool TryGetExperienceDuration(out float durationSeconds, out int[] quarters)
    {
        durationSeconds = 0f;
        quarters = null;
        if (GetGuestSourceMode() != PopulationGuestCalculator.SourceModeSales)
            return false;

        EnsureDefaultTimeSlotFlag();
        HashSet<string> flags = LoadGuestCorrectionFlags();
        if (UsesHourRangeInput())
        {
            if (!TryGetSavedHourRange(out int openQuarter, out int closeQuarter))
            {
                openQuarter = DefaultOpenQuarter;
                closeQuarter = DefaultCloseQuarter;
            }
            quarters = CustomerCalc.GetQuartersForHours(openQuarter, closeQuarter);
        }
        else
        {
            quarters = CustomerCalc.GetQuartersForBands(GetSlotBands(flags));
        }

        float secondsPerQuarter = IsTimeCompressOn()
            ? SecondsPerQuarterCompressed
            : SecondsPerQuarterRealTime;
        durationSeconds = quarters.Length * secondsPerQuarter;
        return durationSeconds > 0f;
    }

    private static int[] GetSalesDays(HashSet<string> flags)
    {
        List<int> days = new List<int>();
        string[] dayFlags = PopulationGuestCorrections.DaejeonDayFlags;
        for (int i = 0; i < dayFlags.Length; i++)
        {
            if (flags.Contains(dayFlags[i]))
                days.Add(i);
        }
        return days.ToArray();
    }

    /// <summary>시간대 버튼을 손님 모델 구간으로 바꿉니다. 14~18시는 종일에만 포함됩니다.</summary>
    private static bool[] GetSlotBands(HashSet<string> flags)
    {
        bool morning = flags.Contains(PopulationGuestCorrections.TimeMorningFlag);
        bool lunch = flags.Contains(PopulationGuestCorrections.TimeLunchFlag);
        bool evening = flags.Contains(PopulationGuestCorrections.TimeEveningFlag);
        bool lateNight = flags.Contains(PopulationGuestCorrections.TimeLateNightFlag);
        if (flags.Contains(PopulationGuestCorrections.TimeAllFlag) ||
            !(morning || lunch || evening || lateNight))
            return new[] { true, true, true, true, true, true };

        return new[] { morning, morning, lunch, false, evening, lateNight };
    }

    private static string FormatSalesConditionLabel(string sourceLabel)
    {
        HashSet<string> flags = LoadGuestCorrectionFlags();
        List<string> parts = new List<string>
        {
            sourceLabel,
            FormatTimeSlotLabel().Replace('–', '-')
        };

        string[] dayFlags = PopulationGuestCorrections.DaejeonDayFlags;
        string dayLabel = "전체 요일";
        for (int i = 0; i < dayFlags.Length; i++)
        {
            if (!flags.Contains(dayFlags[i])) continue;
            dayLabel = PopulationGuestCorrections.GetDaejeonDayLabel(dayFlags[i]);
            break;
        }
        parts.Add(dayLabel);

        string[] weatherFlags = PopulationGuestCorrections.WeatherBaseFlags;
        for (int i = 0; i < weatherFlags.Length; i++)
        {
            if (!flags.Contains(weatherFlags[i])) continue;
            parts.Add(PopulationGuestCorrections.GetWeatherLabel(weatherFlags[i]));
            break;
        }
        if (flags.Contains(PopulationGuestCorrections.WeatherHeatwaveFlag))
            parts.Add(PopulationGuestCorrections.GetWeatherLabel(
                PopulationGuestCorrections.WeatherHeatwaveFlag));

        return string.Join(" · ", parts);
    }

    private static string BuildSalesGuidance()
    {
        if (UsesSalesDirectTeams())
        {
            string average = TryCalculateSalesAverage(out double dataAverage)
                ? $"데이터 평균 {RoundSalesTeams(dataAverage):N0}팀 · "
                : string.Empty;
            return "직접 입력한 팀 수\n" +
                   "요일·시간대·날씨를 바꿔도 이 팀 수로 입장해요.\n" +
                   $"손님 {GetSalesDirectTeams():N0}팀 ({average}{FormatSalesConditionLabel("직접 입력")})";
        }

        switch (BlockEditorPopulationConnector.CurrentCustomerStatus)
        {
            case BlockEditorPopulationConnector.CustomerModelStatus.None:
                return "왼쪽에서 지역을 선택하면 손님 데이터를 불러옵니다.";
            case BlockEditorPopulationConnector.CustomerModelStatus.Loading:
                return "손님 데이터를 불러오는 중…";
            case BlockEditorPopulationConnector.CustomerModelStatus.NotFound:
                return "이 지역은 손님 데이터가 없어요.";
            case BlockEditorPopulationConnector.CustomerModelStatus.Failed:
                return "손님 데이터를 불러올 수 없어요.";
        }

        if (!TryCalculateSalesTeams(out int teams))
            return "이 지역은 백반/한정식 데이터가 없어요.";

        CustomerModel model = BlockEditorPopulationConnector.CurrentCustomerModel;
        string estimated = model.estimated ? " (추정)" : string.Empty;
        int percent = GetSalesLevelPercent();
        if (percent != DefaultSalesLevelPercent && TryCalculateSalesAverage(out double average2))
        {
            string level = SalesLevelLabels[Array.IndexOf(SalesLevelPercents, percent)];
            return "백반/한정식\n" +
                   $"데이터 평균이 아니라, 평균의 {percent}%인 {level} 가게로 가정한 값이에요.\n" +
                   "한 달 결제 건수를 요일·시간대 비율로 나눠, 하루 기준으로 환산한 값 → " +
                   $"손님 {RoundSalesTeams(average2):N0}팀 → {teams:N0}팀{estimated} " +
                   $"({FormatSalesConditionLabel($"{level} {percent}% 가정")})";
        }

        return "백반/한정식\n" +
               "상위·하위 업종을 함께 평균한 값이에요. 가게에 맞게 조정해 주세요.\n" +
               "한 달 결제 건수를 요일·시간대 비율로 나눠, 하루 기준으로 환산한 값 → " +
               $"손님 {teams:N0}팀{estimated} ({FormatSalesConditionLabel("평균매출")})";
    }

    private static string FormatGuestSourceSummary()
    {
        string mode = GetGuestSourceMode();
        string modeLabel = mode == PopulationGuestCalculator.SourceModeManual
            ? "직접선택"
            : mode == PopulationGuestCalculator.SourceModeCore
                ? "핵심고객층"
                : mode == PopulationGuestCalculator.SourceModeSales
                    ? "매출기반"
                    : "기본";
        HashSet<string> flags = LoadGuestCorrectionFlags();
        bool hourRange = UsesHourRangeInput();
        List<string> parts = new List<string> { modeLabel };
        if (!hourRange && flags.Contains(PopulationGuestCorrections.TimeAllFlag))
        {
            parts.Add("종일");
        }
        else if (!hourRange)
        {
            for (int i = 0; i < PopulationGuestCorrections.TimePartialFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.TimePartialFlags[i];
                if (!flags.Contains(flag)) continue;
                parts.Add(PopulationGuestCorrections.GetTimeSlotLabel(flag));
            }
        }
        else
        {
            if (!TryGetSavedHourRange(out int openQuarter, out int closeQuarter))
            {
                openQuarter = DefaultOpenQuarter;
                closeQuarter = DefaultCloseQuarter;
            }
            parts.Add(FormatHourRange(openQuarter, closeQuarter));
        }
        bool weekday = UsesWeekdayInput();
        if (!weekday)
        {
            for (int i = 0; i < PopulationGuestCorrections.DayOfWeekFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.DayOfWeekFlags[i];
                if (!flags.Contains(flag)) continue;
                parts.Add(PopulationGuestCorrections.GetDayOfWeekLabel(flag));
                break;
            }
        }
        else
        {
            for (int i = 0; i < PopulationGuestCorrections.DaejeonDayFlags.Length; i++)
            {
                string flag = PopulationGuestCorrections.DaejeonDayFlags[i];
                if (!flags.Contains(flag)) continue;
                parts.Add(PopulationGuestCorrections.GetDaejeonDayLabel(flag));
                break;
            }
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
            WizardSkin.Surface);
        SetRect(popup, new Vector2(0.25f, 0.18f), new Vector2(0.75f, 0.82f));
        TMP_Text title = CreateText("Title", popup, "팀 크기 복수 선택 (1~6명)",
            OverlayFontSize(22f),
            WizardSkin.Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.96f));
        CreateLiveGuestLabel(popup, 0.95f, showExperience: false);

        for (int i = 1; i <= 6; i++)
        {
            int size = i;
            Button option = CreateButton($"Team_{size}", popup,
                (selected.Contains(size) ? "* " : string.Empty) + size + "명",
                selected.Contains(size) ? WizardSkin.Blue :
                    WizardSkin.Option, null, OverlayFontSize(18f));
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
                // 최소 손님 수가 팀 크기를 따르므로 안내 칸도 함께 갱신한다.
                UpdatePopulationCalculation();
                bool isSelected = selected.Contains(size);
                optionText.text = (isSelected ? "* " : string.Empty) + size + "명";
                optionImage.color = isSelected
                    ? WizardSkin.Blue
                    : WizardSkin.Option;
            });
        }

        Button close = CreateButton("Close", popup, "확인",
            WizardSkin.Blue, () => Destroy(overlay.gameObject),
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

    /// <summary>
    /// 다른 설정 창과 같은 모양의 창 틀. 뒤에 어두운 막을 깔고, 창 바깥(막)을 누르면 닫힌다.
    /// 창 안을 누른 클릭은 막까지 올라가지 않게 막는다.
    /// </summary>
    private RectTransform CreateDismissableModal(string overlayName, string popupName,
        Vector2 popupMin, Vector2 popupMax, out RectTransform overlay)
    {
        CloseWizardModals();

        RectTransform modal = CreatePanel(overlayName, wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(modal, 0f, 0f, 0f, 0f);
        modal.SetAsLastSibling();
        overlay = modal;

        Button backdrop = modal.gameObject.AddComponent<Button>();
        backdrop.targetGraphic = modal.GetComponent<Image>();
        backdrop.transition = Selectable.Transition.None;
        backdrop.onClick.AddListener(() => Destroy(modal.gameObject));

        RectTransform popup = CreatePanel(popupName, modal, WizardSkin.Surface);
        SetRect(popup, popupMin, popupMax);
        Button popupBlock = popup.gameObject.AddComponent<Button>();
        popupBlock.targetGraphic = popup.GetComponent<Image>();
        popupBlock.transition = Selectable.Transition.None;
        return popup;
    }

    private void CreateModalConfirmButton(RectTransform popup, RectTransform overlay,
        float bottom, float top)
    {
        Button confirm = CreateButton("Close", popup, "확인",
            WizardSkin.Blue, () => Destroy(overlay.gameObject),
            OverlayFontSize(18f));
        SetRect(confirm.GetComponent<RectTransform>(),
            new Vector2(0.30f, bottom), new Vector2(0.70f, top));
    }

    /// <summary>선택 창 맨 아래 "직접 입력" 줄. 시간·분을 받아 합친 분으로 넘긴다.</summary>
    private sealed class DirectTimeInput
    {
        public Func<bool> IsActive;
        public Func<int> GetMinutes;
        // 직접 입력을 켜고 값을 저장한다.
        public Action<int> SetMinutes;
        public int Min = 1;
        public int Max = 1440;
    }

    /// <summary>선택 창 아래쪽 체크 상자 한 줄. 예: "그 시간 안에서 랜덤하게"</summary>
    private sealed class SelectionToggle
    {
        public string Label;
        public Func<bool> Get;
        public Action<bool> Set;
        // false면 흐리게 잠근다. 예: 시간대별 자동을 고르면 랜덤 여부가 쓰이지 않는다.
        public Func<bool> Enabled;
    }

    /// <summary>
    /// −/+ 문항의 선택 창. 팀 크기·기본 손님수 창과 같은 모양이다.
    /// 고르면 바로 적용되고 창은 그대로 있다. 확인이나 창 바깥을 누르면 닫힌다.
    /// 내용을 위에서부터 쌓고, 다 놓은 뒤 아래 남는 빈 공간은 잘라 낸다.
    /// </summary>
    private void ShowSelectionPanel(string title, string[] options,
        int selectedIndex, Action<int> onSelected, string description = null,
        DirectTimeInput direct = null, Func<string> liveLabel = null,
        Func<string, string> optionText = null, SelectionToggle toggle = null)
    {
        // 버튼에 보일 글자. 저장 값은 options 그대로다. 예: "평균 간격" → "평균 1분 24초"
        string OptionText(int i) => optionText != null ? optionText(options[i]) : options[i];
        RectTransform popup = CreateDismissableModal(SelectionOverlayName, "SelectionPopup",
            new Vector2(0.25f, 0.18f), new Vector2(0.75f, 0.82f), out RectTransform overlay);

        TMP_Text titleText = CreateText("Title", popup, title, OverlayFontSize(22f),
            WizardSkin.Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(titleText.rectTransform, new Vector2(0.05f, 0.84f), new Vector2(0.95f, 0.96f));

        // 다른 설정 창의 "손님 N명"처럼 지금 값을 왼쪽 위에 보여 준다. 고르거나 입력할 때마다 바뀐다.
        TMP_Text liveText = null;
        if (liveLabel != null)
        {
            liveText = CreateText("LiveValue", popup, liveLabel(),
                OverlayFontSize(17f), WizardSkin.Blue,
                TextAlignmentOptions.TopLeft, FontStyles.Bold);
            SetRect(liveText.rectTransform, new Vector2(0.03f, 0.85f), new Vector2(0.36f, 0.95f));
            liveText.raycastTarget = false;
        }

        // 위에서부터 쌓는다. cursor는 다음 요소의 위쪽 끝이다.
        const float rowHeight = 0.10f;
        const float rowGap = 0.025f;
        float cursor = 0.80f;

        bool hasDescription = !string.IsNullOrEmpty(description);
        if (hasDescription)
        {
            TMP_Text hint = CreateText("SelectionDescription", popup, description,
                OverlayFontSize(14f), WizardSkin.InkSub,
                TextAlignmentOptions.TopLeft, FontStyles.Normal);
            // 설명 길이에 맞춰 자리를 잡는다(고정 높이면 긴 설명이 아래 버튼과 겹친다).
            const float descTop = 0.83f;
            const float minDescHeight = 0.15f;
            float popupHeight = Mathf.Max(1f, popup.rect.height);
            float textWidth = popup.rect.width * 0.84f;
            float descHeight = minDescHeight;
            if (textWidth > 1f)
            {
                float needed = hint.GetPreferredValues(description, textWidth, 0f).y;
                descHeight = Mathf.Max(minDescHeight, needed / popupHeight + 0.01f);
            }
            SetRect(hint.rectTransform, new Vector2(0.08f, descTop - descHeight), new Vector2(0.92f, descTop));
            cursor = descTop - descHeight - 0.02f;
        }
        Action paintDirect = null;
        Action paintToggle = null;
        Button[] buttons = new Button[options.Length];

        void Paint(int current)
        {
            // 직접 입력 중이면 위의 값은 아무것도 고르지 않은 상태로 보인다.
            if (direct != null && direct.IsActive()) current = -1;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool selected = i == current;
                buttons[i].GetComponentInChildren<TMP_Text>().text =
                    (selected ? "* " : string.Empty) + OptionText(i);
                buttons[i].GetComponent<Image>().color =
                    selected ? WizardSkin.Blue : WizardSkin.Option;
            }
            paintDirect?.Invoke();
            paintToggle?.Invoke();
            if (liveText != null) liveText.text = liveLabel();
        }

        if (options.Length == 0 && direct == null)
        {
            TMP_Text empty = CreateText("Empty", popup, "아직 고를 수 있는 항목이 없어요.",
                OverlayFontSize(17f), WizardSkin.InkSub,
                TextAlignmentOptions.Center, FontStyles.Normal);
            SetRect(empty.rectTransform, new Vector2(0.08f, cursor - 0.20f), new Vector2(0.92f, cursor));
            cursor -= 0.20f;
        }
        else if (options.Length > 0)
        {
            // 짧은 값(예: 30분, 20%)은 여러 칸으로, 긴 문장(예: 불만 메시지)은 한 줄에 하나씩 놓는다.
            bool longText = options.Any(option => option.Length > 8) && optionText == null;
            int columns = longText ? 1
                : options.Length <= 3 ? options.Length
                : options.Length <= 9 ? 3
                : 4;
            int rows = Mathf.CeilToInt(options.Length / (float)columns);
            const float columnGap = 0.02f;
            float columnWidth = (0.84f - columnGap * (columns - 1)) / columns;

            for (int i = 0; i < options.Length; i++)
            {
                int optionIndex = i;
                Button optionButton = CreateButton($"Option_{i}", popup, OptionText(i),
                    WizardSkin.Option, () =>
                    {
                        onSelected(optionIndex);
                        selectedIndex = optionIndex;
                        Paint(optionIndex);
                    }, OverlayFontSize(18f));
                int column = i % columns;
                int row = i / columns;
                float left = 0.08f + column * (columnWidth + columnGap);
                float top = cursor - row * (rowHeight + rowGap);
                SetRect(optionButton.GetComponent<RectTransform>(),
                    new Vector2(left, top - rowHeight), new Vector2(left + columnWidth, top));
                buttons[i] = optionButton;
            }
            cursor -= rows * rowHeight + (rows - 1) * rowGap;
        }

        if (direct != null)
        {
            if (options.Length > 0) cursor -= rowGap;
            paintDirect = CreateDirectTimeRow(popup, direct, () => Paint(selectedIndex),
                cursor - rowHeight, cursor);
            cursor -= rowHeight;
        }

        if (toggle != null)
        {
            cursor -= rowGap;
            paintToggle = CreateSelectionToggle(popup, toggle, () => Paint(selectedIndex),
                cursor - 0.07f, cursor);
            cursor -= 0.07f;
        }

        Paint(selectedIndex);

        // 확인 버튼을 내용 바로 아래에 두고, 그 아래 남는 공간은 창에서 잘라 낸다.
        cursor -= 0.04f;
        CreateModalConfirmButton(popup, overlay, cursor - rowHeight, cursor);
        cursor -= rowHeight;
        const float bottomMargin = 0.05f;
        float cut = cursor - bottomMargin;
        // 남으면 잘라 내고, 모자라면(긴 설명 등) 창을 아래로 늘린다(음수 cut). 화면 밖으로는 안 나가게 막는다.
        cut = Mathf.Max(cut, -0.5f);
        if (Mathf.Abs(cut) > 0.001f)
            TrimPopupBottom(popup, cut);
    }

    /// <summary>
    /// 선택 창의 체크 상자 줄. 왼쪽 네모를 누르거나 글자를 눌러도 켜고 끈다.
    /// 돌려주는 함수는 켜짐·잠김 상태에 맞게 다시 칠한다.
    /// </summary>
    private Action CreateSelectionToggle(RectTransform popup, SelectionToggle toggle,
        Action repaint, float bottom, float top)
    {
        RectTransform row = CreatePanel("ToggleRow", popup, new Color(1f, 1f, 1f, 0f));
        SetRect(row, new Vector2(0.08f, bottom), new Vector2(0.92f, top));
        Button rowButton = row.gameObject.AddComponent<Button>();
        rowButton.targetGraphic = row.GetComponent<Image>();
        rowButton.transition = Selectable.Transition.None;

        // 체크 상자: 테두리 있는 밝은 네모, 켜지면 안쪽이 파랗게 찬다.
        RectTransform box = CreatePanel("Box", row, WizardSkin.Surface);
        WizardSkin.MakeRounded(box.GetComponent<Image>(), 4);
        WizardSkin.AddBorder(box, WizardSkin.Mute, 4, 2);
        box.anchorMin = new Vector2(0f, 0.5f);
        box.anchorMax = new Vector2(0f, 0.5f);
        box.pivot = new Vector2(0f, 0.5f);
        box.sizeDelta = new Vector2(26f, 26f);
        box.anchoredPosition = Vector2.zero;
        box.GetComponent<Image>().raycastTarget = false;
        RectTransform fill = CreatePanel("Fill", box, WizardSkin.Blue);
        WizardSkin.MakeRounded(fill.GetComponent<Image>(), 3);
        Stretch(fill, 5f, 5f, 5f, 5f);
        fill.GetComponent<Image>().raycastTarget = false;

        TMP_Text label = CreateText("Label", row, toggle.Label, OverlayFontSize(15f),
            WizardSkin.Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        label.rectTransform.offsetMin = new Vector2(38f, 0f);

        CanvasGroup group = row.gameObject.AddComponent<CanvasGroup>();
        void PaintToggle()
        {
            bool enabled = toggle.Enabled == null || toggle.Enabled();
            rowButton.interactable = enabled;
            group.alpha = enabled ? 1f : 0.45f;
            fill.gameObject.SetActive(toggle.Get());
        }

        rowButton.onClick.AddListener(() =>
        {
            toggle.Set(!toggle.Get());
            repaint();
        });
        return PaintToggle;
    }

    /// <summary>
    /// 선택 창 맨 아래 줄: 왼쪽 "직접 입력" 버튼, 오른쪽 시간·분 입력칸.
    /// 버튼을 누르기 전에는 입력칸이 흐리게 잠겨 있다. 입력 범위는 조리·식사시간과 같다.
    /// 돌려주는 함수는 직접 입력 상태에 맞게 버튼과 입력칸을 다시 칠한다.
    /// </summary>
    private Action CreateDirectTimeRow(RectTransform popup, DirectTimeInput direct, Action repaintOptions,
        float bottom, float top)
    {
        RectTransform row = CreateRect("DirectRow", popup);
        SetRect(row, new Vector2(0.08f, bottom), new Vector2(0.92f, top));

        int value = Mathf.Clamp(direct.GetMinutes(), direct.Min, direct.Max);
        // 입력칸은 버튼과 위아래 높이가 같고, "분" 글자의 오른쪽 끝이 위 버튼들의 오른쪽 끝(줄 끝)에 맞는다.
        TMP_InputField hourInput = CreateMenuTimeInput(row, "DirectHour",
            value / 60, MaxMenuTimeHours, 0.365f, 0.627f, fillHeight: true);
        CreateMenuTimeUnit(row, "DirectHourUnit", "시간", 0.639f, 0.70f);
        TMP_InputField minuteInput = CreateMenuTimeInput(row, "DirectMinute",
            value % 60, MaxMenuTimeMinutes, 0.704f, 0.966f, fillHeight: true);
        CreateMenuTimeUnit(row, "DirectMinuteUnit", "분", 0.95f, 1f, TextAlignmentOptions.MidlineRight);

        int Total()
        {
            int hours = Mathf.Clamp(ParseNumber(hourInput.text, 0), 0, MaxMenuTimeHours);
            int minutes = Mathf.Clamp(ParseNumber(minuteInput.text, 0), 0, MaxMenuTimeMinutes);
            return Mathf.Clamp(hours * 60 + minutes, direct.Min, direct.Max);
        }

        Button directButton = null;
        void PaintDirect()
        {
            bool active = direct.IsActive();
            directButton.GetComponentInChildren<TMP_Text>().text = (active ? "* " : string.Empty) + "직접 입력";
            directButton.GetComponent<Image>().color = active ? WizardSkin.Blue : WizardSkin.Option;
            foreach (TMP_InputField input in new[] { hourInput, minuteInput })
            {
                input.interactable = active;
                CanvasGroup group = input.GetComponent<CanvasGroup>();
                if (group == null) group = input.gameObject.AddComponent<CanvasGroup>();
                group.alpha = active ? 1f : 0.45f;
            }
        }

        directButton = CreateButton("DirectInput", row, "직접 입력", WizardSkin.Option, () =>
        {
            direct.SetMinutes(Total());
            repaintOptions();
            hourInput.ActivateInputField();
        }, OverlayFontSize(17f));
        SetRect(directButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.34f, 1f));

        // 치는 대로 저장하고, 입력을 마치면 범위 안으로 맞춘다. 예: 24시간 30분 → 24시간 0분
        void Save(string _)
        {
            if (!direct.IsActive()) return;
            direct.SetMinutes(Total());
            // 왼쪽 위 현재 값도 치는 대로 바뀌게 다시 칠한다.
            repaintOptions();
        }
        void Normalize(string _)
        {
            int total = Total();
            hourInput.SetTextWithoutNotify((total / 60).ToString());
            minuteInput.SetTextWithoutNotify((total % 60).ToString());
            Save(null);
        }
        hourInput.onValueChanged.AddListener(Save);
        minuteInput.onValueChanged.AddListener(Save);
        hourInput.onEndEdit.AddListener(Normalize);
        minuteInput.onEndEdit.AddListener(Normalize);

        return PaintDirect;
    }

    private void ShowNoticeOverlay(string message)
    {
        if (wizardRoot == null) return;

        RectTransform popup = CreateDismissableModal(PopulationNoticeOverlayName, "NoticePopup",
            new Vector2(0.30f, 0.36f), new Vector2(0.70f, 0.64f), out RectTransform overlay);

        TMP_Text title = CreateText("NoticeTitle", popup, "알림", OverlayFontSize(22f),
            WizardSkin.Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.94f));

        TMP_Text body = CreateText("NoticeMessage", popup, message, OverlayFontSize(17f),
            WizardSkin.Ink, TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(body.rectTransform, new Vector2(0.06f, 0.34f), new Vector2(0.94f, 0.74f));

        CreateModalConfirmButton(popup, overlay, 0.08f, 0.28f);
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

        int restaurantCount = PlayerPrefs.GetInt("RestaurantCount", 0);
        int maximumGuests = PopulationGuestCalculator.MaxGuestsUpperBound;
        HashSet<string> correctionFlags = LoadGuestCorrectionFlags();
        ApplyTimeInputMode(correctionFlags);
        ApplyDayInputMode(correctionFlags);
        PopulationGuestCorrections corrections = PopulationGuestCorrections.FromFlags(
            correctionFlags);
        PopulationGuestCalculation calculation = PopulationGuestCalculator.Calculate(
            populationBasis, restaurantCount, maximumGuests, corrections);
        int totalGuests = calculation.GuestCount;
        if (sourceMode == PopulationGuestCalculator.SourceModeManual)
        {
            int manualBase = Mathf.Clamp(
                PlayerPrefs.GetInt(ManualGuestCountKey,
                    Mathf.Max(calculation.BaseGuestCount,
                        PopulationGuestCalculator.ManualGuestsLowerBound)),
                PopulationGuestCalculator.ManualGuestsLowerBound,
                PopulationGuestCalculator.ManualGuestsUpperBound);
            totalGuests = CalculateManualAppliedGuests(manualBase);
            PlayerPrefs.SetInt(ManualGuestCountKey, manualBase);
        }

        bool populationMissing = databasePopulation <= 0 &&
            sourceMode != PopulationGuestCalculator.SourceModeManual;
        // 불러오는 중에는 안내(파랑), 실패했을 때만 경고(빨강)로 보여준다.
        bool populationLoading = PlayerPrefs.GetString(
            BlockEditorPopulationConnector.PopulationStatusKey, string.Empty).Contains("불러오는 중");
        bool isSalesMode = sourceMode == PopulationGuestCalculator.SourceModeSales;
        BlockEditorPopulationConnector.CustomerModelStatus customerStatus =
            BlockEditorPopulationConnector.CurrentCustomerStatus;
        bool salesWarning = customerStatus == BlockEditorPopulationConnector.CustomerModelStatus.NotFound ||
                            customerStatus == BlockEditorPopulationConnector.CustomerModelStatus.Failed;
        bool loading = isSalesMode
            ? customerStatus == BlockEditorPopulationConnector.CustomerModelStatus.Loading
            : populationLoading;
        SetPopulationSpinner(loading && currentStep == 0);
        if (currentStep == 0)
            SetNoteTone(isSalesMode ? salesWarning : populationMissing && !populationLoading);
        if (isSalesMode)
        {
            populationResultText.text = BuildSalesGuidance();
        }
        else if (populationMissing)
        {
            populationResultText.text = PlayerPrefs.GetString(
                BlockEditorPopulationConnector.PopulationStatusKey,
                "왼쪽에서 지역을 선택하면 실제 인구수를 불러옵니다.");
        }
        else
        {
            string correctionLabel = FormatGuestSourceSummary();
            string restaurantEstimate = PlayerPrefs.GetInt(
                BlockEditorPopulationConnector.RestaurantCountEstimatedKey, 0) == 1
                ? " (추정치)"
                : string.Empty;
            if (sourceMode == PopulationGuestCalculator.SourceModeManual)
            {
                int manual = PlayerPrefs.GetInt(ManualGuestCountKey, totalGuests);
                populationResultText.text =
                    $"직접 입력 손님 {manual:N0}명 · 적용 손님 {totalGuests:N0}명 ({correctionLabel})";
            }
            else if (sourceMode == PopulationGuestCalculator.SourceModeCore)
            {
                populationResultText.text =
                    $"총인구 {totalPopulation:N0}명 · " +
                    $"핵심고객층({PopulationGuestCalculator.FormatCoreAgeDisplay()}) " +
                    $"{corePopulation:N0}명\n" +
                    $"가맹점 {restaurantCount:N0}개{restaurantEstimate} · 기본 손님 {calculation.BaseGuestCount:N0}명 " +
                    $"-> 적용 손님 {totalGuests:N0}명 ({correctionLabel})";
            }
            else
            {
                populationResultText.text =
                    $"총인구 {totalPopulation:N0}명 (전체 연령)\n" +
                    $"가맹점 {restaurantCount:N0}개{restaurantEstimate} · 기본 손님 {calculation.BaseGuestCount:N0}명 " +
                    $"-> 적용 손님 {totalGuests:N0}명 ({correctionLabel})";
            }
        }

        PlayerPrefs.SetInt("WizardTotalPopulation", totalPopulation);
        PlayerPrefs.DeleteKey("WizardGuestPercent");
        PlayerPrefs.SetInt("WizardTotalGuestCount", totalGuests);
        PlayerPrefs.SetInt(BaseGuestCountKey, calculation.BaseGuestCount);
        PlayerPrefs.SetString(GuestSourceModeKey, sourceMode);
        BlockEditorProjectStorage.ScheduleAutoSave();
        RefreshLiveGuestLabel();
    }

    private void SetPopulationSpinner(bool visible)
    {
        if (populationSpinner != null)
            populationSpinner.gameObject.SetActive(visible);
        if (populationResultText != null)
            Stretch(populationResultText.rectTransform, visible ? 46f : 18f, 12f, 4f, 4f);
    }

    private void SpinPopulationLoader()
    {
        float turn = -280f * Time.unscaledDeltaTime;
        if (populationSpinner != null && populationSpinner.gameObject.activeSelf)
            populationSpinner.Rotate(0f, 0f, turn);
        if (guestRowSpinner != null && guestRowSpinner.gameObject.activeInHierarchy)
            guestRowSpinner.Rotate(0f, 0f, turn);
    }

    private RectTransform CreateLoadingSpinner(string name, RectTransform parent, float left)
    {
        RectTransform spinner = CreatePanel(name, parent, Color.white);
        Image image = spinner.GetComponent<Image>();
        image.sprite = LoadingArcSprite();
        image.color = WizardSkin.Blue;
        image.raycastTarget = false;
        spinner.anchorMin = new Vector2(0f, 0.5f);
        spinner.anchorMax = new Vector2(0f, 0.5f);
        spinner.pivot = new Vector2(0.5f, 0.5f);
        spinner.sizeDelta = new Vector2(18f, 18f);
        spinner.anchoredPosition = new Vector2(left, 0f);
        return spinner;
    }

    private static Sprite loadingArcSprite;

    private static Sprite LoadingArcSprite()
    {
        if (loadingArcSprite != null) return loadingArcSprite;

        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        Color32[] pixels = new Color32[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float outer = size * 0.46f;
        float inner = size * 0.28f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 delta = new Vector2(x, y) - center;
                float distance = delta.magnitude;
                float angle = Mathf.Atan2(delta.y, delta.x);
                bool inArc = angle > -2.4f && angle < 1.5f;
                float alpha = 0f;
                if (inArc)
                {
                    float outerAlpha = Mathf.Clamp01(outer - distance + 0.75f);
                    float innerAlpha = Mathf.Clamp01(distance - inner + 0.75f);
                    alpha = Mathf.Min(outerAlpha, innerAlpha);
                }
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        loadingArcSprite = Sprite.Create(
            texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        loadingArcSprite.hideFlags = HideFlags.HideAndDontSave;
        return loadingArcSprite;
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
        // 팝업 창과 그 머리말도 설문지 스킨처럼 둥근 카드로 보여준다.
        if (name.EndsWith("Popup") || (name == "Header" && parent != null &&
                                       parent.name.EndsWith("Popup")))
        {
            WizardSkin.MakeRounded(image, 10);
            if (name.EndsWith("Popup")) WizardSkin.SoftShadow(rect.gameObject, 0.25f, 6f);
        }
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
        // 설문지 스킨: 흰 바탕 + 빨강(−)/파랑(+) 외곽선 버튼. 예전 스프라이트 인자는 쓰지 않는다.
        Color accent = label == "−" ? (Color)WizardSkin.Red : WizardSkin.Blue;
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = Color.white;
        image.raycastTarget = true;
        WizardSkin.MakeRounded(image, 6);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        WizardSkin.TintTransition(button);
        WizardSkin.AddBorder(rect, accent, 6, 2);

        CreateText("Text", rect, label, 24f, accent,
            TextAlignmentOptions.Center, FontStyles.Bold);
        return button;
    }

    private static float RowPixelHeight(RectTransform parent, float rowHeight)
    {
        float height = parent != null ? parent.rect.height * rowHeight : 0f;
        return height > 1f ? height : 66f;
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
        // 밝은 바탕 버튼(이전 단계 등)은 진한 글자, 그 외는 흰 글자
        Color textColor = color.grayscale > 0.75f ? (Color)WizardSkin.Ink : Color.white;
        CreateText("Text", rect, label, fontSize, textColor,
            TextAlignmentOptions.Center, FontStyles.Bold);
        return button;
    }

    /// <summary>
    /// 버튼/선택 상자의 공통 모양: 둥근 모서리 + 은은한 그림자 + 밝기 틴트.
    /// (예전의 두꺼운 블록 테두리/그림자 대신 설문지 스킨을 입힌다.)
    /// </summary>
    private static void ApplyBlockButtonStyle(GameObject target, Color color)
    {
        Image image = target.GetComponent<Image>();
        if (image != null)
        {
            image.color = color;
            WizardSkin.MakeRounded(image, 8);
        }

        bool lightSurface = color.grayscale > 0.75f;
        WizardSkin.SoftShadow(target, lightSurface ? 0.06f : 0.18f, lightSurface ? 1f : 3f);

        Button button = target.GetComponent<Button>();
        if (button != null) WizardSkin.TintTransition(button);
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

    private Image CreateHourGraphic(Transform parent, string name, Color color, int radius)
    {
        RectTransform rect = CreatePanel(name, parent, color);
        Image image = rect.GetComponent<Image>();
        WizardSkin.MakeRounded(image, radius);
        return image;
    }

    private Image CreateHourFill(RectTransform track, string name)
    {
        Image image = CreateHourGraphic(track, name, WizardSkin.Blue, 6);
        image.raycastTarget = false;
        return image;
    }

    private RectTransform CreateHourHandle(RectTransform track, string name)
    {
        Image image = CreateHourGraphic(track, name, Color.white, 10);
        image.raycastTarget = true;
        return image.rectTransform;
    }

    private static void PlaceHourSpan(RectTransform fill, float from, float to)
    {
        bool visible = to - from > 0.001f;
        fill.gameObject.SetActive(visible);
        if (!visible) return;
        SetRect(fill, new Vector2(from, 0f), new Vector2(to, 1f));
    }

    private static void PlaceHourHandle(RectTransform handle, int quarter)
    {
        float x = quarter / (float)HourQuarterCount;
        handle.anchorMin = new Vector2(x, 0f);
        handle.anchorMax = new Vector2(x, 1f);
        handle.pivot = new Vector2(0.5f, 0.5f);
        handle.sizeDelta = new Vector2(18f, 18f);
        handle.anchoredPosition = Vector2.zero;
    }

    private sealed class HourHandleDrag : MonoBehaviour,
        IPointerDownHandler, IDragHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        static readonly Color HoverColor = new Color(0.9607843f, 0.9607843f, 0.9607843f, 1f);
        static readonly Color PressedColor = new Color(0.78431374f, 0.78431374f, 0.78431374f, 1f);
        const float FadeDuration = 0.1f;

        public RectTransform Track;
        public Action<int> OnMove;
        public Action OnRelease;

        Image graphic;
        bool hovered;
        bool pressed;
        Color displayed = Color.white;
        Color tweenFrom = Color.white;
        Color tweenTo = Color.white;
        float tween;

        void Awake()
        {
            graphic = GetComponent<Image>();
            if (graphic == null) return;
            displayed = graphic.color;
            tweenFrom = displayed;
            tweenTo = displayed;
        }

        void Update()
        {
            if (graphic == null || displayed == tweenTo) return;
            tween += FadeDuration <= 0f ? 1f : Time.unscaledDeltaTime / FadeDuration;
            displayed = Color.Lerp(tweenFrom, tweenTo, Mathf.Clamp01(tween));
            graphic.color = displayed;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            ApplyTint();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            ApplyTint();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = true;
            ApplyTint();
            Report(eventData);
        }

        public void OnDrag(PointerEventData eventData) => Report(eventData);

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            ApplyTint();
            OnRelease?.Invoke();
        }

        void ApplyTint()
        {
            tweenFrom = displayed;
            tweenTo = pressed ? PressedColor : hovered ? HoverColor : Color.white;
            tween = 0f;
        }

        private void Report(PointerEventData eventData)
        {
            if (Track == null || OnMove == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    Track, eventData.position, eventData.pressEventCamera, out Vector2 local))
                return;
            Rect rect = Track.rect;
            float t = Mathf.InverseLerp(rect.xMin, rect.xMax, local.x);
            int quarter = Mathf.Clamp(Mathf.FloorToInt(t * HourQuarterCount), 0, HourQuarterCount - 1);
            OnMove(quarter);
        }
    }

    private sealed class TimeInputPanelClick : MonoBehaviour, IPointerClickHandler
    {
        public Action OnClick;

        public void OnPointerClick(PointerEventData eventData) => OnClick?.Invoke();
    }

    private sealed class TimeInputPanelHover : MonoBehaviour
    {
        public RectTransform Slots;
        public RectTransform Range;
        public Action Refresh;
        public Action Tick;
        public bool SlotsHot;
        public bool RangeHot;

        void Update()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;
            Vector2 pointer = Mouse.current != null
                ? Mouse.current.position.ReadValue()
                : (Vector2)Input.mousePosition;
            bool slotsHot = Slots != null &&
                RectTransformUtility.RectangleContainsScreenPoint(Slots, pointer, cam);
            bool rangeHot = Range != null &&
                RectTransformUtility.RectangleContainsScreenPoint(Range, pointer, cam);
            if (slotsHot != SlotsHot || rangeHot != RangeHot)
            {
                SlotsHot = slotsHot;
                RangeHot = rangeHot;
                Refresh?.Invoke();
            }
            Tick?.Invoke();
        }
    }
}

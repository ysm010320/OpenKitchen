using System;
using System.Collections.Generic;
using System.Linq;
using NodeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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
        "서빙 및 식사 설정"
    };

    private static readonly string[] StepDescriptions =
    {
        "전체 인원에서 실제 방문할 손님의 비율과 성별 비율을 계산해요.",
        "입장한 손님을 빈 테이블에 배정하는 방식을 정해요.",
        "손님이 주문할 메뉴와 주문 방식을 확인해요.",
        "주방에서 음식을 만드는 시간과 수량을 정해요.",
        "완성된 음식을 서빙하고 식사하는 시간을 정해요."
    };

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

    private void OnEnable()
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

        wizardRoot = CreatePanel("WizardSettingsRoot", transform,
            new Color32(112, 146, 176, 255));
        Stretch(wizardRoot, 22f, 22f, 22f, 22f);

        RectTransform header = CreatePanel("WizardHeader", wizardRoot,
            new Color32(183, 144, 67, 255));
        SetRect(header, new Vector2(0.04f, 0.86f), new Vector2(0.96f, 0.96f));
        CreateText("Title", header, "레스토랑 운영 설정", 28f,
            Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

        stepCounter = CreateText("StepCounter", wizardRoot, "1 / 5", 18f,
            new Color32(39, 62, 92, 255), TextAlignmentOptions.Center, FontStyles.Bold);
        SetRect(stepCounter.rectTransform, new Vector2(0.38f, 0.79f),
            new Vector2(0.62f, 0.85f));

        RectTransform card = CreatePanel("StepCard", wizardRoot,
            new Color32(231, 233, 241, 255));
        SetRect(card, new Vector2(0.08f, 0.20f), new Vector2(0.92f, 0.79f));

        cardTitle = CreateText("StepTitle", card, string.Empty, 26f,
            new Color32(14, 42, 83, 255), TextAlignmentOptions.Center, FontStyles.Bold);
        SetRect(cardTitle.rectTransform, new Vector2(0.06f, 0.80f),
            new Vector2(0.94f, 0.96f));

        cardDescription = CreateText("StepDescription", card, string.Empty, 16f,
            new Color32(70, 76, 91, 255), TextAlignmentOptions.Center, FontStyles.Normal);
        SetRect(cardDescription.rectTransform, new Vector2(0.06f, 0.69f),
            new Vector2(0.94f, 0.81f));

        populationResultText = CreateText("PopulationResult", card, string.Empty, 16f,
            new Color32(202, 79, 71, 255), TextAlignmentOptions.Center, FontStyles.Bold);
        SetRect(populationResultText.rectTransform, new Vector2(0.06f, 0.61f),
            new Vector2(0.94f, 0.70f));

        selectionHintText = CreateText("SelectionHint", card,
            "▼ 가운데 버튼을 누르면 전체 선택 목록을 볼 수 있어요.", 15f,
            new Color32(48, 91, 130, 255), TextAlignmentOptions.Center, FontStyles.Bold);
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

        PlayerPrefs.SetInt("RestaurantWizardCompleted", 1);
        PlayerPrefs.Save();
        if (nextButtonText != null) nextButtonText.text = "설정 저장됨";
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
        nextButtonText.text = currentStep == StepTitles.Length - 1 ? "설정 완료" : "다음";
        populationResultText.gameObject.SetActive(currentStep == 0);
        selectionHintText.gameObject.SetActive(currentStep != 0);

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
                return new List<string[]> {
                    new[] { "전체 인원수", "100명", "10명", "20명", "30명", "50명", "200명", "300명", "500명" },
                    new[] { "방문 손님 비율", "30%", "10%", "20%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" },
                    new[] { "남성 비율", "50%", "0%", "10%", "20%", "30%", "40%", "60%", "70%", "80%", "90%", "100%" },
                    new[] { "손님 생성 간격", "5초", "1초", "3초", "10초", "15초", "20초", "30초", "60초" }
                };
            case 1:
                return new List<string[]> {
                    new[] { "착석 방식", "빈 테이블 자동 배정", "가까운 테이블 우선", "큰 테이블 우선" },
                    new[] { "합석 허용", "사용 안 함", "사용" },
                    new[] { "대기 허용", "사용", "사용 안 함" }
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
                    new[] { "주문 방식", "테이블에서 주문", "카운터에서 주문", "자동 주문" },
                    menuDefinition.ToArray(),
                    new[] { "주문 대기", "10초", "20초", "30초", "45초", "60초" }
                };
            case 3:
                return new List<string[]> {
                    new[] { "평균 조리 시간", "5초", "10초", "15초", "20초", "30초", "45초" },
                    new[] { "동시 조리", "1개", "2개", "3개", "4개", "5개" },
                    new[] { "조리 순서", "주문 순서대로", "조리시간 짧은 순", "테이블 순서대로" }
                };
            default:
                return new List<string[]> {
                    new[] { "서빙 방식", "완성 즉시 자동 서빙", "직접 서빙", "테이블 순서대로" },
                    new[] { "평균 식사 시간", "20초", "30초", "40초", "60초", "90초", "120초" },
                    new[] { "퇴장 방식", "식사 후 자동 퇴장", "계산 후 퇴장" }
                };
        }
    }

    private void CreateSettingRow(RectTransform parent, string[] definition,
        int index, int count)
    {
        string label = definition[0];
        string[] options = definition.Length > 1
            ? new ArraySegment<string>(definition, 1, definition.Length - 1).ToArray()
            : new[] { "설정 없음" };
        float rowHeight = 1f / Mathf.Max(1, count);
        float top = 1f - index * rowHeight;
        RectTransform row = CreatePanel($"SettingRow_{index}", parent,
            new Color32(204, 213, 225, 255));
        SetRect(row, new Vector2(0f, top - rowHeight + 0.025f),
            new Vector2(1f, top - 0.025f));

        TMP_Text labelText = CreateText("Label", row, label, 17f,
            new Color32(20, 50, 88, 255), TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetRect(labelText.rectTransform, new Vector2(0.05f, 0.12f),
            new Vector2(0.45f, 0.88f));

        Button minusButton = CreateButton("Minus", row, "−",
            new Color32(231, 76, 105, 255), null);
        SetRect(minusButton.GetComponent<RectTransform>(),
            new Vector2(0.47f, 0.17f), new Vector2(0.55f, 0.83f));

        Color stepColor = GetStepColor(currentStep);
        RectTransform valueBox = CreatePanel("ValueBox", row, stepColor);
        SetRect(valueBox, new Vector2(0.56f, 0.15f), new Vector2(0.86f, 0.85f));
        Button valueButton = valueBox.gameObject.AddComponent<Button>();
        valueButton.targetGraphic = valueBox.GetComponent<Image>();
        ApplyBlockButtonStyle(valueBox.gameObject, stepColor);
        TMP_Text valueText = CreateText("Value", valueBox, string.Empty, 16f,
            Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

        Button plusButton = CreateButton("Plus", row, "+",
            new Color32(20, 199, 120, 255), null);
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
            PlayerPrefs.Save();
            if (currentStep == 0) UpdatePopulationCalculation();
        };

        valueText.text = options[selectedIndex] + "  ▼";
        PlayerPrefs.SetString(key + "_Value", options[selectedIndex]);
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
    }

    private void ShowSelectionPanel(string title, string[] options,
        int selectedIndex, Action<int> onSelected)
    {
        Transform oldPanel = wizardRoot.Find("SelectionOverlay");
        if (oldPanel != null) Destroy(oldPanel.gameObject);

        RectTransform overlay = CreatePanel("SelectionOverlay", wizardRoot,
            new Color(0.05f, 0.08f, 0.13f, 0.72f));
        Stretch(overlay, 0f, 0f, 0f, 0f);
        overlay.SetAsLastSibling();

        RectTransform popup = CreatePanel("SelectionPopup", overlay,
            new Color32(232, 234, 241, 255));
        SetRect(popup, new Vector2(0.20f, 0.12f), new Vector2(0.80f, 0.88f));

        RectTransform popupHeader = CreatePanel("Header", popup,
            new Color32(183, 144, 67, 255));
        SetRect(popupHeader, new Vector2(0f, 0.84f), Vector2.one);
        CreateText("Title", popupHeader, title + " 선택", 22f, Color.white,
            TextAlignmentOptions.Center, FontStyles.Bold);

        Button close = CreateButton("Close", popupHeader, "×",
            new Color32(231, 76, 105, 255), () => Destroy(overlay.gameObject));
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
                });

            float top = 1f - i * rowHeight;
            SetRect(optionButton.GetComponent<RectTransform>(),
                new Vector2(0f, top - rowHeight + 0.02f),
                new Vector2(1f, top - 0.02f));
        }
    }

    private void UpdatePopulationCalculation()
    {
        if (populationResultText == null) return;

        int population = ReadWizardNumber(0, 100);
        int guestPercent = Mathf.Clamp(ReadWizardNumber(1, 30), 0, 100);
        int malePercent = Mathf.Clamp(ReadWizardNumber(2, 50), 0, 100);
        int interval = Mathf.Clamp(ReadWizardNumber(3, 5), 1, 60);

        int totalGuests = Mathf.Max(0,
            Mathf.RoundToInt(population * guestPercent / 100f));
        int maleGuests = Mathf.Clamp(
            Mathf.RoundToInt(totalGuests * malePercent / 100f),
            0,
            totalGuests);
        int femaleGuests = totalGuests - maleGuests;

        populationResultText.text =
            $"{population}명 × {guestPercent}% = 총 {totalGuests}명  " +
            $"(남성 {maleGuests}명 / 여성 {femaleGuests}명)";

        PlayerPrefs.SetInt("WizardTotalPopulation", population);
        PlayerPrefs.SetFloat("WizardGuestPercent", guestPercent);
        PlayerPrefs.SetFloat("WizardMalePercent", malePercent);
        PlayerPrefs.SetFloat("WizardSpawnInterval", interval);
        PlayerPrefs.SetInt("WizardTotalGuestCount", totalGuests);
        PlayerPrefs.SetInt("WizardMaleGuestCount", maleGuests);
        PlayerPrefs.SetInt("WizardFemaleGuestCount", femaleGuests);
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

    private Button CreateButton(string name, Transform parent, string label,
        Color color, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = CreatePanel(name, parent, color);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        ApplyBlockButtonStyle(rect.gameObject, color);
        if (action != null) button.onClick.AddListener(action);
        CreateText("Text", rect, label, 18f, Color.white,
            TextAlignmentOptions.Center, FontStyles.Bold);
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

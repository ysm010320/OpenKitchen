using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NodeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 블록 에디터 상단의 식당 정보 UI를 PlayerPrefs와 메뉴 블록에 연결합니다.
/// 씬 오브젝트 이름을 사용하므로 Inspector 수동 연결 없이 동작합니다.
/// </summary>
public sealed class BlockEditorRestaurantProfile : MonoBehaviour
{
    // 메인 메뉴 "새 식당 만들기"에서 입력하는 프로젝트 이름("ProjectName")과는
    // 별개의 값입니다. 이 키는 위자드/블록에디터 안에서 직접 입력하는
    // 식당 표시 이름을 저장합니다.
    public const string RestaurantNameKey = "RestaurantDisplayName";
    public const string LocationSidoKey = "RestaurantLocationSido";
    public const string LocationSigunguKey = "RestaurantLocationSigungu";
    public const string LocationDetailKey = "RestaurantLocationDetail";
    public const string MenuCatalogKey = "RestaurantMenuCatalog";

    [Serializable]
    private class MenuIngredientEntry
    {
        public string displayName;
        public string source;
        public string itemCd;
        public float grams;
    }

    [Serializable]
    private class MenuEntry
    {
        public string name;
        public int price;
        public float foodCostRatio;
        public List<MenuIngredientEntry> ingredients = new List<MenuIngredientEntry>();
        // 기록 탭 전용: true면 지운 재료 한 개의 기록(name = 재료 이름, ingredients[0] = 그 재료)
        public bool isIngredient;
        // 기록 탭 전용: 지운 재료가 들어 있던 메뉴 이름(복구할 메뉴를 찾을 때 쓴다)
        public string ownerMenu;
    }

    [Serializable]
    private class MenuCatalog
    {
        public List<MenuEntry> items = new List<MenuEntry>();
        public List<MenuEntry> archived = new List<MenuEntry>();
    }

    private TMP_InputField restaurantNameInput;
    private readonly List<TMP_InputField> menuNameInputs = new List<TMP_InputField>();
    private readonly List<TMP_InputField> menuPriceInputs = new List<TMP_InputField>();
    private Transform menuRowsParent;
    private GameObject menuRowTemplate;
    private readonly List<MenuEntry> archivedMenus = new List<MenuEntry>();
    private Transform menuArchiveContent;
    private GameObject menuArchiveEmpty;
    private GameObject menuArchiveViewport;
    private TMP_FontAsset menuFont;
    private Material menuFontMaterial;
    private Transform ingredBox;
    private GameObject ingredPanelTemplate;
    private GameObject ingredBlocker;
    private int knownMenuInputCount = -1;
    private bool menuRowButtonsBound;
    private bool ingredPanelsInitialized;
    private bool ingredWarmUpStarted;
    private IngredientApiClient ingredientApiClient;
    private CostRecIcons costRecIcons;
    private int recommendRequestId;
    private Coroutine recommendRoutine;
    private Coroutine applyMenusRoutine;
    private readonly Dictionary<string, IngredientResponse> ingredientPriceCache =
        new Dictionary<string, IngredientResponse>();
    private readonly HashSet<string> ingredientPriceInFlight = new HashSet<string>();
    private readonly HashSet<string> ingredientPriceFailed = new HashSet<string>();

    private const int MaxIngredRows = 10;
    private const string MenuRowObjectName = "Inputs_Panel";
    private const string IngredBoxObjectName = "Ingred_box";
    private const string IngredPanelObjectName = "Ingred_Panel";
    private const string IngredButtonObjectName = "Ingred_Button";
    private const string IngredBlockerObjectName = "Ingred_Blocker";
    private const string IngredInputFieldObjectName = "ingred_inputField";
    private const string IngredPlaceholderOption = "재료선택";
    private const string IngredRowObjectName = "Ingred_Inputs_Panel";
    private const string IngredRowParentName = "Ingred_Scroll_Content_Panel";
    private const string AddIngredButtonName = "AddIngred_Button";
    private const string RemoveIngredButtonName = "RemoveIngred_Button";
    private const string WeightInputName = "weight_inputField";
    private const string CostRecImageName = "Cost_Rec_Image";
    private const string FoodCostRatioLabelName = "FoodCostRatioLabel";
    private const string IngredScrollPanelName = "Ingred_Scroll_Panel";
    private const string IngredTabBarName = "IngredTabBar";
    private const string IngredMaterialsTabName = "IngredMaterialsTab";
    private const string IngredCostTabName = "IngredCostTab";
    private const string IngredModelTabName = "IngredModelTab";
    private const string IngredCostPageName = "IngredCostPage";
    private const string IngredModelPageName = "IngredModelPage";
    private const string FoodCostRatioSliderName = "FoodCostRatioSlider";
    private const string FoodCostRatioValueName = "FoodCostRatioValue";
    private const string IngredAlertListName = "IngredAlertList";
    private const string PriceAlertRowName = "PriceAlertRow";
    private const string FoodCostRatioAlertRowName = "FoodCostRatioAlertRow";
    private const float IngredTabBarTop = 10f;
    private const float IngredTabBarHeight = 36f;
    private const string HiddenMenuRowTemplateName = "MenuRowTemplateHidden";
    private const string HiddenIngredPanelTemplateName = "IngredPanelTemplateHidden";
    private const string MenuTabBarName = "MenuTabBar";
    private const string MenuListTabName = "MenuListTab";
    private const string MenuArchiveTabName = "MenuArchiveTab";
    private const string MenuIndustryTabName = "MenuIndustryTab";
    private const string MenuArchivePageName = "MenuArchivePage";
    private const string MenuIndustryPageName = "MenuIndustryPage";
    private const string MenuArchiveClearButtonName = "MenuArchiveClearButton";
    private const string MenuPanelName = "Menu_Panel";
    private const float MenuTabBarTop = 8f;
    private const float MenuTabBarHeight = 32f;
    private const float MenuDeleteButtonTop = 44f;
    private const float MenuListTopInset = 78f;
    private const float MenuArchiveSideInset = 16f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallInBlockEditor()
    {
        // RuntimeInitializeOnLoadMethod만으로는 최초 씬 로드 때만 실행되어
        // 돌아가기 -> 불러오기로 씬을 재진입해도 재생성되지 않는다.
        // sceneLoaded에 구독해 씬을 다시 열 때마다 재설치를 시도한다.
        SceneManager.sceneLoaded += OnSceneLoadedForInstall;
        TryInstallInBlockEditor();
    }

    private static void OnSceneLoadedForInstall(Scene scene, LoadSceneMode mode)
    {
        TryInstallInBlockEditor();
    }

    private static void TryInstallInBlockEditor()
    {
        if (SceneManager.GetActiveScene().name != "BlockEditor" ||
            FindFirstObjectByType<BlockEditorRestaurantProfile>() != null)
            return;

        new GameObject("BlockEditorRestaurantProfile")
            .AddComponent<BlockEditorRestaurantProfile>();
    }

    private void Start()
    {
        // 메뉴·재료 줄을 복제하기 전에 씬의 왼쪽·재료 패널을 지금 테마(밝게/어둡게) 색으로 칠합니다.
        GameObject nodeCanvas = GameObject.Find("NodeCanvas");
        if (nodeCanvas != null) WizardTheme.ApplyToScenePanels(nodeCanvas.transform);

        EnsureIngredientApiClient();
        EnsureAllMenuNameFields();
        FindAndBindUI();
        BindSaveAndRunButtons();
        BeginIngredPanelWarmUp();
        HideAllCostRecImages();
        StartCoroutine(StartLoadSequence());
    }

    private IEnumerator StartLoadSequence()
    {
        yield return null;

        if (PlayerPrefs.GetInt(BlockEditorProjectStorage.PendingLoadKey, 0) == 1 ||
            BlockEditorProjectStorage.WasPendingLoadConsumed())
            yield break;

        LoadProfileIntoUI();
        BlockEditorWizardPanel wizard =
            FindFirstObjectByType<BlockEditorWizardPanel>();
        if (wizard != null)
            wizard.RefreshCurrentStep();
        ApplyMenusToBlocks();
        SchedulePriceRecommend();
    }

    private void Update()
    {
        EnsureMenuRowsParentResolved();
        if (!menuRowButtonsBound)
            BindMenuRowButtons();

        int count = CountMenuRowInputs();
        if (count != knownMenuInputCount)
        {
            FindAndBindMenuInputs();
            ApplyMenusToBlocks();
        }
    }

    private void OnDisable()
    {
        if (BlockEditorProjectStorage.ShouldSkipDisableSave())
            return;

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName != "BlockEditor" && sceneName != "BlockEditorWizard")
            return;

        if (!Application.isPlaying)
        {
            BlockEditorProjectStorage.SaveSnapshotFromPrefsOnly();
            return;
        }

        BlockEditorProjectStorage.SaveAll();
    }

    public void EnsureUiBound()
    {
        FindAndBindUI();
    }

    private void FindAndBindUI()
    {
        restaurantNameInput = FindInput("RestaurantName_InputField");
        ResolveMenuRowsParent();
        ResolveIngredRefs();
        FindAndBindMenuInputs();
        BindMenuRowButtons();
        EnsureMenuLimitLabel();
        EnsureMenuArchiveUi();

        if (restaurantNameInput != null)
            restaurantNameInput.onValueChanged.AddListener(_ => OnProfileFieldChanged());
    }

    private void FindAndBindMenuInputs()
    {
        foreach (TMP_InputField input in menuNameInputs)
            if (input != null) input.onValueChanged.RemoveListener(OnMenuNameChanged);
        foreach (TMP_InputField input in menuPriceInputs)
            if (input != null) input.onValueChanged.RemoveListener(OnMenuPriceChanged);

        menuNameInputs.Clear();
        menuPriceInputs.Clear();
        ResolveMenuRowsParent();
        ResolveIngredRefs();
        EnsureIngredPanelCount(CountMenuRows());

        foreach (Transform row in GetMenuRows())
        {
            TryGetRowInputs(row, out TMP_InputField nameInput, out TMP_InputField priceInput);
            if (nameInput != null)
            {
                EnsureMenuNameField(nameInput);
                menuNameInputs.Add(nameInput);
            }
            if (priceInput != null) menuPriceInputs.Add(priceInput);
        }

        EnsureAllMenuNameFields();

        foreach (TMP_InputField input in menuNameInputs)
            input.onValueChanged.AddListener(OnMenuNameChanged);
        foreach (TMP_InputField input in menuPriceInputs)
            input.onValueChanged.AddListener(OnMenuPriceChanged);
        knownMenuInputCount = menuNameInputs.Count + menuPriceInputs.Count;
        BindIngredButtons();
    }

    private static void EnsureAllMenuNameFields()
    {
        foreach (TMP_InputField input in UnityEngine.Object.FindObjectsByType<TMP_InputField>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (input != null && input.gameObject.name.Contains("Menu_InputField"))
                EnsureMenuNameField(input);
        }
    }

    private static void EnsureMenuNameField(TMP_InputField input)
    {
        if (input == null)
            return;

        // 11자 제한 + 한글 IME + Backspace에서 TMP가 caret를 문자열 밖으로 밀어
        // ArgumentOutOfRangeException을 냅니다. 0은 제한 없음입니다.
        input.characterLimit = 0;
        input.richText = false;
    }

    private void OnMenuNameChanged(string _)
    {
        SaveProfile();
        BlockEditorProjectStorage.ScheduleAutoSave();
        ScheduleApplyMenus();
    }

    private void OnMenuPriceChanged(string _)
    {
        SaveProfile();
        BlockEditorProjectStorage.ScheduleAutoSave();
        SchedulePriceRecommend();
    }

    private void OnProfileFieldChanged()
    {
        SaveProfile();
        BlockEditorProjectStorage.ScheduleAutoSave();
    }

    public void SaveProfile()
    {
        if (restaurantNameInput != null)
        {
            string value = restaurantNameInput.text.Trim();
            if (string.IsNullOrEmpty(value))
                PlayerPrefs.DeleteKey(RestaurantNameKey);
            else
                PlayerPrefs.SetString(RestaurantNameKey, value);
        }

        PlayerPrefs.SetString(MenuCatalogKey, JsonUtility.ToJson(BuildCatalog()));
    }

    public void ApplyMenusToBlocks()
    {
        string[] menuOptions = GetSimulationMenuOptions();
        if (menuOptions.Length == 0) return;

        foreach (BlockNode block in FindObjectsByType<BlockNode>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (block != null && block.blockType == "GuestOrder")
                block.SetMenuOptions(menuOptions);
        }
    }

    public static void SaveAndApplyCurrent()
    {
        BlockEditorProjectStorage.SaveAll();
    }

    public static string[] GetSavedSimulationMenuOptions()
    {
        string json = PlayerPrefs.GetString(MenuCatalogKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        MenuCatalog catalog = JsonUtility.FromJson<MenuCatalog>(json);
        if (catalog == null || catalog.items == null) return Array.Empty<string>();
        return catalog.items
            .Where(item => item != null && !string.IsNullOrWhiteSpace(item.name))
            .Select(item => item.name.Trim() + ":10")
            .Distinct()
            .ToArray();
    }

    private string[] GetSimulationMenuOptions()
    {
        string[] current = BuildCatalog().items
            .Where(item => !string.IsNullOrWhiteSpace(item.name))
            .Select(item => item.name.Trim() + ":10")
            .Distinct()
            .ToArray();
        return current.Length > 0 ? current : GetSavedSimulationMenuOptions();
    }

    private MenuCatalog BuildCatalog()
    {
        MenuCatalog catalog = new MenuCatalog();
        EnsureMenuRowsParentResolved();
        int rowIndex = 0;
        foreach (Transform row in GetMenuRows())
        {
            TryGetRowInputs(row, out TMP_InputField nameInput, out TMP_InputField priceInput);
            string menuName = nameInput != null ? nameInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(menuName))
            {
                rowIndex++;
                continue;
            }
            int price = 0;
            if (priceInput != null)
                int.TryParse(priceInput.text.Trim(), out price);
            catalog.items.Add(new MenuEntry
            {
                name = menuName,
                price = Mathf.Max(0, price),
                foodCostRatio = ReadFoodCostRatio(GetIngredPanelAt(rowIndex)),
                ingredients = CollectIngredients(GetIngredPanelAt(rowIndex))
            });
            rowIndex++;
        }

        catalog.archived = new List<MenuEntry>(archivedMenus);
        return catalog;
    }

    public void LoadProfileIntoUI()
    {
        EnsureUiBound();

        if (restaurantNameInput != null)
            restaurantNameInput.SetTextWithoutNotify(
                PlayerPrefs.GetString(RestaurantNameKey, restaurantNameInput.text));

        string json = PlayerPrefs.GetString(MenuCatalogKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
        {
            ApplyBuiltinMenus();
            return;
        }
        MenuCatalog catalog = JsonUtility.FromJson<MenuCatalog>(json);
        if (catalog == null)
            return;
        if (catalog.items == null)
            catalog.items = new List<MenuEntry>();

        ReplaceArchivedMenus(catalog.archived);

        int targetRows = Mathf.Max(0, catalog.items.Count);
        EnsureMenuRowCount(targetRows);
        FindAndBindMenuInputs();

        int rowIndex = 0;
        foreach (Transform row in GetMenuRows())
        {
            TryGetRowInputs(row, out TMP_InputField nameInput, out TMP_InputField priceInput);
            Transform ingredPanel = GetIngredPanelAt(rowIndex);
            if (rowIndex < catalog.items.Count)
            {
                nameInput?.SetTextWithoutNotify(catalog.items[rowIndex].name ?? string.Empty);
                priceInput?.SetTextWithoutNotify(catalog.items[rowIndex].price.ToString());
                ApplyIngredientsToPanel(ingredPanel, catalog.items[rowIndex].ingredients);
                ApplyFoodCostRatio(ingredPanel, catalog.items[rowIndex].foodCostRatio);
            }
            else
            {
                nameInput?.SetTextWithoutNotify(string.Empty);
                priceInput?.SetTextWithoutNotify(string.Empty);
                ApplyIngredientsToPanel(ingredPanel, null);
                ApplyFoodCostRatio(ingredPanel, 0f);
            }
            rowIndex++;
        }

        if (isActiveAndEnabled && Application.isPlaying)
        {
            StartCoroutine(WarmUpInactiveIngredPanels());
            SchedulePriceRecommend();
        }

        EnsureMenuArchiveUi();
        ShowMenuArchive(false);
        RefreshMenuArchiveList();
    }

    private void ApplyBuiltinMenus()
    {
        ReplaceArchivedMenus(null);
        EnsureMenuRowCount(2);
        EnsureIngredPanelCount(2);
        FindAndBindMenuInputs();
        FillIngredDropdowns();

        List<Transform> rows = new List<Transform>(GetMenuRows());
        ApplyBuiltinMenu(rows, 0, "갈비김치찌개", 10000, BuiltinStewIngredients());
        ApplyBuiltinMenu(rows, 1, "공기밥", 1000, null);

        if (isActiveAndEnabled && Application.isPlaying)
        {
            StartCoroutine(WarmUpInactiveIngredPanels());
            SchedulePriceRecommend();
        }

        EnsureMenuArchiveUi();
        ShowMenuArchive(false);
        RefreshMenuArchiveList();
    }

    private void ApplyBuiltinMenu(
        List<Transform> rows, int index, string menuName, int price, List<MenuIngredientEntry> ingredients)
    {
        if (index < 0 || index >= rows.Count)
            return;

        TryGetRowInputs(rows[index], out TMP_InputField nameInput, out TMP_InputField priceInput);
        nameInput?.SetTextWithoutNotify(menuName);
        priceInput?.SetTextWithoutNotify(price.ToString());
        Transform panel = GetIngredPanelAt(index);
        ApplyIngredientsToPanel(panel, ingredients);
        ApplyFoodCostRatio(panel, 0.30f);
    }

    private static List<MenuIngredientEntry> BuiltinStewIngredients()
    {
        return new List<MenuIngredientEntry>
        {
            new MenuIngredientEntry
            {
                displayName = "돼지 갈비",
                source = "LIVESTOCK",
                itemCd = "28",
                grams = 200f
            },
            new MenuIngredientEntry
            {
                displayName = "배추",
                source = "KAMIS",
                itemCd = "211",
                grams = 130f
            },
            new MenuIngredientEntry
            {
                displayName = "양파",
                source = "KAMIS",
                itemCd = "245",
                grams = 30f
            },
            new MenuIngredientEntry
            {
                displayName = "파",
                source = "KAMIS",
                itemCd = "246",
                grams = 20f
            }
        };
    }

    private void BindSaveAndRunButtons()
    {
        foreach (Button button in FindObjectsByType<Button>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string name = button.gameObject.name;
            if (name == "Apply_Button")
                button.onClick.AddListener(BlockEditorProjectStorage.SaveAllExplicit);
            else if (name == "ReturnToMainMenu_Button")
                button.onClick.AddListener(SaveAndReturnToMainMenu);
        }
    }

    private void SaveAndReturnToMainMenu()
    {
        BlockEditorProjectStorage.SaveAllBeforeSceneChange();
        SceneManager.LoadScene("MainMenu");
    }

    private void ResolveMenuRowsParent()
    {
        if (menuRowsParent == null || menuRowTemplate == null)
        {
            Transform template = FindTransformByName(MenuRowObjectName);
            if (template != null)
            {
                menuRowTemplate = template.gameObject;
                menuRowsParent = template.parent;
            }
        }

        EnsureHiddenMenuRowTemplate();
    }

    // 보이는 줄을 모두 지우면 복제 원본까지 사라지므로, 시작 때 원본을 숨겨 둔다.
    private void EnsureHiddenMenuRowTemplate()
    {
        if (menuRowsParent == null)
            return;

        Transform existing = menuRowsParent.Find(HiddenMenuRowTemplateName);
        if (existing == null)
        {
            Transform visible = null;
            foreach (Transform row in GetMenuRows())
            {
                visible = row;
                break;
            }

            if (visible == null)
                return;

            bool wasActive = visible.gameObject.activeSelf;
            visible.gameObject.SetActive(false);
            GameObject hidden = Instantiate(visible.gameObject, menuRowsParent);
            hidden.name = HiddenMenuRowTemplateName;
            hidden.SetActive(false);
            visible.gameObject.SetActive(wasActive);
            existing = hidden.transform;
        }

        menuRowTemplate = existing.gameObject;
        menuRowTemplate.SetActive(false);
    }

    private void BindMenuRowButtons()
    {
        ResolveMenuRowsParent();

        GameObject addObject = FindTransformByName("AddMenu_Button")?.gameObject
            ?? GameObject.Find("AddMenu_Button");
        Button addButton = addObject != null ? addObject.GetComponent<Button>() : null;
        if (addButton != null)
        {
            addButton.onClick.RemoveListener(AddMenuRow);
            addButton.onClick.AddListener(AddMenuRow);
        }

        GameObject removeObject = FindTransformByName("RemoveMenu_Button")?.gameObject
            ?? GameObject.Find("RemoveMenu_Button");
        Button removeButton = removeObject != null ? removeObject.GetComponent<Button>() : null;
        if (removeButton != null)
        {
            // 위 "− 삭제" 버튼은 메뉴별 삭제 모드를 켜고 끈다(켜지면 "완료").
            removeButton.onClick.RemoveListener(ToggleMenuDeleteMode);
            removeButton.onClick.AddListener(ToggleMenuDeleteMode);
            TMP_Text headerText = removeButton.GetComponentInChildren<TMP_Text>(true);
            if (headerText != null)
                headerText.text = menuDeleteMode ? "완료" : "삭제";
        }

        menuRowButtonsBound = addButton != null || removeButton != null;
    }

    private void AddMenuRow()
    {
        EnsureMenuRowsParentResolved();
        ResolveIngredRefs();

        AddMenuRowInternal(clearInputs: true);
        FindAndBindMenuInputs();
        SchedulePriceRecommend();
    }

    private const string MenuRowDeleteButtonName = "DeleteRow_Button";
    private const float MenuRowDeleteButtonSize = 44f;
    private bool menuDeleteMode;
    // 삭제 모드에서 휴지통 버튼 자리만큼 줄인 메뉴 이름 칸의 원래 너비
    private readonly Dictionary<Transform, float> menuNameWidthsBeforeDelete = new Dictionary<Transform, float>();
    private static Sprite trashIconSprite;

    private void ToggleMenuDeleteMode() => SetMenuDeleteMode(!menuDeleteMode);

    /// <summary>
    /// 메뉴별 삭제 모드. 켜면 메뉴 줄마다 맨 앞에 휴지통 버튼이 나오고(이름 칸은 그만큼 줄어든다),
    /// 위 버튼 글자가 "완료"로 바뀐다. 지운 메뉴는 기록 탭으로 가서 되살릴 수 있다.
    /// </summary>
    private void SetMenuDeleteMode(bool on)
    {
        EnsureMenuRowsParentResolved();
        if (on && CountMenuRows() == 0)
            on = false;
        menuDeleteMode = on;

        Transform header = FindTransformByName("RemoveMenu_Button");
        TMP_Text headerText = header != null ? header.GetComponentInChildren<TMP_Text>(true) : null;
        if (headerText != null)
            headerText.text = on ? "완료" : "삭제";

        foreach (Transform row in new List<Transform>(GetMenuRows()))
            ApplyMenuRowDeleteButton(row, on);
    }

    private void ApplyMenuRowDeleteButton(Transform row, bool on)
    {
        Transform existing = row.Find(MenuRowDeleteButtonName);
        TryGetRowInputs(row, out TMP_InputField nameInput, out _);
        RectTransform nameRect = nameInput != null ? nameInput.GetComponent<RectTransform>() : null;
        HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
        float takenWidth = MenuRowDeleteButtonSize + (layout != null ? layout.spacing : 0f);

        if (on && existing == null)
        {
            RectTransform rect = CreateMenuRowDeleteButton(row);
            rect.SetAsFirstSibling();
            if (nameRect != null)
            {
                menuNameWidthsBeforeDelete[row] = nameRect.sizeDelta.x;
                nameRect.sizeDelta = new Vector2(
                    Mathf.Max(60f, nameRect.sizeDelta.x - takenWidth), nameRect.sizeDelta.y);
            }
        }
        else if (!on && existing != null)
        {
            // 같은 프레임에 이 줄을 복제해도 휴지통이 따라가지 않게 먼저 떼어 낸다.
            existing.SetParent(null, false);
            Destroy(existing.gameObject);
            if (nameRect != null && menuNameWidthsBeforeDelete.TryGetValue(row, out float width))
                nameRect.sizeDelta = new Vector2(width, nameRect.sizeDelta.y);
            menuNameWidthsBeforeDelete.Remove(row);
        }
    }

    private RectTransform CreateMenuRowDeleteButton(Transform row)
    {
        return CreateTrashButton(row, MenuRowDeleteButtonName, () => DeleteMenuRow(row));
    }

    /// <summary>
    /// 휴지통 아이콘이 있는 네모 버튼(메뉴판·재료판 공용). 밝은 바탕에 빨간 테두리와 아이콘(메인메뉴 삭제 버튼과 같은 색).
    /// </summary>
    private static RectTransform CreateTrashButton(
        Transform parent, string objectName, UnityEngine.Events.UnityAction onClick)
    {
        GameObject buttonObject = new GameObject(objectName,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(MenuRowDeleteButtonSize, MenuRowDeleteButtonSize);

        Image image = buttonObject.GetComponent<Image>();
        image.color = WizardTheme.Surface;
        WizardSkin.MakeRounded(image, 6);
        WizardSkin.AddBorder(rect, WizardTheme.Red, 6);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        WizardSkin.TintTransition(button);
        AudioManager.BindButtonClick(button);
        button.onClick.AddListener(onClick);

        GameObject iconObject = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform icon = iconObject.GetComponent<RectTransform>();
        icon.SetParent(rect, false);
        icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
        icon.sizeDelta = new Vector2(26f, 26f);
        Image iconImage = iconObject.GetComponent<Image>();
        iconImage.sprite = TrashIconSprite();
        iconImage.color = WizardTheme.Red;
        iconImage.raycastTarget = false;
        return rect;
    }

    /// <summary>휴지통 모양 그림(흰색, 버튼에서 빨갛게 칠한다): 손잡이, 뚜껑, 몸통 테두리와 세로줄 두 개.</summary>
    private static Sprite TrashIconSprite()
    {
        if (trashIconSprite != null)
            return trashIconSprite;

        const int size = 40;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "MenuTrashIcon",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        Color32[] pixels = new Color32[size * size];
        void Fill(int x0, int y0, int x1, int y1)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    pixels[y * size + x] = new Color32(255, 255, 255, 255);
        }

        Fill(15, 33, 24, 35);   // 손잡이
        Fill(15, 31, 16, 33);
        Fill(23, 31, 24, 33);
        Fill(7, 28, 32, 30);    // 뚜껑
        Fill(10, 4, 11, 25);    // 몸통 왼쪽
        Fill(28, 4, 29, 25);    // 몸통 오른쪽
        Fill(10, 3, 29, 4);     // 몸통 바닥
        Fill(16, 8, 17, 22);    // 안쪽 세로줄
        Fill(22, 8, 23, 22);

        texture.SetPixels32(pixels);
        texture.Apply();
        trashIconSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), 100f);
        trashIconSprite.hideFlags = HideFlags.HideAndDontSave;
        return trashIconSprite;
    }

    /// <summary>그 메뉴 줄 하나를 기록 탭으로 보내고 지운다. 삭제 모드는 계속 켜 둔다.</summary>
    private void DeleteMenuRow(Transform row)
    {
        EnsureMenuRowsParentResolved();
        ResolveIngredRefs();
        int index = IndexOfMenuRow(row);
        if (index < 0)
            return;

        CloseIngredPanel();
        ArchiveMenuRowAt(index);
        menuNameWidthsBeforeDelete.Remove(row);
        DetachAndDestroyRow(row);
        RefreshMenuArchiveList();
        if (CountMenuRows() == 0)
            SetMenuDeleteMode(false);
        Invoke(nameof(RefreshAfterRowRemoved), 0f);
    }

    private void ArchiveMenuRowAt(int index)
    {
        List<Transform> rows = new List<Transform>(GetMenuRows());
        if (index < 0 || index >= rows.Count)
            return;

        TryGetRowInputs(rows[index], out TMP_InputField nameInput, out TMP_InputField priceInput);
        int price = 0;
        if (priceInput != null)
            int.TryParse(priceInput.text.Trim(), out price);

        Transform panel = GetIngredPanelAt(index);
        archivedMenus.Insert(0, new MenuEntry
        {
            name = nameInput != null ? nameInput.text.Trim() : string.Empty,
            price = Mathf.Max(0, price),
            foodCostRatio = ReadFoodCostRatio(panel),
            ingredients = CollectIngredients(panel)
        });
    }

    private void RestoreArchivedMenu(int index)
    {
        if (index < 0 || index >= archivedMenus.Count)
            return;

        MenuEntry entry = archivedMenus[index];
        archivedMenus.RemoveAt(index);

        int before = CountMenuRows();
        AddMenuRowInternal(clearInputs: true);
        if (CountMenuRows() == before)
        {
            archivedMenus.Insert(index, entry);
            RefreshMenuArchiveList();
            return;
        }

        FindAndBindMenuInputs();
        ApplyMenuEntry(CountMenuRows() - 1, entry);
        ShowMenuArchive(false);
        RefreshAfterRowRemoved();
        RefreshMenuArchiveList();
    }

    private void ApplyMenuEntry(int rowIndex, MenuEntry entry)
    {
        if (entry == null)
            return;

        List<Transform> rows = new List<Transform>(GetMenuRows());
        if (rowIndex < 0 || rowIndex >= rows.Count)
            return;

        TryGetRowInputs(rows[rowIndex], out TMP_InputField nameInput, out TMP_InputField priceInput);
        nameInput?.SetTextWithoutNotify(entry.name ?? string.Empty);
        priceInput?.SetTextWithoutNotify(Mathf.Max(0, entry.price).ToString());
        Transform panel = GetIngredPanelAt(rowIndex);
        ApplyIngredientsToPanel(panel, entry.ingredients);
        ApplyFoodCostRatio(panel, entry.foodCostRatio);
    }

    private void ReplaceArchivedMenus(List<MenuEntry> source)
    {
        archivedMenus.Clear();
        if (source == null)
            return;

        foreach (MenuEntry entry in source)
        {
            if (entry != null)
                archivedMenus.Add(entry);
        }
    }

    private void EnsureMenuRowCount(int targetCount)
    {
        EnsureMenuRowsParentResolved();
        ResolveIngredRefs();
        if (menuRowTemplate == null || menuRowsParent == null) return;

        targetCount = Mathf.Max(0, targetCount);

        // Destroy()는 실제 자식 제거를 프레임 종료 시점까지 지연시키므로,
        // CountMenuRows()를 조건으로 사용하는 while 루프는 같은 프레임 안에서
        // 절대 줄어들지 않는 값을 계속 비교하게 되어 무한 루프에 빠진다.
        // 그래서 늘릴 때는 즉시 반영되는 Instantiate만 루프 조건으로 쓰고,
        // 줄일 때는 한 번 스냅샷을 뜬 뒤 그 개수만큼만 정확히 제거한다.
        while (CountMenuRows() < targetCount)
            AddMenuRowInternal(clearInputs: true);

        List<Transform> rows = new List<Transform>();
        foreach (Transform row in GetMenuRows())
            rows.Add(row);

        for (int i = rows.Count - 1; i >= targetCount; i--)
            DetachAndDestroyRow(rows[i]);

        EnsureIngredPanelCount(CountMenuRows());
    }

    private void AddMenuRowInternal(bool clearInputs)
    {
        if (menuRowTemplate == null || menuRowsParent == null) return;
        // 메뉴를 늘릴 때는 삭제 모드를 끈다(복제한 줄에 휴지통이 따라가지 않게).
        if (menuDeleteMode)
            SetMenuDeleteMode(false);
        // 재료판도 복제되므로 재료 삭제 모드 휴지통이 따라가지 않게 끈다.
        TurnOffIngredDeleteMode();

        GameObject row = Instantiate(menuRowTemplate, menuRowsParent);
        row.name = MenuRowObjectName;
        row.SetActive(true);
        row.transform.SetAsLastSibling();
        if (clearInputs)
        {
            foreach (TMP_InputField input in row.GetComponentsInChildren<TMP_InputField>(true))
                input.SetTextWithoutNotify(string.Empty);
        }

        AddIngredPanelClone();
    }

    // Destroy 대상 트랜스폼을 부모에서 즉시 떼어내 GetMenuRows()/CountMenuRows()가
    // 같은 프레임 안에서도 곧바로 줄어든 개수를 보게 만든다. 실제 오브젝트 파괴는
    // Application.isPlaying 여부에 맞춰 Destroy/DestroyImmediate로 처리한다.
    private void DetachAndDestroyRow(Transform row)
    {
        if (row == null) return;

        int rowIndex = IndexOfMenuRow(row);
        if (rowIndex >= 0)
            DetachAndDestroyIngredPanelAt(rowIndex);

        row.SetParent(null, false);
        if (Application.isPlaying)
            Destroy(row.gameObject);
        else
            DestroyImmediate(row.gameObject);
    }

    private void EnsureMenuRowsParentResolved()
    {
        ResolveMenuRowsParent();
    }

    private int CountMenuRows()
    {
        int count = 0;
        foreach (Transform _ in GetMenuRows())
            count++;
        return count;
    }

    private int CountMenuRowInputs()
    {
        int count = 0;
        foreach (Transform row in GetMenuRows())
        {
            TryGetRowInputs(row, out TMP_InputField nameInput, out TMP_InputField priceInput);
            if (nameInput != null) count++;
            if (priceInput != null) count++;
        }
        return count;
    }

    private IEnumerable<Transform> GetMenuRows()
    {
        if (menuRowsParent == null) yield break;

        List<Transform> rows = new List<Transform>();
        for (int i = 0; i < menuRowsParent.childCount; i++)
        {
            Transform child = menuRowsParent.GetChild(i);
            if (child.name == MenuRowObjectName)
                rows.Add(child);
        }

        rows.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
        foreach (Transform row in rows)
            yield return row;
    }

    private static void TryGetRowInputs(
        Transform row, out TMP_InputField nameInput, out TMP_InputField priceInput)
    {
        nameInput = null;
        priceInput = null;
        if (row == null) return;

        foreach (TMP_InputField input in row.GetComponentsInChildren<TMP_InputField>(true))
        {
            string lower = input.gameObject.name.ToLowerInvariant();
            if (lower.Contains("menu") && !lower.Contains("restaurant"))
                nameInput = input;
            else if (lower.Contains("price") || lower.Contains("cost"))
                priceInput = input;
        }
    }

    private void RefreshAfterRowRemoved()
    {
        FindAndBindMenuInputs();
        SaveProfile();
        ApplyMenusToBlocks();
        BlockEditorProjectStorage.ScheduleAutoSave();
        SchedulePriceRecommend();
    }

    private void ResolveIngredRefs()
    {
        if (ingredBox == null)
            ingredBox = FindTransformByName(IngredBoxObjectName);

        if (ingredBox == null)
            return;

        if (ingredPanelTemplate == null)
        {
            foreach (Transform child in GetIngredPanels())
            {
                ingredPanelTemplate = child.gameObject;
                break;
            }
        }

        EnsureHiddenIngredTemplate();
        EnsureIngredBlocker();

        foreach (Transform panel in GetIngredPanels())
            EnsureIngredPanelOutsideClickClose(panel);

        FillIngredDropdowns();

        // 최초 1회만 닫아 둔다. 매번 끄면 열려 있는 패널이 도중에 비활성화된다.
        if (ingredPanelsInitialized)
            return;

        ingredPanelsInitialized = true;

        if (Application.isPlaying)
            BeginIngredPanelWarmUp();
        else
            HideAllIngredPanels();
    }

    private void BeginIngredPanelWarmUp()
    {
        if (ingredWarmUpStarted || !Application.isPlaying)
            return;

        ingredWarmUpStarted = true;
        StartCoroutine(WarmUpThenHideIngredPanels());
    }

    /// <summary>
    /// TMP_Dropdown은 Start()에서 내부 트윈 러너를 만듭니다. 패널이 계속 비활성이면
    /// Start()가 실행되지 않아 첫 Show()에서 NullReferenceException이 납니다.
    /// 한 프레임만 보이지 않게 켜 두어 Start()를 태운 뒤 닫습니다.
    /// </summary>
    private IEnumerator WarmUpThenHideIngredPanels()
    {
        List<CanvasGroup> hidden = new List<CanvasGroup>();

        foreach (Transform panel in GetIngredPanels())
        {
            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group == null)
                group = panel.gameObject.AddComponent<CanvasGroup>();

            group.alpha = 0f;
            group.blocksRaycasts = false;
            hidden.Add(group);

            panel.gameObject.SetActive(true);
        }

        yield return null;

        HideAllIngredPanels();

        for (int i = 0; i < hidden.Count; i++)
        {
            if (hidden[i] == null) continue;
            hidden[i].alpha = 1f;
            hidden[i].blocksRaycasts = true;
        }
    }

    private void HideAllIngredPanels()
    {
        foreach (Transform panel in GetIngredPanels())
            panel.gameObject.SetActive(false);

        if (ingredBlocker != null)
            ingredBlocker.SetActive(false);
    }

    private static Transform FindTransformByName(string objectName)
    {
        GameObject found = GameObject.Find(objectName);
        if (found != null)
            return found.transform;

        foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == objectName)
                return t;
        }

        return null;
    }

    private void EnsureHiddenIngredTemplate()
    {
        if (ingredBox == null)
            return;

        Transform existing = ingredBox.Find(HiddenIngredPanelTemplateName);
        if (existing == null)
        {
            Transform visible = null;
            foreach (Transform panel in GetIngredPanels())
            {
                visible = panel;
                break;
            }

            if (visible == null)
                return;

            bool wasActive = visible.gameObject.activeSelf;
            visible.gameObject.SetActive(false);
            GameObject hidden = Instantiate(visible.gameObject, ingredBox);
            hidden.name = HiddenIngredPanelTemplateName;
            hidden.SetActive(false);
            visible.gameObject.SetActive(wasActive);
            existing = hidden.transform;
        }

        ingredPanelTemplate = existing.gameObject;
        ingredPanelTemplate.SetActive(false);
    }

    private void EnsureIngredBlocker()
    {
        if (ingredBox == null)
            return;

        // Ingred_box는 RectTransform이 아니라 stretch 앵커가 먹지 않으므로
        // 블로커는 NodeCanvas(박스 부모)에 두고, 박스보다 앞에 그린다.
        Transform canvasParent = ingredBox.parent;
        if (canvasParent == null)
            return;

        if (ingredBlocker == null)
        {
            Transform existing = canvasParent.Find(IngredBlockerObjectName);
            if (existing != null)
                ingredBlocker = existing.gameObject;
        }

        if (ingredBlocker == null)
        {
            ingredBlocker = new GameObject(IngredBlockerObjectName, typeof(RectTransform));
            ingredBlocker.transform.SetParent(canvasParent, false);

            RectTransform rect = (RectTransform)ingredBlocker.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);

            // NodeCanvas has HorizontalLayoutGroup — ignore so the blocker
            // can stretch over the full canvas without taking a layout slot.
            LayoutElement layout = ingredBlocker.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;

            UnityEngine.UI.Image image = ingredBlocker.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(0f, 0f, 0f, 0.01f);
            image.raycastTarget = true;

            Button createdButton = ingredBlocker.AddComponent<Button>();
            createdButton.transition = Selectable.Transition.None;
        }

        // 씬에 미리 있는 블로커도 OnClick이 비어 있을 수 있으므로 항상 재연결
        Image blockerImage = ingredBlocker.GetComponent<Image>();
        if (blockerImage != null)
            blockerImage.raycastTarget = true;

        Button blockerButton = ingredBlocker.GetComponent<Button>();
        if (blockerButton == null)
        {
            blockerButton = ingredBlocker.AddComponent<Button>();
            blockerButton.transition = Selectable.Transition.None;
        }

        blockerButton.onClick.RemoveListener(CloseIngredPanel);
        blockerButton.onClick.AddListener(CloseIngredPanel);
        AudioManager.BindButtonClick(blockerButton);

        PlaceBlockerBehindIngredBox();
        if (!ingredBlocker.activeSelf)
            ingredBlocker.SetActive(false);
    }

    private void PlaceBlockerBehindIngredBox()
    {
        if (ingredBlocker == null || ingredBox == null)
            return;

        Transform canvasParent = ingredBox.parent;
        if (canvasParent == null || ingredBlocker.transform.parent != canvasParent)
            ingredBlocker.transform.SetParent(canvasParent, false);

        int boxIndex = ingredBox.GetSiblingIndex();
        ingredBlocker.transform.SetSiblingIndex(Mathf.Max(0, boxIndex));
        if (ingredBox.GetSiblingIndex() <= ingredBlocker.transform.GetSiblingIndex())
            ingredBox.SetAsLastSibling();
    }

    private void EnsureIngredPanelCount(int targetCount)
    {
        ResolveIngredRefs();
        if (ingredBox == null || ingredPanelTemplate == null)
            return;

        targetCount = Mathf.Max(0, targetCount);

        while (CountIngredPanels() < targetCount)
            AddIngredPanelClone();

        List<Transform> panels = new List<Transform>(GetIngredPanels());
        for (int i = panels.Count - 1; i >= targetCount; i--)
            DetachAndDestroyIngredPanel(panels[i]);

        RelabelIngredPanels();
    }

    private void AddIngredPanelClone()
    {
        ResolveIngredRefs();
        if (ingredBox == null || ingredPanelTemplate == null)
            return;

        int index = CountIngredPanels();
        GameObject panel = Instantiate(ingredPanelTemplate, ingredBox);
        panel.name = IngredPanelObjectName + "_" + index;
        panel.SetActive(false);
        EnsureIngredRowCount(panel.transform, 1);
        foreach (Transform row in GetIngredRows(panel.transform))
            ResetIngredRow(row);
        EnsureIngredPanelOutsideClickClose(panel.transform);
        FillIngredDropdownsOn(panel.transform);
        BindIngredPanelControls(panel.transform);
        if (isActiveAndEnabled && Application.isPlaying)
            StartCoroutine(WarmUpInactiveIngredPanels());
    }

    private void DetachAndDestroyIngredPanelAt(int index)
    {
        List<Transform> panels = new List<Transform>(GetIngredPanels());
        if (index < 0 || index >= panels.Count)
            return;
        DetachAndDestroyIngredPanel(panels[index]);
    }

    private void DetachAndDestroyIngredPanel(Transform panel)
    {
        if (panel == null)
            return;

        if (ingredPanelTemplate == panel.gameObject)
            ingredPanelTemplate = null;

        panel.SetParent(null, false);
        if (Application.isPlaying)
            Destroy(panel.gameObject);
        else
            DestroyImmediate(panel.gameObject);

        if (ingredPanelTemplate == null)
        {
            foreach (Transform child in GetIngredPanels())
            {
                ingredPanelTemplate = child.gameObject;
                break;
            }
        }

        RelabelIngredPanels();
    }

    private int CountIngredPanels()
    {
        int count = 0;
        foreach (Transform _ in GetIngredPanels())
            count++;
        return count;
    }

    private IEnumerable<Transform> GetIngredPanels()
    {
        if (ingredBox == null)
            yield break;

        List<Transform> panels = new List<Transform>();
        for (int i = 0; i < ingredBox.childCount; i++)
        {
            Transform child = ingredBox.GetChild(i);
            if (IsIngredPanel(child))
                panels.Add(child);
        }

        panels.Sort((a, b) => GetIngredPanelSortKey(a).CompareTo(GetIngredPanelSortKey(b)));
        foreach (Transform panel in panels)
            yield return panel;
    }

    private static bool IsIngredPanel(Transform child)
    {
        if (child == null)
            return false;

        string name = child.name;
        return name == IngredPanelObjectName ||
               name.StartsWith(IngredPanelObjectName + "_", StringComparison.Ordinal);
    }

    private static int GetIngredPanelSortKey(Transform panel)
    {
        if (TryParseIngredPanelIndex(panel.name, out int index))
            return index;
        return panel.GetSiblingIndex() + 1000;
    }

    private static bool TryParseIngredPanelIndex(string name, out int index)
    {
        index = 0;
        if (string.IsNullOrEmpty(name))
            return false;

        if (name == IngredPanelObjectName)
            return true;

        string prefix = IngredPanelObjectName + "_";
        if (!name.StartsWith(prefix, StringComparison.Ordinal))
            return false;

        string suffix = name.Substring(prefix.Length);
        int paren = suffix.IndexOf('(');
        if (paren >= 0)
            suffix = suffix.Substring(0, paren);

        return int.TryParse(suffix.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out index);
    }

    private void RelabelIngredPanels()
    {
        List<Transform> panels = new List<Transform>(GetIngredPanels());
        for (int i = 0; i < panels.Count; i++)
        {
            if (panels[i] != null)
                panels[i].name = IngredPanelObjectName + "_" + i;
        }
    }

    private int IndexOfMenuRow(Transform row)
    {
        int index = 0;
        foreach (Transform candidate in GetMenuRows())
        {
            if (candidate == row)
                return index;
            index++;
        }
        return -1;
    }

    private void BindIngredButtons()
    {
        ResolveIngredRefs();
        EnsureIngredPanelCount(CountMenuRows());

        int index = 0;
        foreach (Transform row in GetMenuRows())
        {
            Button button = FindIngredButton(row);
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                int captured = index;
                button.onClick.AddListener(() => OpenIngredPanel(captured));
                AudioManager.BindButtonClick(button);

                // 재료 버튼을 잡고 위아래로 끌면 메뉴 순서가 바뀐다(불러오기 목록과 같은 방식).
                MenuRowDrag drag = button.GetComponent<MenuRowDrag>();
                if (drag == null) drag = button.gameObject.AddComponent<MenuRowDrag>();
                Transform capturedRow = row;
                drag.Row = row as RectTransform;
                drag.Scroll = row.GetComponentInParent<ScrollRect>();
                drag.OnDragStarted = () =>
                {
                    CloseIngredPanel();
                    menuDragFromIndex = IndexOfMenuRow(capturedRow);
                };
                drag.OnDropped = _ => OnMenuRowDropped(capturedRow);
            }
            index++;
        }

        foreach (Transform panel in GetIngredPanels())
            BindIngredPanelControls(panel);
    }

    private int menuDragFromIndex = -1;

    /// <summary>
    /// 메뉴 줄을 끌어 놓은 뒤: 재료 창도 같은 순서로 옮기고(창은 번호 이름 순서로 메뉴와 짝지어진다),
    /// 버튼을 다시 묶고 저장한다.
    /// </summary>
    private void OnMenuRowDropped(Transform row)
    {
        int from = menuDragFromIndex;
        menuDragFromIndex = -1;
        int to = IndexOfMenuRow(row);
        if (from < 0 || to < 0 || from == to)
            return;

        List<Transform> panels = new List<Transform>(GetIngredPanels());
        if (from < panels.Count && to < panels.Count)
        {
            Transform panel = panels[from];
            panels.RemoveAt(from);
            panels.Insert(to, panel);
            for (int i = 0; i < panels.Count; i++)
                panels[i].name = IngredPanelObjectName + "_" + i;
        }

        RefreshAfterRowRemoved();
    }

    private static Button FindIngredButton(Transform row)
    {
        if (row == null)
            return null;

        Transform direct = row.Find(IngredButtonObjectName);
        if (direct != null)
            return direct.GetComponent<Button>();

        foreach (Transform child in row.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == IngredButtonObjectName)
                return child.GetComponent<Button>();
        }

        return null;
    }

    private void OpenIngredPanel(int index)
    {
        ResolveIngredRefs();
        List<Transform> panels = new List<Transform>(GetIngredPanels());
        if (index < 0 || index >= panels.Count)
            return;

        TurnOffIngredDeleteMode();
        EnsureIngredBlocker();
        if (ingredBlocker != null)
        {
            PlaceBlockerBehindIngredBox();
            ingredBlocker.SetActive(true);
        }

        for (int i = 0; i < panels.Count; i++)
            panels[i].gameObject.SetActive(false);

        Transform target = panels[index];
        target.gameObject.SetActive(true);
        EnsureIngredPanelOutsideClickClose(target);
        BindIngredPanelControls(target);
        ShowIngredTab(target, IngredBoardPage.Materials);
        if (ingredBox != null)
            ingredBox.SetAsLastSibling();
    }

    private bool armIngredDropdownOutsideClose;

    private void CloseIngredPanel()
    {
        HideOpenIngredDropdowns();
        TurnOffIngredDeleteMode();

        foreach (Transform panel in GetIngredPanels())
            panel.gameObject.SetActive(false);

        if (ingredBlocker != null)
            ingredBlocker.SetActive(false);

        armIngredDropdownOutsideClose = false;
    }

    private void LateUpdate()
    {
        // TMP 기본 Blocker가 이 레이아웃에서 포인터를 못 받는 경우가 있어 보완.
        // 단, "연 그 클릭"으로 즉시 Hide 하면 Show/Hide가 한 프레임에 겹쳐 에디터가 멈춘다.
        TMP_Dropdown expanded = FindExpandedIngredDropdown();
        ScrollWhenIngredDropdownOpens(expanded);
        if (expanded == null)
        {
            armIngredDropdownOutsideClose = false;
            return;
        }

        if (!armIngredDropdownOutsideClose)
        {
            // 드롭다운을 연 포인터가 올라간 뒤에만 바깥 클릭 닫기를 무장
            if (!IsPrimaryPointerHeld())
                armIngredDropdownOutsideClose = true;
            return;
        }

        if (!WasPrimaryPointerPressed())
            return;
        if (IsPointerOverIngredDropdownList() || IsPointerOverIngredDropdownControl())
            return;

        HideOpenIngredDropdowns();
        armIngredDropdownOutsideClose = false;
    }

    private void EnsureIngredPanelOutsideClickClose(Transform panel)
    {
        if (panel == null)
            return;

        Button panelButton = panel.GetComponent<Button>();
        if (panelButton == null)
        {
            panelButton = panel.gameObject.AddComponent<Button>();
            panelButton.transition = Selectable.Transition.None;
            Image image = panel.GetComponent<Image>();
            if (image != null)
                panelButton.targetGraphic = image;
        }

        panelButton.onClick.RemoveListener(HideOpenIngredDropdowns);
        panelButton.onClick.AddListener(HideOpenIngredDropdowns);
    }

    private void FillIngredDropdowns()
    {
        if (ingredBox == null)
            return;

        FillIngredDropdownsOn(ingredBox);
    }

    private void FillIngredDropdownsOn(Transform root)
    {
        if (root == null)
            return;

        if (!IngredientDatabase.TryLoad(out _))
            return;

        List<string> names = IngredientDatabase.GetDisplayNames();
        TMP_Dropdown[] dropdowns = root.GetComponentsInChildren<TMP_Dropdown>(true);
        for (int i = 0; i < dropdowns.Length; i++)
        {
            TMP_Dropdown dropdown = dropdowns[i];
            if (dropdown == null || dropdown.gameObject.name != IngredInputFieldObjectName)
                continue;

            FillIngredDropdown(dropdown, names);
        }
    }

    private static void FillIngredDropdown(TMP_Dropdown dropdown, List<string> names)
    {
        if (dropdown.options.Count > 1)
            return;

        List<string> options = new List<string>(names.Count + 1) { IngredPlaceholderOption };
        options.AddRange(names);
        dropdown.ClearOptions();
        dropdown.AddOptions(options);
        dropdown.SetValueWithoutNotify(0);
        dropdown.RefreshShownValue();
    }

    private void HideOpenIngredDropdowns()
    {
        if (ingredBox == null)
            return;

        TMP_Dropdown[] dropdowns = ingredBox.GetComponentsInChildren<TMP_Dropdown>(true);
        for (int i = 0; i < dropdowns.Length; i++)
        {
            TMP_Dropdown dropdown = dropdowns[i];
            if (dropdown != null && dropdown.IsExpanded)
                dropdown.Hide();
        }
    }

    private TMP_Dropdown FindExpandedIngredDropdown()
    {
        if (ingredBox == null || !ingredBox.gameObject.activeInHierarchy)
            return null;

        TMP_Dropdown[] dropdowns = ingredBox.GetComponentsInChildren<TMP_Dropdown>(true);
        for (int i = 0; i < dropdowns.Length; i++)
        {
            if (dropdowns[i] != null && dropdowns[i].IsExpanded)
                return dropdowns[i];
        }

        return null;
    }

    // 목록을 선택 위치로 옮겨 둔 드롭다운. 닫히면 null로 돌아가 다음에 열 때 다시 옮긴다.
    private TMP_Dropdown scrolledIngredDropdown;

    /// <summary>지역 선택처럼 재료 목록을 다시 열면 고른 재료가 가운데에 보이게 합니다.</summary>
    private void ScrollWhenIngredDropdownOpens(TMP_Dropdown expanded)
    {
        if (expanded == null)
        {
            scrolledIngredDropdown = null;
            return;
        }

        if (expanded == scrolledIngredDropdown)
            return;

        scrolledIngredDropdown = expanded;
        ScrollDropdownListToSelected(expanded);
    }

    /// <summary>
    /// 열린 목록에서 선택한 항목이 가운데에 오도록 스크롤합니다. 끝쪽 항목은 끝에서 멈춥니다.
    /// (LocationTMPDropdown.ScrollToSelectedItem과 같은 계산, 항목은 목록의 토글 순서로 찾음)
    /// </summary>
    private static void ScrollDropdownListToSelected(TMP_Dropdown dropdown)
    {
        if (dropdown == null || dropdown.value < 0)
            return;

        ScrollRect scroll = null;
        foreach (ScrollRect candidate in dropdown.GetComponentsInChildren<ScrollRect>())
        {
            if (candidate.gameObject.name == "Dropdown List")
            {
                scroll = candidate;
                break;
            }
        }
        if (scroll == null || scroll.content == null)
            return;

        Toggle[] items = scroll.content.GetComponentsInChildren<Toggle>();
        if (dropdown.value >= items.Length)
            return;

        RectTransform content = scroll.content;
        RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        float scrollable = content.rect.height - viewport.rect.height;
        if (scrollable <= 0f)
            return;

        RectTransform item = (RectTransform)items[dropdown.value].transform;
        float itemCenterY = content.InverseTransformPoint(item.TransformPoint(item.rect.center)).y;
        float distanceFromTop = content.rect.yMax - itemCenterY;
        scroll.verticalNormalizedPosition =
            1f - Mathf.Clamp01((distanceFromTop - viewport.rect.height * 0.5f) / scrollable);
    }

    private static bool WasPrimaryPointerPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            return true;
        if (Touchscreen.current != null &&
            Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(0);
#else
        return false;
#endif
    }

    private static bool IsPrimaryPointerHeld()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.isPressed)
            return true;
        if (Touchscreen.current != null &&
            Touchscreen.current.primaryTouch.press.isPressed)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButton(0);
#else
        return false;
#endif
    }

    private bool IsPointerOverIngredDropdownControl()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || ingredBox == null)
            return false;

        PointerEventData pointer = new PointerEventData(eventSystem)
        {
            position = GetPointerScreenPosition()
        };

        List<RaycastResult> hits = new List<RaycastResult>();
        eventSystem.RaycastAll(pointer, hits);
        for (int i = 0; i < hits.Count; i++)
        {
            GameObject go = hits[i].gameObject;
            if (go == null)
                continue;

            TMP_Dropdown dropdown = go.GetComponentInParent<TMP_Dropdown>();
            if (dropdown == null || !dropdown.IsExpanded)
                continue;
            if (!dropdown.transform.IsChildOf(ingredBox) && dropdown.transform != ingredBox)
                continue;

            // 리스트 항목이 아니라 캡션/화살표 등 드롭다운 본체
            Transform t = go.transform;
            bool underList = false;
            while (t != null)
            {
                if (t.name == "Dropdown List")
                {
                    underList = true;
                    break;
                }
                if (t == dropdown.transform)
                    break;
                t = t.parent;
            }

            if (!underList)
                return true;
        }

        return false;
    }

    private static bool IsPointerOverIngredDropdownList()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        PointerEventData pointer = new PointerEventData(eventSystem)
        {
            position = GetPointerScreenPosition()
        };

        List<RaycastResult> hits = new List<RaycastResult>();
        eventSystem.RaycastAll(pointer, hits);
        for (int i = 0; i < hits.Count; i++)
        {
            Transform t = hits[i].gameObject != null ? hits[i].gameObject.transform : null;
            while (t != null)
            {
                if (t.name == "Dropdown List")
                    return true;
                t = t.parent;
            }
        }

        return false;
    }

    private static Vector2 GetPointerScreenPosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
            return Mouse.current.position.ReadValue();
        if (Touchscreen.current != null)
            return Touchscreen.current.primaryTouch.position.ReadValue();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#else
        return Vector2.zero;
#endif
    }

    private void EnsureIngredientApiClient()
    {
        ingredientApiClient = GetComponent<IngredientApiClient>();
        if (ingredientApiClient == null)
            ingredientApiClient = gameObject.AddComponent<IngredientApiClient>();
        if (costRecIcons == null)
            costRecIcons = Resources.Load<CostRecIcons>("Ingredients/CostRecIcons");
#if UNITY_EDITOR
        if (costRecIcons == null || costRecIcons.up == null)
        {
            CostRecIcons icons = costRecIcons != null
                ? costRecIcons
                : ScriptableObject.CreateInstance<CostRecIcons>();
            if (icons.up == null)
                icons.up = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/CaptoneUI/Pannels/up.png");
            if (icons.down == null)
                icons.down = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/CaptoneUI/Pannels/down.png");
            costRecIcons = icons;
        }
#endif
    }

    private void BindIngredPanelControls(Transform panel)
    {
        if (panel == null)
            return;

        EnsureIngredTabs(panel);
        EnsureIngredRowCount(panel, Mathf.Max(1, CountIngredRows(panel)));

        Button addButton = FindNamedChild(panel, AddIngredButtonName)?.GetComponent<Button>();
        if (addButton != null)
        {
            addButton.onClick.RemoveAllListeners();
            Transform captured = panel;
            addButton.onClick.AddListener(() => AddIngredRow(captured));
            AudioManager.BindButtonClick(addButton);
        }

        Button removeButton = FindNamedChild(panel, RemoveIngredButtonName)?.GetComponent<Button>();
        if (removeButton != null)
        {
            // 메뉴판과 같은 방식: 위 "삭제" 버튼은 재료별 삭제 모드를 켜고 끈다(켜지면 "완료").
            removeButton.onClick.RemoveAllListeners();
            Transform captured = panel;
            removeButton.onClick.AddListener(() => ToggleIngredDeleteMode(captured));
            AudioManager.BindButtonClick(removeButton);
            TMP_Text headerText = removeButton.GetComponentInChildren<TMP_Text>(true);
            if (headerText != null)
                headerText.text = ingredDeletePanel == panel ? "완료" : "삭제";
        }

        foreach (Transform row in GetIngredRows(panel))
            BindIngredRowListeners(row);
    }

    private void BindIngredRowListeners(Transform row)
    {
        if (row == null)
            return;

        TMP_Dropdown dropdown = FindNamedChild(row, IngredInputFieldObjectName)
            ?.GetComponent<TMP_Dropdown>();
        if (dropdown != null)
        {
            dropdown.onValueChanged.RemoveListener(OnIngredDropdownChanged);
            dropdown.onValueChanged.AddListener(OnIngredDropdownChanged);
        }

        TMP_InputField weight = FindNamedChild(row, WeightInputName)?.GetComponent<TMP_InputField>();
        if (weight != null)
        {
            EnsureDecimalWeightField(weight);
            weight.onValueChanged.RemoveListener(OnIngredWeightChanged);
            weight.onValueChanged.AddListener(OnIngredWeightChanged);
        }
    }

    private static void EnsureDecimalWeightField(TMP_InputField weight)
    {
        if (weight == null)
            return;
        if (weight.contentType != TMP_InputField.ContentType.DecimalNumber)
            weight.contentType = TMP_InputField.ContentType.DecimalNumber;
    }

    private void OnIngredDropdownChanged(int _)
    {
        OnIngredDataChanged();
    }

    private void OnIngredWeightChanged(string _)
    {
        OnIngredDataChanged();
    }

    private void OnIngredDataChanged()
    {
        SaveProfile();
        BlockEditorProjectStorage.ScheduleAutoSave();
        SchedulePriceRecommend();
    }

    private void AddIngredRow(Transform panel)
    {
        if (panel == null)
            return;
        if (CountIngredRows(panel) >= MaxIngredRows)
            return;

        HideOpenIngredDropdowns();
        // 재료를 늘릴 때는 삭제 모드를 끈다(복제한 줄에 휴지통이 따라가지 않게).
        TurnOffIngredDeleteMode();
        Transform content = FindNamedChild(panel, IngredRowParentName);
        Transform template = GetFirstIngredRow(panel);
        if (content == null || template == null)
            return;

        GameObject row = Instantiate(template.gameObject, content);
        row.name = IngredRowObjectName;
        ResetIngredRow(row.transform);
        FillIngredDropdownsOn(row.transform);
        BindIngredRowListeners(row.transform);
        RebuildIngredLayout(content);
        OnIngredDataChanged();
    }

    private const string IngredRowDeleteSlotName = "DeleteIngredRow_Slot";
    private const float IngredRowDefaultHeight = 56f;
    // 재료별 삭제 모드가 켜진 재료판(한 번에 하나만 열리므로 하나만 기억). null이면 꺼짐.
    private Transform ingredDeletePanel;
    // 삭제 모드에서 휴지통 자리만큼 줄인 재료 칸의 원래 선호 너비(무게 칸은 그대로 두려고)
    private readonly Dictionary<Transform, float> ingredNameWidthsBeforeDelete = new Dictionary<Transform, float>();

    private void ToggleIngredDeleteMode(Transform panel) =>
        SetIngredDeleteMode(panel, ingredDeletePanel != panel);

    private void TurnOffIngredDeleteMode()
    {
        if (ingredDeletePanel != null)
            SetIngredDeleteMode(ingredDeletePanel, false);
        ingredDeletePanel = null;
    }

    /// <summary>
    /// 재료별 삭제 모드(메뉴판 삭제 모드와 같은 방식). 켜면 재료 줄마다 맨 앞에 휴지통 버튼이 나오고
    /// (재료 칸이 그만큼 줄어든다), 위 버튼 글자가 "완료"로 바뀐다.
    /// </summary>
    private void SetIngredDeleteMode(Transform panel, bool on)
    {
        if (ingredDeletePanel != null && ingredDeletePanel != panel)
            ApplyIngredDeleteMode(ingredDeletePanel, false);
        ingredDeletePanel = on ? panel : null;
        if (panel == null)
            return;

        if (on)
            HideOpenIngredDropdowns();
        ApplyIngredDeleteMode(panel, on);
    }

    private void ApplyIngredDeleteMode(Transform panel, bool on)
    {
        if (panel == null)
            return;

        TMP_Text headerText = FindNamedChild(panel, RemoveIngredButtonName)
            ?.GetComponentInChildren<TMP_Text>(true);
        if (headerText != null)
            headerText.text = on ? "완료" : "삭제";

        foreach (Transform row in new List<Transform>(GetIngredRows(panel)))
            ApplyIngredRowDeleteButton(panel, row, on);
        RebuildIngredLayout(FindNamedChild(panel, IngredRowParentName));
    }

    /// <summary>
    /// 재료 줄은 가로 레이아웃이라 휴지통을 줄 높이만큼의 칸에 담아 맨 앞에 끼운다.
    /// 재료 칸(드롭다운)의 선호 너비를 휴지통 자리만큼 줄여 무게 칸과 단위는 그대로 둔다.
    /// </summary>
    private void ApplyIngredRowDeleteButton(Transform panel, Transform row, bool on)
    {
        Transform existing = row.Find(IngredRowDeleteSlotName);
        LayoutElement nameLayout = FindNamedChild(row, IngredInputFieldObjectName)?.GetComponent<LayoutElement>();
        HorizontalLayoutGroup rowGroup = row.GetComponent<HorizontalLayoutGroup>();
        float takenWidth = MenuRowDeleteButtonSize + (rowGroup != null ? rowGroup.spacing : 0f);

        if (on && existing == null)
        {
            if (nameLayout != null && nameLayout.preferredWidth > 0f)
            {
                ingredNameWidthsBeforeDelete[row] = nameLayout.preferredWidth;
                nameLayout.preferredWidth = Mathf.Max(60f, nameLayout.preferredWidth - takenWidth);
            }

            LayoutElement rowLayout = row.GetComponent<LayoutElement>();
            float rowHeight = rowLayout != null && rowLayout.preferredHeight > 0f
                ? rowLayout.preferredHeight
                : IngredRowDefaultHeight;

            GameObject slot = new GameObject(IngredRowDeleteSlotName, typeof(RectTransform), typeof(LayoutElement));
            slot.transform.SetParent(row, false);
            slot.transform.SetAsFirstSibling();
            LayoutElement layout = slot.GetComponent<LayoutElement>();
            layout.minWidth = layout.preferredWidth = MenuRowDeleteButtonSize;
            layout.minHeight = layout.preferredHeight = rowHeight;
            layout.flexibleWidth = 0f;

            RectTransform button = CreateTrashButton(slot.transform, MenuRowDeleteButtonName,
                () => DeleteIngredRow(panel, row));
            button.anchorMin = button.anchorMax = new Vector2(0.5f, 0.5f);
            button.anchoredPosition = Vector2.zero;
        }
        else if (!on && existing != null)
        {
            // 같은 프레임에 이 줄을 복제해도 휴지통이 따라가지 않게 먼저 떼어 낸다.
            existing.SetParent(null, false);
            Destroy(existing.gameObject);
            if (nameLayout != null && ingredNameWidthsBeforeDelete.TryGetValue(row, out float width))
                nameLayout.preferredWidth = width;
            ingredNameWidthsBeforeDelete.Remove(row);
        }
    }

    /// <summary>
    /// 그 재료 줄 하나를 지운다. 삭제 모드는 계속 켜 둔다.
    /// 재료판에는 줄이 최소 한 개 있어야 하므로 마지막 한 줄은 지우는 대신 비우고 삭제 모드를 끈다.
    /// </summary>
    private void DeleteIngredRow(Transform panel, Transform row)
    {
        if (panel == null || row == null)
            return;

        List<Transform> rows = new List<Transform>(GetIngredRows(panel));
        if (!rows.Contains(row))
            return;

        HideOpenIngredDropdowns();
        ArchiveIngredRow(panel, row);
        if (rows.Count <= 1)
        {
            ResetIngredRow(row);
            SetIngredDeleteMode(panel, false);
        }
        else
        {
            ingredNameWidthsBeforeDelete.Remove(row);
            DetachAndDestroyIngredRow(row);
        }

        RebuildIngredLayout(FindNamedChild(panel, IngredRowParentName));
        OnIngredDataChanged();
    }

    /// <summary>지우려는 재료 줄에 재료가 골라져 있으면 기록 탭 맨 위에 남긴다(빈 줄은 남기지 않는다).</summary>
    private void ArchiveIngredRow(Transform panel, Transform row)
    {
        if (!TryReadIngredientRow(row, out MenuIngredientEntry ingredient))
            return;

        archivedMenus.Insert(0, new MenuEntry
        {
            name = ingredient.displayName,
            isIngredient = true,
            ownerMenu = GetMenuNameAt(IndexOfIngredPanel(panel)),
            ingredients = new List<MenuIngredientEntry> { ingredient }
        });
        RefreshMenuArchiveList();
    }

    /// <summary>
    /// 지운 재료를 원래 메뉴(이름이 같은 첫 메뉴)의 재료판으로 되돌린다.
    /// 빈 재료 줄이 있으면 거기에, 없으면 줄을 하나 늘려 넣는다.
    /// </summary>
    private void RestoreArchivedIngredient(int index)
    {
        if (index < 0 || index >= archivedMenus.Count)
            return;

        MenuEntry entry = archivedMenus[index];
        if (!TryGetIngredientRestoreTarget(entry, out Transform panel))
            return;

        Transform target = FindEmptyIngredRow(panel);
        if (target == null)
        {
            AddIngredRow(panel);
            target = FindEmptyIngredRow(panel);
            if (target == null)
                return;
        }

        ApplyIngredientToRow(target, entry.ingredients[0]);
        archivedMenus.RemoveAt(index);
        RefreshMenuArchiveList();
        OnIngredDataChanged();
    }

    /// <summary>재료 기록을 되돌릴 메뉴가 아직 있고 그 재료판에 자리가 있으면 그 재료판을 준다.</summary>
    private bool TryGetIngredientRestoreTarget(MenuEntry entry, out Transform panel)
    {
        panel = null;
        if (entry == null || !entry.isIngredient || entry.ingredients == null || entry.ingredients.Count == 0)
            return false;

        int menuIndex = FindMenuIndexByName(entry.ownerMenu);
        panel = menuIndex >= 0 ? GetIngredPanelAt(menuIndex) : null;
        if (panel == null)
            return false;
        return FindEmptyIngredRow(panel) != null || CountIngredRows(panel) < MaxIngredRows;
    }

    private Transform FindEmptyIngredRow(Transform panel)
    {
        foreach (Transform row in GetIngredRows(panel))
        {
            if (!TryReadIngredientRow(row, out _))
                return row;
        }
        return null;
    }

    private int IndexOfIngredPanel(Transform panel)
    {
        int index = 0;
        foreach (Transform candidate in GetIngredPanels())
        {
            if (candidate == panel)
                return index;
            index++;
        }
        return -1;
    }

    private string GetMenuNameAt(int index)
    {
        if (index < 0)
            return string.Empty;
        List<Transform> rows = new List<Transform>(GetMenuRows());
        if (index >= rows.Count)
            return string.Empty;
        TryGetRowInputs(rows[index], out TMP_InputField nameInput, out TMP_InputField _);
        return nameInput != null ? nameInput.text.Trim() : string.Empty;
    }

    private int FindMenuIndexByName(string menuName)
    {
        if (string.IsNullOrWhiteSpace(menuName))
            return -1;
        string wanted = menuName.Trim();
        int index = 0;
        foreach (Transform row in GetMenuRows())
        {
            TryGetRowInputs(row, out TMP_InputField nameInput, out TMP_InputField _);
            if (nameInput != null && nameInput.text.Trim() == wanted)
                return index;
            index++;
        }
        return -1;
    }

    private void EnsureIngredRowCount(Transform panel, int targetCount)
    {
        if (panel == null)
            return;
        // 첫 줄을 복제해 늘리므로 휴지통이 붙은 채로 복제되지 않게 먼저 끈다.
        if (ingredDeletePanel == panel)
            SetIngredDeleteMode(panel, false);

        targetCount = Mathf.Clamp(targetCount, 1, MaxIngredRows);
        Transform content = FindNamedChild(panel, IngredRowParentName);
        if (content == null)
            return;

        while (CountIngredRows(panel) < targetCount)
        {
            Transform template = GetFirstIngredRow(panel);
            if (template == null)
                break;
            GameObject row = Instantiate(template.gameObject, content);
            row.name = IngredRowObjectName;
            ResetIngredRow(row.transform);
            FillIngredDropdownsOn(row.transform);
        }

        List<Transform> rows = new List<Transform>(GetIngredRows(panel));
        for (int i = rows.Count - 1; i >= targetCount; i--)
            DetachAndDestroyIngredRow(rows[i]);

        foreach (Transform row in GetIngredRows(panel))
            BindIngredRowListeners(row);

        RebuildIngredLayout(content);
    }

    private void ApplyIngredientsToPanel(Transform panel, List<MenuIngredientEntry> ingredients)
    {
        if (panel == null)
            return;

        int target = ingredients != null && ingredients.Count > 0
            ? Mathf.Clamp(ingredients.Count, 1, MaxIngredRows)
            : 1;
        EnsureIngredRowCount(panel, target);

        int index = 0;
        foreach (Transform row in GetIngredRows(panel))
        {
            if (ingredients != null && index < ingredients.Count)
                ApplyIngredientToRow(row, ingredients[index]);
            else
                ResetIngredRow(row);
            index++;
        }
    }

    private static void ApplyIngredientToRow(Transform row, MenuIngredientEntry entry)
    {
        if (row == null || entry == null)
            return;

        TMP_Dropdown dropdown = FindNamedChild(row, IngredInputFieldObjectName)
            ?.GetComponent<TMP_Dropdown>();
        if (dropdown != null)
        {
            int optionIndex = 0;
            if (!string.IsNullOrWhiteSpace(entry.displayName) && dropdown.options != null)
            {
                for (int i = 0; i < dropdown.options.Count; i++)
                {
                    if (dropdown.options[i] != null && dropdown.options[i].text == entry.displayName)
                    {
                        optionIndex = i;
                        break;
                    }
                }
            }
            dropdown.SetValueWithoutNotify(optionIndex);
            dropdown.RefreshShownValue();
        }

        TMP_InputField weight = FindNamedChild(row, WeightInputName)?.GetComponent<TMP_InputField>();
        if (weight != null)
        {
            EnsureDecimalWeightField(weight);
            string text = entry.grams > 0f ? MenuPriceRecommender.FormatAmount(entry.grams) : string.Empty;
            weight.SetTextWithoutNotify(text);
        }
    }

    private static void ResetIngredRow(Transform row)
    {
        if (row == null)
            return;

        TMP_Dropdown dropdown = FindNamedChild(row, IngredInputFieldObjectName)
            ?.GetComponent<TMP_Dropdown>();
        if (dropdown != null)
        {
            dropdown.SetValueWithoutNotify(0);
            dropdown.RefreshShownValue();
        }

        TMP_InputField weight = FindNamedChild(row, WeightInputName)?.GetComponent<TMP_InputField>();
        if (weight != null)
        {
            EnsureDecimalWeightField(weight);
            weight.SetTextWithoutNotify(string.Empty);
        }
    }

    private List<MenuIngredientEntry> CollectIngredients(Transform panel)
    {
        List<MenuIngredientEntry> ingredients = new List<MenuIngredientEntry>();
        if (panel == null)
            return ingredients;

        foreach (Transform row in GetIngredRows(panel))
        {
            if (!TryReadIngredientRow(row, out MenuIngredientEntry entry))
                continue;
            ingredients.Add(entry);
        }

        return ingredients;
    }

    private static bool TryReadIngredientRow(Transform row, out MenuIngredientEntry entry)
    {
        entry = null;
        if (row == null)
            return false;

        TMP_Dropdown dropdown = FindNamedChild(row, IngredInputFieldObjectName)
            ?.GetComponent<TMP_Dropdown>();
        if (dropdown == null || dropdown.value <= 0 || dropdown.options == null ||
            dropdown.value >= dropdown.options.Count)
            return false;

        string displayName = dropdown.options[dropdown.value].text;
        if (string.IsNullOrWhiteSpace(displayName) || displayName == IngredPlaceholderOption)
            return false;

        IngredientCatalogItem item = IngredientDatabase.FindByDisplayName(displayName);
        TMP_InputField weight = FindNamedChild(row, WeightInputName)?.GetComponent<TMP_InputField>();
        MenuPriceRecommender.TryParseAmount(weight != null ? weight.text : null, out float grams);

        entry = new MenuIngredientEntry
        {
            displayName = displayName,
            source = item != null ? item.source : string.Empty,
            itemCd = item != null ? item.itemCd : string.Empty,
            grams = grams
        };
        return true;
    }

    private void EnsureIngredTabs(Transform panel)
    {
        if (panel == null)
            return;

        Transform leftover = panel.Find(FoodCostRatioLabelName);
        if (leftover != null)
            DestroyUiObject(leftover.gameObject);

        bool created = panel.Find(IngredTabBarName) == null;
        if (created)
        {
            ReserveSpaceBelowIngredTabs(panel);
            CreateIngredTabBar(panel);
            CreateIngredCostPage(panel);
            CreateIngredModelPage(panel);
            ShowIngredTab(panel, IngredBoardPage.Materials);
        }
        else
        {
            EnsureModelTabOnExistingIngredBar(panel);
        }

        WireIngredTabs(panel);

        Transform border = panel.Find("SkinBorder");
        if (border != null)
            border.SetAsLastSibling();
    }

    private static void ReserveSpaceBelowIngredTabs(Transform panel)
    {
        float tabBlock = IngredTabBarTop + IngredTabBarHeight + 8f;

        if (FindNamedChild(panel, RemoveIngredButtonName) is RectTransform remove)
        {
            Vector2 pos = remove.anchoredPosition;
            remove.anchoredPosition = new Vector2(pos.x, pos.y - tabBlock);
        }

        if (FindNamedChild(panel, IngredScrollPanelName) is RectTransform scroll &&
            scroll.anchorMin.y <= 0.01f && scroll.anchorMax.y >= 0.99f)
        {
            Vector2 size = scroll.sizeDelta;
            Vector2 pos = scroll.anchoredPosition;
            scroll.sizeDelta = new Vector2(size.x, size.y - tabBlock);
            scroll.anchoredPosition = new Vector2(pos.x, pos.y - tabBlock * 0.5f);
        }
    }

    private void CreateIngredTabBar(Transform panel)
    {
        GameObject bar = new GameObject(IngredTabBarName, typeof(RectTransform));
        bar.transform.SetParent(panel, false);
        RectTransform rect = bar.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -IngredTabBarTop);
        rect.sizeDelta = new Vector2(-24f, IngredTabBarHeight);
        IgnoreUiLayout(bar);

        const float third = 1f / 3f;
        CreateIngredTabButton(bar.transform, IngredMaterialsTabName, "재료", 0f, third);
        CreateIngredTabButton(bar.transform, IngredCostTabName, "원가율", third, third * 2f);
        CreateIngredTabButton(bar.transform, IngredModelTabName, "모델", third * 2f, 1f);
    }

    private void EnsureModelTabOnExistingIngredBar(Transform panel)
    {
        Transform bar = panel.Find(IngredTabBarName);
        if (bar == null)
            return;

        const float third = 1f / 3f;
        PlaceMenuTab(bar.Find(IngredMaterialsTabName), 0f, third);
        PlaceMenuTab(bar.Find(IngredCostTabName), third, third * 2f);
        if (bar.Find(IngredModelTabName) == null)
            CreateIngredTabButton(bar, IngredModelTabName, "모델", third * 2f, 1f);
        else
            PlaceMenuTab(bar.Find(IngredModelTabName), third * 2f, 1f);

        if (panel.Find(IngredModelPageName) == null)
            CreateIngredModelPage(panel);
    }

    private void CreateIngredModelPage(Transform panel)
    {
        if (panel.Find(IngredModelPageName) != null)
            return;

        GameObject page = new GameObject(IngredModelPageName, typeof(RectTransform));
        page.transform.SetParent(panel, false);
        page.SetActive(false);
        RectTransform rect = page.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        float top = IngredTabBarTop + IngredTabBarHeight + 16f;
        rect.offsetMin = new Vector2(16f, 20f);
        rect.offsetMax = new Vector2(-16f, -top);
        IgnoreUiLayout(page);
    }

    private Button CreateIngredTabButton(
        Transform bar, string objectName, string caption, float anchorMinX, float anchorMaxX)
    {
        GameObject obj = new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        obj.transform.SetParent(bar, false);

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(anchorMinX, 0f);
        rect.anchorMax = new Vector2(anchorMaxX, 1f);
        rect.offsetMin = new Vector2(anchorMinX <= 0f ? 0f : 4f, 0f);
        rect.offsetMax = new Vector2(anchorMaxX >= 1f ? 0f : -4f, 0f);

        Image image = obj.GetComponent<Image>();
        image.color = WizardTheme.Field;
        WizardSkin.MakeRounded(image, 8);

        Button button = obj.GetComponent<Button>();
        WizardSkin.TintTransition(button);

        GameObject labelObject = new GameObject("Label", typeof(RectTransform));
        labelObject.transform.SetParent(obj.transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelObject.AddComponent<TextMeshProUGUI>();
        label.text = caption;
        label.alignment = TextAlignmentOptions.Center;
        label.color = WizardTheme.Ink;
        label.raycastTarget = false;
        ApplyPanelFont(bar.parent, label, 16f);
        return button;
    }

    private void CreateIngredCostPage(Transform panel)
    {
        GameObject page = new GameObject(IngredCostPageName, typeof(RectTransform));
        page.transform.SetParent(panel, false);
        RectTransform rect = page.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        float top = IngredTabBarTop + IngredTabBarHeight + 16f;
        rect.offsetMin = new Vector2(16f, 20f);
        rect.offsetMax = new Vector2(-16f, -top);
        IgnoreUiLayout(page);

        TextMeshProUGUI title = CreateIngredPageText(panel, page.transform, "FoodCostRatioTitle", "원가율");
        PlaceTop(title.rectTransform, 0f, 22f);
        title.fontSize = 15f;
        title.color = WizardTheme.InkSub;
        title.alignment = TextAlignmentOptions.Center;

        TextMeshProUGUI value = CreateIngredPageText(panel, page.transform, FoodCostRatioValueName, "30%");
        PlaceTop(value.rectTransform, 26f, 36f);
        value.fontSize = 28f;
        value.fontStyle = FontStyles.Bold;
        value.color = WizardTheme.Ink;
        value.alignment = TextAlignmentOptions.Center;

        CreateFoodCostRatioSlider(page.transform);

        TextMeshProUGUI reasonHeading = CreateIngredPageText(panel, page.transform, "FoodCostRatioReasonHeading", "알림");
        PlaceTop(reasonHeading.rectTransform, 112f, 22f);
        reasonHeading.fontSize = 15f;
        reasonHeading.color = WizardTheme.InkSub;
        reasonHeading.alignment = TextAlignmentOptions.MidlineLeft;

        CreateIngredAlertList(page.transform);

        page.SetActive(false);
    }

    private void CreateFoodCostRatioSlider(Transform page)
    {
        GameObject sliderObject = new GameObject(
            FoodCostRatioSliderName, typeof(RectTransform), typeof(Slider));
        sliderObject.transform.SetParent(page, false);
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        PlaceTop(sliderRect, 72f, 28f);

        Image background = CreateSliderGraphic(sliderObject.transform, "Background", WizardTheme.Field, 6);
        Stretch(background.rectTransform, 0f, 0f, 8f, 8f);

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        Stretch(fillArea.GetComponent<RectTransform>(), 0f, 0f, 8f, 8f);

        Image fill = CreateSliderGraphic(fillArea.transform, "Fill", WizardTheme.Blue, 6);
        RectTransform fillRect = fill.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderObject.transform, false);
        Stretch(handleArea.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

        Image handle = CreateSliderGraphic(handleArea.transform, "Handle", Color.white, 10);
        RectTransform handleRect = handle.rectTransform;
        handleRect.anchorMin = new Vector2(0f, 0.5f);
        handleRect.anchorMax = new Vector2(0f, 0.5f);
        handleRect.sizeDelta = new Vector2(18f, 18f);
        handleRect.anchoredPosition = Vector2.zero;

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 10f;
        slider.maxValue = 60f;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(30f);
        fill.raycastTarget = false;
    }

    private static Image CreateSliderGraphic(Transform parent, string objectName, Color color, int radius)
    {
        GameObject obj = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        WizardSkin.MakeRounded(image, radius);
        return image;
    }

    private void WireIngredTabs(Transform panel)
    {
        Button materials = FindNamedChild(panel, IngredMaterialsTabName)?.GetComponent<Button>();
        if (materials != null)
        {
            materials.onClick.RemoveAllListeners();
            Transform captured = panel;
            materials.onClick.AddListener(() => ShowIngredTab(captured, IngredBoardPage.Materials));
            AudioManager.BindButtonClick(materials);
        }

        Button cost = FindNamedChild(panel, IngredCostTabName)?.GetComponent<Button>();
        if (cost != null)
        {
            cost.onClick.RemoveAllListeners();
            Transform captured = panel;
            cost.onClick.AddListener(() => ShowIngredTab(captured, IngredBoardPage.Cost));
            AudioManager.BindButtonClick(cost);
        }

        Button model = FindNamedChild(panel, IngredModelTabName)?.GetComponent<Button>();
        if (model != null)
        {
            model.onClick.RemoveAllListeners();
            Transform captured = panel;
            model.onClick.AddListener(() => ShowIngredTab(captured, IngredBoardPage.Model));
            AudioManager.BindButtonClick(model);
        }

        Slider slider = FindNamedChild(panel, FoodCostRatioSliderName)?.GetComponent<Slider>();
        if (slider != null)
        {
            slider.onValueChanged.RemoveAllListeners();
            Transform captured = panel;
            slider.onValueChanged.AddListener(value =>
            {
                SetFoodCostRatioValueText(captured, value);
                OnIngredDataChanged();
            });
        }
    }

    private enum IngredBoardPage
    {
        Materials,
        Cost,
        Model
    }

    private void ShowIngredTab(Transform panel, IngredBoardPage page)
    {
        if (panel == null)
            return;

        if (page != IngredBoardPage.Materials)
        {
            HideOpenIngredDropdowns();
            if (ingredDeletePanel == panel)
                SetIngredDeleteMode(panel, false);
        }

        bool materials = page == IngredBoardPage.Materials;
        bool cost = page == IngredBoardPage.Cost;
        SetDirectChildActive(panel, IngredScrollPanelName, materials);
        SetDirectChildActive(panel, AddIngredButtonName, materials);
        SetDirectChildActive(panel, RemoveIngredButtonName, materials);
        SetDirectChildActive(panel, IngredCostPageName, cost);
        SetDirectChildActive(panel, IngredModelPageName, page == IngredBoardPage.Model);
        StyleIngredTab(panel, IngredMaterialsTabName, materials);
        StyleIngredTab(panel, IngredCostTabName, cost);
        StyleIngredTab(panel, IngredModelTabName, page == IngredBoardPage.Model);

        // 꺼진 상태에서 만든 알림 행이 탭이 켜지는 순간 실제 너비로 높이를 잡게 한다.
        if (cost)
            RebuildAlertList(FindNamedChild(panel, IngredAlertListName));
    }

    public void SetFoodCostRatioReasons(Transform panel, IEnumerable<string> texts)
    {
        if (panel == null)
            return;

        EnsureIngredTabs(panel);
        Transform list = FindNamedChild(panel, IngredAlertListName);
        if (list == null)
            return;

        RemoveAlertRows(list, FoodCostRatioAlertRowName);
        if (texts != null)
        {
            foreach (string text in texts)
            {
                if (string.IsNullOrWhiteSpace(text))
                    continue;
                CreateAlertRow(panel, list, FoodCostRatioAlertRowName, WizardTheme.Blue, text.Trim());
            }
        }

        RebuildAlertList(list);
    }

    private void SetPriceAdjustAlert(Transform panel, float menuCost, float foodCostRatio)
    {
        if (panel == null)
            return;

        EnsureIngredTabs(panel);
        Transform list = FindNamedChild(panel, IngredAlertListName);
        if (list == null)
            return;

        RemoveAlertRows(list, PriceAlertRowName);
        float floor = MenuPriceRecommender.CostFloor(menuCost, foodCostRatio);
        if (menuCost > 0f && floor > 0f)
        {
            int recommended = Mathf.CeilToInt(floor);
            int costWon = Mathf.Max(1, Mathf.RoundToInt(menuCost));
            int percent = Mathf.RoundToInt(NormalizeFoodCostRatio(foodCostRatio) * 100f);
            string costText = FormatWon(costWon);
            string recommendedText = FormatWon(recommended);
            string text = "<b>" + costText + " ÷ " + percent + "% = " + recommendedText + "</b>\n" +
                "현재 계산된 값은 " + recommendedText + "입니다. " + recommendedText + " 이상을 추천합니다.";
            Transform row = CreateAlertRow(panel, list, PriceAlertRowName, WizardTheme.Red, text);
            row.SetAsFirstSibling();
        }

        RebuildAlertList(list);
    }

    private void SetRecommendedFoodCostRatioAlert(
        Transform panel, float ratio, string dominantSource, string dominantItemCd)
    {
        if (panel == null)
            return;

        if (ratio <= 0f)
        {
            SetFoodCostRatioReasons(panel, null);
            return;
        }

        int percent = Mathf.RoundToInt(ratio * 100f);
        int groupPercent = Mathf.RoundToInt(
            IngredientDatabase.RecommendedFoodCostRatio(dominantSource, dominantItemCd) * 100f);
        string text = IngredientDatabase.RecommendedFoodCostReason(dominantSource, dominantItemCd);
        if (percent != groupPercent)
            text += " 다른 재료까지 반영하면 " + percent + "%를 추천해요.";
        SetFoodCostRatioReasons(panel, new[] { text });
    }

    private void CreateIngredAlertList(Transform page)
    {
        GameObject listObject = new GameObject(IngredAlertListName, typeof(RectTransform));
        listObject.transform.SetParent(page, false);
        RectTransform rect = listObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = new Vector2(0f, -140f);

        VerticalLayoutGroup layout = listObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
    }

    private Transform CreateAlertRow(
        Transform panel, Transform list, string rowName, Color iconColor, string text)
    {
        GameObject row = new GameObject(rowName, typeof(RectTransform));
        row.transform.SetParent(list, false);

        float textWidth = 220f;
        TextMeshProUGUI measure = CreateIngredPageText(panel, row.transform, "Text", text);
        measure.fontSize = 15f;

        // 높이는 코드로 고정하지 않는다. 원가율 페이지가 꺼진 채로 만들어져도
        // 켜질 때 레이아웃이 실제 너비로 줄바꿈 높이를 계산한다.
        LayoutElement rowElement = row.AddComponent<LayoutElement>();
        rowElement.flexibleWidth = 1f;

        HorizontalLayoutGroup rowLayout = row.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 8f;
        rowLayout.childAlignment = TextAnchor.UpperLeft;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        GameObject iconSlot = new GameObject("Icon", typeof(RectTransform), typeof(LayoutElement));
        iconSlot.transform.SetParent(row.transform, false);
        iconSlot.transform.SetAsFirstSibling();
        LayoutElement iconLayout = iconSlot.GetComponent<LayoutElement>();
        iconLayout.preferredWidth = 22f;
        iconLayout.minWidth = 22f;
        iconLayout.flexibleWidth = 0f;
        iconLayout.preferredHeight = 22f;
        iconLayout.minHeight = 22f;

        GameObject icon = new GameObject("Circle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        icon.transform.SetParent(iconSlot.transform, false);
        RectTransform iconRect = icon.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 1f);
        iconRect.anchorMax = new Vector2(0f, 1f);
        iconRect.pivot = new Vector2(0f, 1f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(22f, 22f);
        Image iconImage = icon.GetComponent<Image>();
        iconImage.sprite = WizardSkin.Circle();
        iconImage.type = Image.Type.Simple;
        iconImage.preserveAspect = true;
        iconImage.color = iconColor;
        iconImage.raycastTarget = false;

        GameObject markObject = new GameObject("Mark", typeof(RectTransform));
        markObject.transform.SetParent(icon.transform, false);
        Stretch(markObject.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        TextMeshProUGUI mark = markObject.AddComponent<TextMeshProUGUI>();
        mark.text = "i";
        mark.alignment = TextAlignmentOptions.Center;
        mark.color = Color.white;
        mark.raycastTarget = false;
        ApplyPanelFont(panel, mark, 14f);
        mark.fontStyle = FontStyles.Bold;

        measure.color = WizardTheme.Ink;
        measure.alignment = TextAlignmentOptions.TopLeft;
        measure.textWrappingMode = TextWrappingModes.Normal;
        measure.overflowMode = TextOverflowModes.Overflow;
        LayoutElement textLayout = measure.gameObject.AddComponent<LayoutElement>();
        textLayout.flexibleWidth = 1f;
        textLayout.minWidth = 120f;
        textLayout.preferredWidth = textWidth;

        return row.transform;
    }

    private static void RemoveAlertRows(Transform list, string rowName)
    {
        if (list == null)
            return;

        for (int i = list.childCount - 1; i >= 0; i--)
        {
            Transform child = list.GetChild(i);
            if (child.name != rowName)
                continue;
            child.SetParent(null, false);
            DestroyUiObject(child.gameObject);
        }
    }

    private static void RebuildAlertList(Transform list)
    {
        if (list is RectTransform rect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
    }

    private static string FormatWon(int won)
    {
        return won.ToString("N0", CultureInfo.GetCultureInfo("ko-KR")) + "원";
    }

    private void ApplyFoodCostRatio(Transform panel, float ratio)
    {
        if (panel == null)
            return;

        EnsureIngredTabs(panel);
        float percent = Mathf.Round(NormalizeFoodCostRatio(ratio) * 100f);
        Slider slider = FindNamedChild(panel, FoodCostRatioSliderName)?.GetComponent<Slider>();
        if (slider != null)
            slider.SetValueWithoutNotify(percent);
        SetFoodCostRatioValueText(panel, percent);
    }

    private static float ReadFoodCostRatio(Transform panel)
    {
        Slider slider = FindNamedChild(panel, FoodCostRatioSliderName)?.GetComponent<Slider>();
        if (slider == null)
            return MenuPriceRecommender.TargetFoodCostRatio;
        return NormalizeFoodCostRatio(slider.value / 100f);
    }

    private static float NormalizeFoodCostRatio(float ratio)
    {
        if (ratio <= 0f)
            return MenuPriceRecommender.TargetFoodCostRatio;
        return Mathf.Clamp(ratio, 0.10f, 0.60f);
    }

    private static void SetFoodCostRatioValueText(Transform panel, float percent)
    {
        TextMeshProUGUI value = FindNamedChild(panel, FoodCostRatioValueName)?.GetComponent<TextMeshProUGUI>();
        if (value != null)
            value.text = Mathf.RoundToInt(percent) + "%";
    }

    private static void StyleIngredTab(Transform panel, string tabName, bool selected)
    {
        Transform tab = FindNamedChild(panel, tabName);
        if (tab == null)
            return;

        Image image = tab.GetComponent<Image>();
        if (image != null)
            image.color = selected ? WizardTheme.Blue : WizardTheme.Field;

        TextMeshProUGUI label = tab.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
            label.color = selected ? WizardTheme.OnBlue : WizardTheme.Ink;
    }

    private static TextMeshProUGUI CreateIngredPageText(
        Transform panel, Transform parent, string objectName, string text)
    {
        GameObject obj = new GameObject(objectName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI label = obj.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.raycastTarget = false;
        ApplyPanelFont(panel, label, 16f);
        return label;
    }

    private static void ApplyPanelFont(Transform panel, TextMeshProUGUI label, float size)
    {
        if (label == null)
            return;

        TextMeshProUGUI caption = FindNamedChild(panel, IngredInputFieldObjectName)
            ?.GetComponentInChildren<TextMeshProUGUI>(true);
        if (caption != null)
        {
            label.font = caption.font;
            if (caption.fontSharedMaterial != null)
                label.fontSharedMaterial = caption.fontSharedMaterial;
        }

        label.fontSize = size;
    }

    private static void PlaceTop(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -top);
        rect.sizeDelta = new Vector2(0f, height);
    }

    private static void Stretch(RectTransform rect, float left, float right, float bottom, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void SetDirectChildActive(Transform panel, string objectName, bool active)
    {
        Transform child = panel != null ? panel.Find(objectName) : null;
        if (child != null)
            child.gameObject.SetActive(active);
    }

    private static void IgnoreUiLayout(GameObject obj)
    {
        LayoutElement layout = obj.GetComponent<LayoutElement>();
        if (layout == null)
            layout = obj.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;
    }

    private static void DestroyUiObject(GameObject obj)
    {
        if (obj == null)
            return;
        if (Application.isPlaying)
            Destroy(obj);
        else
            DestroyImmediate(obj);
    }

    private static void RebuildIngredLayout(Transform content)
    {
        if (content is RectTransform rect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
    }

    private static void DetachAndDestroyIngredRow(Transform row)
    {
        if (row == null)
            return;
        row.SetParent(null, false);
        if (Application.isPlaying)
            Destroy(row.gameObject);
        else
            DestroyImmediate(row.gameObject);
    }

    private int CountIngredRows(Transform panel)
    {
        int count = 0;
        foreach (Transform _ in GetIngredRows(panel))
            count++;
        return count;
    }

    private static Transform GetFirstIngredRow(Transform panel)
    {
        foreach (Transform row in GetIngredRows(panel))
            return row;
        return null;
    }

    private static IEnumerable<Transform> GetIngredRows(Transform panel)
    {
        Transform content = FindNamedChild(panel, IngredRowParentName);
        if (content == null)
            yield break;

        List<Transform> rows = new List<Transform>();
        for (int i = 0; i < content.childCount; i++)
        {
            Transform child = content.GetChild(i);
            if (child.name == IngredRowObjectName)
                rows.Add(child);
        }

        rows.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
        foreach (Transform row in rows)
            yield return row;
    }

    private Transform GetIngredPanelAt(int index)
    {
        int current = 0;
        foreach (Transform panel in GetIngredPanels())
        {
            if (current == index)
                return panel;
            current++;
        }
        return null;
    }

    private Transform GetOpenIngredPanel()
    {
        foreach (Transform panel in GetIngredPanels())
        {
            if (panel != null && panel.gameObject.activeSelf)
                return panel;
        }
        return null;
    }

    private static Transform FindNamedChild(Transform root, string objectName)
    {
        if (root == null)
            return null;
        if (root.name == objectName)
            return root;

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child != null && child.name == objectName)
                return child;
        }

        return null;
    }

    private IEnumerator WarmUpInactiveIngredPanels()
    {
        if (!Application.isPlaying)
            yield break;

        List<Transform> warmed = new List<Transform>();
        List<CanvasGroup> hidden = new List<CanvasGroup>();

        foreach (Transform panel in GetIngredPanels())
        {
            if (panel == null || panel.gameObject.activeSelf)
                continue;

            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group == null)
                group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            hidden.Add(group);
            panel.gameObject.SetActive(true);
            warmed.Add(panel);
        }

        if (warmed.Count == 0)
            yield break;

        yield return null;

        for (int i = 0; i < warmed.Count; i++)
        {
            if (warmed[i] != null)
                warmed[i].gameObject.SetActive(false);
        }

        for (int i = 0; i < hidden.Count; i++)
        {
            if (hidden[i] == null)
                continue;
            hidden[i].alpha = 1f;
            hidden[i].blocksRaycasts = true;
        }
    }

    private void HideAllCostRecImages()
    {
        foreach (Transform row in GetMenuRows())
            SetCostRecVisible(row, false);
    }

    private void ScheduleApplyMenus()
    {
        if (!isActiveAndEnabled || !Application.isPlaying)
        {
            ApplyMenusToBlocks();
            return;
        }

        if (applyMenusRoutine != null)
            StopCoroutine(applyMenusRoutine);
        applyMenusRoutine = StartCoroutine(DebouncedApplyMenus());
    }

    private IEnumerator DebouncedApplyMenus()
    {
        yield return new WaitForSeconds(0.35f);
        ApplyMenusToBlocks();
        applyMenusRoutine = null;
    }

    private void SchedulePriceRecommend()
    {
        if (!isActiveAndEnabled || !Application.isPlaying)
            return;

        if (recommendRoutine != null)
            StopCoroutine(recommendRoutine);
        recommendRoutine = StartCoroutine(DebouncedPriceRecommend());
    }

    private IEnumerator DebouncedPriceRecommend()
    {
        yield return new WaitForSeconds(0.35f);
        yield return RefreshPriceRecommendations();
        recommendRoutine = null;
    }

    private IEnumerator RefreshPriceRecommendations()
    {
        int requestId = ++recommendRequestId;
        EnsureIngredientApiClient();
        EnsureMenuRowsParentResolved();
        ResolveIngredRefs();

        List<string> needed = new List<string>();
        int menuIndex = 0;
        foreach (Transform _ in GetMenuRows())
        {
            Transform panel = GetIngredPanelAt(menuIndex);
            foreach (PendingIngredCost pending in CollectPendingCosts(panel))
            {
                if (!needed.Contains(pending.cacheKey))
                    needed.Add(pending.cacheKey);
                RequestIngredientPrice(pending.source, pending.itemCd, pending.cacheKey);
            }
            menuIndex++;
        }

        float timeout = Time.realtimeSinceStartup + 15f;
        while (requestId == recommendRequestId)
        {
            bool waiting = false;
            for (int i = 0; i < needed.Count; i++)
            {
                string key = needed[i];
                if (ingredientPriceCache.ContainsKey(key) || ingredientPriceFailed.Contains(key))
                    continue;
                waiting = true;
                break;
            }

            if (!waiting || Time.realtimeSinceStartup >= timeout)
                break;
            yield return null;
        }

        if (Time.realtimeSinceStartup >= timeout)
        {
            for (int i = 0; i < needed.Count; i++)
            {
                string key = needed[i];
                if (ingredientPriceCache.ContainsKey(key))
                    continue;
                ingredientPriceInFlight.Remove(key);
                ingredientPriceFailed.Add(key);
            }
        }

        if (requestId != recommendRequestId)
            yield break;

        ApplyCostFloorBadges();
    }

    private void RequestIngredientPrice(string source, string itemCd, string cacheKey)
    {
        if (ingredientPriceCache.ContainsKey(cacheKey) ||
            ingredientPriceInFlight.Contains(cacheKey) ||
            ingredientApiClient == null)
            return;

        ingredientPriceFailed.Remove(cacheKey);
        ingredientPriceInFlight.Add(cacheKey);
        ingredientApiClient.Get(source, itemCd, data =>
        {
            ingredientPriceInFlight.Remove(cacheKey);
            if (data != null)
                ingredientPriceCache[cacheKey] = data;
            else
                ingredientPriceFailed.Add(cacheKey);
        }, error =>
        {
            ingredientPriceInFlight.Remove(cacheKey);
            ingredientPriceFailed.Add(cacheKey);
            if (!string.IsNullOrEmpty(error))
                Debug.LogWarning("[재료 시세] " + error);
        }, "전국");
    }

    private void ApplyCostFloorBadges()
    {
        int menuIndex = 0;
        foreach (Transform row in GetMenuRows())
        {
            TryGetRowInputs(row, out _, out TMP_InputField priceInput);
            int salePrice = 0;
            if (priceInput != null)
                int.TryParse(priceInput.text.Trim(), out salePrice);

            float menuCost = 0f;
            float weightedRatio = 0f;
            float dominantCost = 0f;
            string dominantSource = null;
            string dominantItemCd = null;
            bool anyValid = false;
            foreach (PendingIngredCost pending in CollectPendingCosts(GetIngredPanelAt(menuIndex)))
            {
                if (!ingredientPriceCache.TryGetValue(pending.cacheKey, out IngredientResponse data))
                    continue;
                if (!IngredientPricePicker.TryPickNationwide(data, out IngredientPriceRow priceRow))
                    continue;
                float lineCost = IngredientPricePicker.IngredientCost(
                    priceRow, pending.amount, pending.source, pending.itemCd);
                if (lineCost <= 0f)
                    continue;
                menuCost += lineCost;
                weightedRatio += lineCost * IngredientDatabase.RecommendedFoodCostRatio(
                    pending.source, pending.itemCd);
                if (lineCost > dominantCost)
                {
                    dominantCost = lineCost;
                    dominantSource = pending.source;
                    dominantItemCd = pending.itemCd;
                }
                anyValid = true;
            }

            Transform panel = GetIngredPanelAt(menuIndex);
            float foodCostRatio = ReadFoodCostRatio(panel);
            bool showUp = anyValid &&
                MenuPriceRecommender.ShouldRecommendUp(salePrice, menuCost, foodCostRatio);
            SetCostRecVisible(row, showUp);
            SetPriceAdjustAlert(panel, anyValid ? menuCost : 0f, foodCostRatio);
            SetRecommendedFoodCostRatioAlert(
                panel, anyValid ? weightedRatio / menuCost : 0f, dominantSource, dominantItemCd);
            menuIndex++;
        }
    }

    private static IEnumerable<PendingIngredCost> CollectPendingCosts(Transform panel)
    {
        if (panel == null)
            yield break;

        foreach (Transform row in GetIngredRows(panel))
        {
            if (!TryReadIngredientRow(row, out MenuIngredientEntry entry))
                continue;
            if (string.IsNullOrWhiteSpace(entry.source) || string.IsNullOrWhiteSpace(entry.itemCd))
                continue;
            if (entry.grams <= 0f)
                continue;

            yield return new PendingIngredCost
            {
                source = entry.source,
                itemCd = entry.itemCd,
                amount = entry.grams,
                cacheKey = entry.source + "/" + entry.itemCd
            };
        }
    }

    private void SetCostRecVisible(Transform menuRow, bool showUp)
    {
        if (menuRow == null)
            return;

        Transform imageTransform = FindNamedChild(menuRow, CostRecImageName);
        if (imageTransform == null)
            return;

        Image image = imageTransform.GetComponent<Image>();
        if (!showUp || costRecIcons == null || costRecIcons.up == null)
        {
            imageTransform.gameObject.SetActive(false);
            return;
        }

        if (image != null)
            image.sprite = costRecIcons.up;
        imageTransform.gameObject.SetActive(true);
    }

    private struct PendingIngredCost
    {
        public string source;
        public string itemCd;
        public float amount;
        public string cacheKey;
    }

    private void EnsureMenuArchiveUi()
    {
        Transform panel = FindTransformByName(MenuPanelName);
        if (panel == null)
            return;

        if (panel.Find(MenuTabBarName) == null)
        {
            CaptureMenuFont(panel);
            CreateMenuTabBar(panel);
            CreateMenuArchivePage(panel);
            CreateMenuIndustryPage(panel);
            WireMenuTabs(panel);
            ShowMenuPage(MenuBoardPage.List);

            Transform border = panel.Find("SkinBorder");
            if (border != null)
                border.SetAsLastSibling();
        }
        else
        {
            EnsureIndustryTabOnExistingBar(panel);
        }

        if (panel.Find(MenuArchiveClearButtonName) == null)
        {
            CaptureMenuFont(panel);
            CreateMenuArchiveClearButton(panel);
            Transform border = panel.Find("SkinBorder");
            if (border != null)
                border.SetAsLastSibling();
        }

        LayoutMenuArchiveChrome(panel);
    }

    private static void LayoutMenuArchiveChrome(Transform panel)
    {
        if (panel.Find(MenuTabBarName) is RectTransform bar)
        {
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.anchoredPosition = new Vector2(0f, -MenuTabBarTop);
            bar.sizeDelta = new Vector2(-28f, MenuTabBarHeight);
        }

        if (panel.Find("RemoveMenu_Button") is RectTransform remove)
            PlaceMenuHeaderButton(remove);
        if (panel.Find(MenuArchiveClearButtonName) is RectTransform clear)
            PlaceMenuHeaderButton(clear);

        RectTransform scroll = panel.Find("Scroll_Panel") as RectTransform;
        if (scroll != null)
            scroll.offsetMax = new Vector2(scroll.offsetMax.x, -MenuListTopInset);

        if (panel.Find(MenuArchivePageName) is RectTransform page)
            PlaceMenuContentPage(page, scroll);
        if (panel.Find(MenuIndustryPageName) is RectTransform industry)
            PlaceMenuContentPage(industry, scroll);
    }

    private static void PlaceMenuContentPage(RectTransform page, RectTransform scroll)
    {
        float bottom = scroll != null ? scroll.offsetMin.y : 48f;
        page.anchorMin = Vector2.zero;
        page.anchorMax = Vector2.one;
        page.offsetMin = new Vector2(MenuArchiveSideInset, bottom);
        page.offsetMax = new Vector2(-MenuArchiveSideInset, -MenuListTopInset);
    }

    private static void PlaceMenuHeaderButton(RectTransform rect)
    {
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -MenuDeleteButtonTop);
        rect.sizeDelta = new Vector2(100f, 30f);
    }

    private void CaptureMenuFont(Transform panel)
    {
        if (menuFont != null || panel == null)
            return;

        TextMeshProUGUI sample = panel.GetComponentInChildren<TextMeshProUGUI>(true);
        if (sample == null)
            return;

        menuFont = sample.font;
        menuFontMaterial = sample.fontSharedMaterial;
    }

    private void ApplyMenuFont(TextMeshProUGUI label, float size)
    {
        if (label == null)
            return;

        if (menuFont != null)
        {
            label.font = menuFont;
            if (menuFontMaterial != null)
                label.fontSharedMaterial = menuFontMaterial;
        }

        label.fontSize = size;
    }

    private void CreateMenuTabBar(Transform panel)
    {
        GameObject bar = new GameObject(MenuTabBarName, typeof(RectTransform));
        bar.transform.SetParent(panel, false);
        RectTransform rect = bar.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -MenuTabBarTop);
        rect.sizeDelta = new Vector2(-28f, MenuTabBarHeight);
        IgnoreUiLayout(bar);

        const float third = 1f / 3f;
        CreateIngredTabButton(bar.transform, MenuListTabName, "메뉴", 0f, third);
        CreateIngredTabButton(bar.transform, MenuArchiveTabName, "기록", third, third * 2f);
        CreateIngredTabButton(bar.transform, MenuIndustryTabName, "업종", third * 2f, 1f);
        foreach (TextMeshProUGUI label in bar.GetComponentsInChildren<TextMeshProUGUI>(true))
            ApplyMenuFont(label, 16f);
    }

    private void EnsureIndustryTabOnExistingBar(Transform panel)
    {
        Transform bar = panel.Find(MenuTabBarName);
        if (bar == null)
            return;

        const float third = 1f / 3f;
        PlaceMenuTab(bar.Find(MenuListTabName), 0f, third);
        PlaceMenuTab(bar.Find(MenuArchiveTabName), third, third * 2f);
        if (bar.Find(MenuIndustryTabName) == null)
        {
            CaptureMenuFont(panel);
            CreateIngredTabButton(bar, MenuIndustryTabName, "업종", third * 2f, 1f);
            foreach (TextMeshProUGUI label in bar.GetComponentsInChildren<TextMeshProUGUI>(true))
                ApplyMenuFont(label, 16f);
        }
        else
        {
            PlaceMenuTab(bar.Find(MenuIndustryTabName), third * 2f, 1f);
        }

        if (panel.Find(MenuIndustryPageName) == null)
            CreateMenuIndustryPage(panel);
        WireMenuTabs(panel);
    }

    private static void PlaceMenuTab(Transform tab, float anchorMinX, float anchorMaxX)
    {
        if (tab is not RectTransform rect)
            return;

        rect.anchorMin = new Vector2(anchorMinX, 0f);
        rect.anchorMax = new Vector2(anchorMaxX, 1f);
        rect.offsetMin = new Vector2(anchorMinX <= 0f ? 0f : 4f, 0f);
        rect.offsetMax = new Vector2(anchorMaxX >= 1f ? 0f : -4f, 0f);
    }

    private void CreateMenuArchiveClearButton(Transform panel)
    {
        GameObject obj = new GameObject(
            MenuArchiveClearButtonName,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        obj.transform.SetParent(panel, false);
        obj.SetActive(false);
        IgnoreUiLayout(obj);

        Image image = obj.GetComponent<Image>();
        image.color = WizardTheme.Field;
        WizardSkin.MakeRounded(image, 8);

        Button button = obj.GetComponent<Button>();
        WizardSkin.TintTransition(button);
        button.onClick.AddListener(ClearArchivedMenus);
        AudioManager.BindButtonClick(button);

        TextMeshProUGUI caption = CreateArchiveLabel(
            obj.transform, "Label", "비우기", TextAlignmentOptions.Center);
        RectTransform captionRect = caption.rectTransform;
        captionRect.anchorMin = Vector2.zero;
        captionRect.anchorMax = Vector2.one;
        captionRect.offsetMin = Vector2.zero;
        captionRect.offsetMax = Vector2.zero;
        caption.raycastTarget = false;
    }

    private void ClearArchivedMenus()
    {
        if (archivedMenus.Count == 0)
            return;

        archivedMenus.Clear();
        RefreshMenuArchiveList();
        SaveProfile();
        BlockEditorProjectStorage.ScheduleAutoSave();
    }

    private void CreateMenuArchivePage(Transform panel)
    {
        RectTransform listArea = panel.Find("Scroll_Panel") as RectTransform;

        GameObject page = new GameObject(MenuArchivePageName, typeof(RectTransform));
        page.transform.SetParent(panel, false);
        RectTransform pageRect = page.GetComponent<RectTransform>();
        pageRect.anchorMin = Vector2.zero;
        pageRect.anchorMax = Vector2.one;
        float bottom = listArea != null ? listArea.offsetMin.y : 48f;
        pageRect.offsetMin = new Vector2(MenuArchiveSideInset, bottom);
        pageRect.offsetMax = new Vector2(-MenuArchiveSideInset, -MenuListTopInset);
        IgnoreUiLayout(page);

        GameObject emptyObject = new GameObject("MenuArchiveEmpty", typeof(RectTransform));
        emptyObject.transform.SetParent(page.transform, false);
        RectTransform emptyRect = emptyObject.GetComponent<RectTransform>();
        emptyRect.anchorMin = Vector2.zero;
        emptyRect.anchorMax = Vector2.one;
        emptyRect.offsetMin = Vector2.zero;
        emptyRect.offsetMax = Vector2.zero;
        TextMeshProUGUI emptyLabel = emptyObject.AddComponent<TextMeshProUGUI>();
        emptyLabel.text = "지운 메뉴나 재료가 없어요.";
        emptyLabel.alignment = TextAlignmentOptions.Center;
        emptyLabel.color = WizardTheme.InkSub;
        emptyLabel.raycastTarget = false;
        ApplyMenuFont(emptyLabel, 16f);
        menuArchiveEmpty = emptyObject;

        GameObject viewport = new GameObject(
            "Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        viewport.transform.SetParent(page.transform, false);
        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = Vector2.zero;
        viewportRect.offsetMax = Vector2.zero;
        Image viewportImage = viewport.GetComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.01f);
        viewportImage.raycastTarget = true;
        menuArchiveViewport = viewport;

        GameObject content = new GameObject(
            "Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(0f, 0f);

        VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.padding = new RectOffset(4, 4, 4, 4);
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = page.AddComponent<ScrollRect>();
        scroll.viewport = viewportRect;
        scroll.content = contentRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24f;
        menuArchiveContent = content.transform;
    }

    private void CreateMenuIndustryPage(Transform panel)
    {
        if (panel.Find(MenuIndustryPageName) != null)
            return;

        RectTransform listArea = panel.Find("Scroll_Panel") as RectTransform;
        GameObject page = new GameObject(MenuIndustryPageName, typeof(RectTransform));
        page.transform.SetParent(panel, false);
        page.SetActive(false);
        RectTransform pageRect = page.GetComponent<RectTransform>();
        pageRect.anchorMin = Vector2.zero;
        pageRect.anchorMax = Vector2.one;
        float bottom = listArea != null ? listArea.offsetMin.y : 48f;
        pageRect.offsetMin = new Vector2(MenuArchiveSideInset, bottom);
        pageRect.offsetMax = new Vector2(-MenuArchiveSideInset, -MenuListTopInset);
        IgnoreUiLayout(page);
    }

    private void WireMenuTabs(Transform panel)
    {
        Button listTab = FindNamedChild(panel, MenuListTabName)?.GetComponent<Button>();
        if (listTab != null)
        {
            listTab.onClick.RemoveAllListeners();
            listTab.onClick.AddListener(() => ShowMenuArchive(false));
            AudioManager.BindButtonClick(listTab);
        }

        Button archiveTab = FindNamedChild(panel, MenuArchiveTabName)?.GetComponent<Button>();
        if (archiveTab != null)
        {
            archiveTab.onClick.RemoveAllListeners();
            archiveTab.onClick.AddListener(() => ShowMenuPage(MenuBoardPage.Archive));
            AudioManager.BindButtonClick(archiveTab);
        }

        Button industryTab = FindNamedChild(panel, MenuIndustryTabName)?.GetComponent<Button>();
        if (industryTab != null)
        {
            industryTab.onClick.RemoveAllListeners();
            industryTab.onClick.AddListener(() => ShowMenuPage(MenuBoardPage.Industry));
            AudioManager.BindButtonClick(industryTab);
        }
    }

    private enum MenuBoardPage
    {
        List,
        Archive,
        Industry
    }

    private void ShowMenuArchive(bool archive)
    {
        ShowMenuPage(archive ? MenuBoardPage.Archive : MenuBoardPage.List);
    }

    private void ShowMenuPage(MenuBoardPage page)
    {
        Transform panel = FindTransformByName(MenuPanelName);
        if (panel == null)
            return;

        bool list = page == MenuBoardPage.List;
        bool archive = page == MenuBoardPage.Archive;
        // 다른 탭으로 가면 삭제 모드는 끈다.
        if (!list && menuDeleteMode)
            SetMenuDeleteMode(false);
        SetDirectChildActive(panel, "Scroll_Panel", list);
        SetDirectChildActive(panel, "AddMenu_Button", list);
        SetDirectChildActive(panel, "RemoveMenu_Button", list);
        SetDirectChildActive(panel, MenuArchiveClearButtonName, archive);
        SetDirectChildActive(panel, "MenuLimitLabel", false);
        SetDirectChildActive(panel, MenuArchivePageName, archive);
        SetDirectChildActive(panel, MenuIndustryPageName, page == MenuBoardPage.Industry);
        StyleIngredTab(panel, MenuListTabName, list);
        StyleIngredTab(panel, MenuArchiveTabName, archive);
        StyleIngredTab(panel, MenuIndustryTabName, page == MenuBoardPage.Industry);

        if (archive)
            RefreshMenuArchiveList();
    }

    private void RefreshMenuArchiveList()
    {
        if (menuArchiveContent == null)
            return;

        for (int i = menuArchiveContent.childCount - 1; i >= 0; i--)
        {
            Transform child = menuArchiveContent.GetChild(i);
            child.SetParent(null, false);
            DestroyUiObject(child.gameObject);
        }

        bool empty = archivedMenus.Count == 0;
        if (menuArchiveEmpty != null)
            menuArchiveEmpty.SetActive(empty);
        if (menuArchiveViewport != null)
            menuArchiveViewport.SetActive(!empty);

        for (int i = 0; i < archivedMenus.Count; i++)
        {
            MenuEntry entry = archivedMenus[i];
            bool canRestore = entry == null || !entry.isIngredient
                || TryGetIngredientRestoreTarget(entry, out Transform _);
            CreateArchiveRow(i, entry, canRestore);
        }

        if (menuArchiveContent is RectTransform contentRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
    }

    private void CreateArchiveRow(int index, MenuEntry entry, bool canRestore)
    {
        GameObject row = new GameObject(
            "ArchiveRow", typeof(RectTransform), typeof(LayoutElement), typeof(HorizontalLayoutGroup));
        row.transform.SetParent(menuArchiveContent, false);

        LayoutElement rowLayout = row.GetComponent<LayoutElement>();
        rowLayout.minHeight = 40f;
        rowLayout.preferredHeight = 40f;

        HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.padding = new RectOffset(8, 4, 0, 0);
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;

        bool isIngredient = entry != null && entry.isIngredient;
        string entryName = entry != null ? (entry.name ?? string.Empty).Trim() : string.Empty;
        int price = entry != null ? Mathf.Max(0, entry.price) : 0;

        CreateArchiveKindTag(row.transform, isIngredient);

        // 재료 기록은 어느 메뉴에서 지웠는지 이름 옆에 흐리게 붙인다.
        string owner = isIngredient && entry.ownerMenu != null ? entry.ownerMenu.Trim() : string.Empty;
        string nameText = isIngredient && owner.Length > 0
            ? $"{entryName}  <color=#{ColorUtility.ToHtmlStringRGB(WizardTheme.Mute)}>{owner}</color>"
            : entryName;
        TextMeshProUGUI nameLabel = CreateArchiveLabel(row.transform, "Name", nameText, TextAlignmentOptions.MidlineLeft);
        LayoutElement nameElement = nameLabel.gameObject.AddComponent<LayoutElement>();
        nameElement.flexibleWidth = 1f;
        nameElement.minWidth = 40f;
        nameLabel.overflowMode = TextOverflowModes.Ellipsis;
        nameLabel.enableWordWrapping = false;

        float grams = isIngredient && entry.ingredients != null && entry.ingredients.Count > 0 && entry.ingredients[0] != null
            ? entry.ingredients[0].grams
            : 0f;
        string amountText = isIngredient
            ? (grams > 0f ? MenuPriceRecommender.FormatAmount(grams) + "g" : string.Empty)
            : price.ToString("N0") + "원";
        TextMeshProUGUI priceLabel = CreateArchiveLabel(
            row.transform, "Price", amountText, TextAlignmentOptions.MidlineRight);
        LayoutElement priceElement = priceLabel.gameObject.AddComponent<LayoutElement>();
        priceElement.preferredWidth = 96f;
        priceElement.minWidth = 72f;
        priceLabel.enableWordWrapping = false;

        GameObject buttonObject = new GameObject(
            "RestoreButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        buttonObject.transform.SetParent(row.transform, false);
        LayoutElement buttonLayout = buttonObject.GetComponent<LayoutElement>();
        buttonLayout.preferredWidth = 64f;
        buttonLayout.minWidth = 64f;

        Image image = buttonObject.GetComponent<Image>();
        image.color = WizardTheme.Field;
        WizardSkin.MakeRounded(image, 8);

        Button button = buttonObject.GetComponent<Button>();
        WizardSkin.TintTransition(button);
        button.interactable = canRestore;
        int captured = index;
        if (isIngredient)
            button.onClick.AddListener(() => RestoreArchivedIngredient(captured));
        else
            button.onClick.AddListener(() => RestoreArchivedMenu(captured));
        AudioManager.BindButtonClick(button);

        TextMeshProUGUI caption = CreateArchiveLabel(
            buttonObject.transform, "Label", "복구", TextAlignmentOptions.Center);
        RectTransform captionRect = caption.rectTransform;
        captionRect.anchorMin = Vector2.zero;
        captionRect.anchorMax = Vector2.one;
        captionRect.offsetMin = Vector2.zero;
        captionRect.offsetMax = Vector2.zero;
        caption.raycastTarget = false;
    }

    private static readonly Color32 ArchiveIngredientTagColor = new Color32(52, 168, 83, 255);

    /// <summary>기록 줄 맨 왼쪽의 "메뉴"/"재료" 구분 꼬리표.</summary>
    private void CreateArchiveKindTag(Transform row, bool isIngredient)
    {
        GameObject tag = new GameObject(
            "KindTag", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        tag.transform.SetParent(row, false);
        LayoutElement tagLayout = tag.GetComponent<LayoutElement>();
        tagLayout.preferredWidth = tagLayout.minWidth = 44f;
        tagLayout.flexibleWidth = 0f;

        Image tagImage = tag.GetComponent<Image>();
        tagImage.color = isIngredient ? (Color)ArchiveIngredientTagColor : WizardTheme.Blue;
        tagImage.raycastTarget = false;
        WizardSkin.MakeRounded(tagImage, 6);

        TextMeshProUGUI tagLabel = CreateArchiveLabel(
            tag.transform, "Label", isIngredient ? "재료" : "메뉴", TextAlignmentOptions.Center);
        tagLabel.color = Color.white;
        tagLabel.fontSize = 14f;
        tagLabel.enableWordWrapping = false;
        RectTransform labelRect = tagLabel.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
    }

    private TextMeshProUGUI CreateArchiveLabel(
        Transform parent, string objectName, string text, TextAlignmentOptions alignment)
    {
        GameObject obj = new GameObject(objectName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI label = obj.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.alignment = alignment;
        label.color = WizardTheme.Ink;
        label.raycastTarget = false;
        ApplyMenuFont(label, 16f);
        return label;
    }

    private void EnsureMenuLimitLabel()
    {
        Transform label = FindTransformByName("MenuLimitLabel");
        if (label != null)
            label.gameObject.SetActive(false);
    }

    private static TMP_InputField FindInput(string name)
    {
        GameObject go = GameObject.Find(name);
        return go != null ? go.GetComponent<TMP_InputField>() : null;
    }
}

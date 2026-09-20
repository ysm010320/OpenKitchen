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
        public List<MenuIngredientEntry> ingredients = new List<MenuIngredientEntry>();
    }

    [Serializable]
    private class MenuCatalog
    {
        public List<MenuEntry> items = new List<MenuEntry>();
    }

    private TMP_InputField restaurantNameInput;
    private readonly List<TMP_InputField> menuNameInputs = new List<TMP_InputField>();
    private readonly List<TMP_InputField> menuPriceInputs = new List<TMP_InputField>();
    private Transform menuRowsParent;
    private GameObject menuRowTemplate;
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

    private const int MaxMenuRows = 5;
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
            if (catalog.items.Count >= MaxMenuRows) break;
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
                ingredients = CollectIngredients(GetIngredPanelAt(rowIndex))
            });
            rowIndex++;
        }
        return catalog;
    }

    public void LoadProfileIntoUI()
    {
        EnsureUiBound();

        if (restaurantNameInput != null)
            restaurantNameInput.SetTextWithoutNotify(
                PlayerPrefs.GetString(RestaurantNameKey, restaurantNameInput.text));

        string json = PlayerPrefs.GetString(MenuCatalogKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json)) return;
        MenuCatalog catalog = JsonUtility.FromJson<MenuCatalog>(json);
        if (catalog == null || catalog.items == null) return;

        int targetRows = Mathf.Clamp(Mathf.Max(1, catalog.items.Count), 1, MaxMenuRows);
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
            }
            else
            {
                nameInput?.SetTextWithoutNotify(string.Empty);
                priceInput?.SetTextWithoutNotify(string.Empty);
                ApplyIngredientsToPanel(ingredPanel, null);
            }
            rowIndex++;
        }

        if (isActiveAndEnabled && Application.isPlaying)
        {
            StartCoroutine(WarmUpInactiveIngredPanels());
            SchedulePriceRecommend();
        }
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
        if (menuRowsParent != null && menuRowTemplate != null) return;

        Transform template = FindTransformByName(MenuRowObjectName);
        if (template != null)
        {
            menuRowTemplate = template.gameObject;
            menuRowsParent = template.parent;
        }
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
            removeButton.onClick.RemoveListener(RemoveMenuRow);
            removeButton.onClick.AddListener(RemoveMenuRow);
        }

        menuRowButtonsBound = addButton != null || removeButton != null;
    }

    private void AddMenuRow()
    {
        if (CountMenuRows() >= MaxMenuRows)
        {
            Debug.Log("[식당 메뉴] 메뉴는 최대 5개까지 추가할 수 있습니다.");
            return;
        }

        AddMenuRowInternal(clearInputs: true);
        FindAndBindMenuInputs();
        SchedulePriceRecommend();
    }

    private void RemoveMenuRow()
    {
        if (CountMenuRows() <= 1) return;
        CloseIngredPanel();
        RemoveLastMenuRowInternal();
        Invoke(nameof(RefreshAfterRowRemoved), 0f);
    }

    private void EnsureMenuRowCount(int targetCount)
    {
        EnsureMenuRowsParentResolved();
        if (menuRowTemplate == null || menuRowsParent == null) return;

        targetCount = Mathf.Clamp(targetCount, 1, MaxMenuRows);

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

        GameObject row = Instantiate(menuRowTemplate, menuRowsParent);
        row.name = MenuRowObjectName;
        if (clearInputs)
        {
            foreach (TMP_InputField input in row.GetComponentsInChildren<TMP_InputField>(true))
                input.SetTextWithoutNotify(string.Empty);
        }

        AddIngredPanelClone();
    }

    private void RemoveLastMenuRowInternal()
    {
        if (menuRowsParent == null) return;
        List<Transform> rows = new List<Transform>();
        foreach (Transform row in GetMenuRows())
            rows.Add(row);
        if (rows.Count == 0) return;
        DetachAndDestroyRow(rows[rows.Count - 1]);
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

        targetCount = Mathf.Clamp(targetCount, 0, MaxMenuRows);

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
            }
            index++;
        }

        foreach (Transform panel in GetIngredPanels())
            BindIngredPanelControls(panel);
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
        if (ingredBox != null)
            ingredBox.SetAsLastSibling();
    }

    private bool armIngredDropdownOutsideClose;

    private void CloseIngredPanel()
    {
        HideOpenIngredDropdowns();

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
        if (!HasExpandedIngredDropdown())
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

    private bool HasExpandedIngredDropdown()
    {
        if (ingredBox == null || !ingredBox.gameObject.activeInHierarchy)
            return false;

        TMP_Dropdown[] dropdowns = ingredBox.GetComponentsInChildren<TMP_Dropdown>(true);
        for (int i = 0; i < dropdowns.Length; i++)
        {
            if (dropdowns[i] != null && dropdowns[i].IsExpanded)
                return true;
        }

        return false;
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

        EnsureFoodCostRatioLabel(panel);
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
            removeButton.onClick.RemoveAllListeners();
            Transform captured = panel;
            removeButton.onClick.AddListener(() => RemoveIngredRow(captured));
            AudioManager.BindButtonClick(removeButton);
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

    private void RemoveIngredRow(Transform panel)
    {
        if (panel == null)
            return;

        List<Transform> rows = new List<Transform>(GetIngredRows(panel));
        if (rows.Count <= 1)
            return;

        HideOpenIngredDropdowns();
        DetachAndDestroyIngredRow(rows[rows.Count - 1]);
        Transform content = FindNamedChild(panel, IngredRowParentName);
        RebuildIngredLayout(content);
        OnIngredDataChanged();
    }

    private void EnsureIngredRowCount(Transform panel, int targetCount)
    {
        if (panel == null)
            return;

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

    private void EnsureFoodCostRatioLabel(Transform panel)
    {
        if (panel == null || panel.Find(FoodCostRatioLabelName) != null)
            return;

        Transform remove = FindNamedChild(panel, RemoveIngredButtonName);
        if (remove == null)
            return;

        GameObject labelObject = new GameObject(FoodCostRatioLabelName);
        labelObject.transform.SetParent(panel, false);

        RectTransform rect = labelObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-40f, -5f);
        rect.sizeDelta = new Vector2(120f, 24f);

        TextMeshProUGUI label = labelObject.AddComponent<TextMeshProUGUI>();
        label.text = "원가율 30%";
        label.fontSize = 13f;
        label.alignment = TextAlignmentOptions.MidlineRight;
        label.color = new Color(0.2f, 0.24f, 0.3f, 0.9f);
        label.raycastTarget = false;

        TextMeshProUGUI caption = FindNamedChild(panel, IngredInputFieldObjectName)
            ?.GetComponentInChildren<TextMeshProUGUI>(true);
        if (caption != null)
        {
            label.font = caption.font;
            if (caption.fontSharedMaterial != null)
                label.fontSharedMaterial = caption.fontSharedMaterial;
            if (caption.fontSize > 0f)
                label.fontSize = Mathf.Max(10f, caption.fontSize - 6f);
        }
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
                anyValid = true;
            }

            bool showUp = anyValid && MenuPriceRecommender.ShouldRecommendUp(salePrice, menuCost);
            SetCostRecVisible(row, showUp);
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

    private void EnsureMenuLimitLabel()
    {
        GameObject panel = GameObject.Find("Menu_Panel");
        if (panel == null || panel.transform.Find("MenuLimitLabel") != null) return;

        GameObject labelObject = new GameObject("MenuLimitLabel");
        labelObject.transform.SetParent(panel.transform, false);
        RectTransform rect = labelObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 42f);
        rect.sizeDelta = new Vector2(180f, 24f);

        TextMeshProUGUI label = labelObject.AddComponent<TextMeshProUGUI>();
        label.text = "최대 5개까지";
        label.fontSize = 15f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.2f, 0.24f, 0.3f, 0.9f);
        label.raycastTarget = false;
    }

    private static TMP_InputField FindInput(string name)
    {
        GameObject go = GameObject.Find(name);
        return go != null ? go.GetComponent<TMP_InputField>() : null;
    }
}

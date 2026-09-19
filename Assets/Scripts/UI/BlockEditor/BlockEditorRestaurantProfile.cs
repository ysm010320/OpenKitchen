using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NodeSystem;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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
    private class MenuEntry
    {
        public string name;
        public int price;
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

    private const int MaxMenuRows = 5;
    private const string MenuRowObjectName = "Inputs_Panel";
    private const string IngredBoxObjectName = "Ingred_box";
    private const string IngredPanelObjectName = "Ingred_Panel";
    private const string IngredButtonObjectName = "Ingred_Button";
    private const string IngredBlockerObjectName = "Ingred_Blocker";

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
        FindAndBindUI();
        BindSaveAndRunButtons();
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
            if (input != null) input.onValueChanged.RemoveListener(OnMenuChanged);
        foreach (TMP_InputField input in menuPriceInputs)
            if (input != null) input.onValueChanged.RemoveListener(OnMenuChanged);

        menuNameInputs.Clear();
        menuPriceInputs.Clear();
        ResolveMenuRowsParent();
        ResolveIngredRefs();
        EnsureIngredPanelCount(CountMenuRows());

        foreach (Transform row in GetMenuRows())
        {
            TryGetRowInputs(row, out TMP_InputField nameInput, out TMP_InputField priceInput);
            if (nameInput != null) menuNameInputs.Add(nameInput);
            if (priceInput != null) menuPriceInputs.Add(priceInput);
        }

        foreach (TMP_InputField input in menuNameInputs)
            input.onValueChanged.AddListener(OnMenuChanged);
        foreach (TMP_InputField input in menuPriceInputs)
            input.onValueChanged.AddListener(OnMenuChanged);
        knownMenuInputCount = menuNameInputs.Count + menuPriceInputs.Count;
        BindIngredButtons();
    }

    private void OnMenuChanged(string _)
    {
        SaveProfile();
        ApplyMenusToBlocks();
        BlockEditorProjectStorage.ScheduleAutoSave();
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
        foreach (Transform row in GetMenuRows())
        {
            if (catalog.items.Count >= MaxMenuRows) break;
            TryGetRowInputs(row, out TMP_InputField nameInput, out TMP_InputField priceInput);
            string menuName = nameInput != null ? nameInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(menuName)) continue;
            int price = 0;
            if (priceInput != null)
                int.TryParse(priceInput.text.Trim(), out price);
            catalog.items.Add(new MenuEntry { name = menuName, price = Mathf.Max(0, price) });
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
            if (rowIndex < catalog.items.Count)
            {
                nameInput?.SetTextWithoutNotify(catalog.items[rowIndex].name ?? string.Empty);
                priceInput?.SetTextWithoutNotify(catalog.items[rowIndex].price.ToString());
            }
            else
            {
                nameInput?.SetTextWithoutNotify(string.Empty);
                priceInput?.SetTextWithoutNotify(string.Empty);
            }
            rowIndex++;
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

        GameObject template = GameObject.Find(MenuRowObjectName);
        if (template != null)
        {
            menuRowTemplate = template;
            menuRowsParent = template.transform.parent;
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

            Button button = ingredBlocker.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(CloseIngredPanel);
        }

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
    }

    private void AddIngredPanelClone()
    {
        ResolveIngredRefs();
        if (ingredBox == null || ingredPanelTemplate == null)
            return;

        GameObject panel = Instantiate(ingredPanelTemplate, ingredBox);
        panel.name = IngredPanelObjectName;
        panel.SetActive(false);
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
            if (child.name == IngredPanelObjectName)
                panels.Add(child);
        }

        panels.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
        foreach (Transform panel in panels)
            yield return panel;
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
            }
            index++;
        }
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
        target.SetAsLastSibling();
        if (ingredBox != null)
            ingredBox.SetAsLastSibling();
    }

    private void CloseIngredPanel()
    {
        foreach (Transform panel in GetIngredPanels())
            panel.gameObject.SetActive(false);

        if (ingredBlocker != null)
            ingredBlocker.SetActive(false);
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

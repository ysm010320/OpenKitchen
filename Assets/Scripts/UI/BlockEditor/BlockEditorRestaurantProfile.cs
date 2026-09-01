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
    private int knownMenuInputCount = -1;
    private bool menuRowButtonsBound;

    private const int MaxMenuRows = 5;
    private const string MenuRowObjectName = "Inputs_Panel";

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
        if (menuRowButtonsBound)
            return;

        GameObject addObject = GameObject.Find("AddMenu_Button");
        Button addButton = addObject != null ? addObject.GetComponent<Button>() : null;
        if (addButton != null)
        {
            addButton.onClick.RemoveListener(AddMenuRow);
            addButton.onClick.AddListener(AddMenuRow);
        }

        GameObject removeObject = GameObject.Find("RemoveMenu_Button");
        Button removeButton = removeObject != null ? removeObject.GetComponent<Button>() : null;
        if (removeButton != null)
        {
            removeButton.onClick.RemoveListener(RemoveMenuRow);
            removeButton.onClick.AddListener(RemoveMenuRow);
        }

        menuRowButtonsBound = true;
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

using System;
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
    private TMP_Dropdown sidoDropdown;
    private TMP_Dropdown sigunguDropdown;
    private TMP_Dropdown detailDropdown;
    private Transform menuRowsParent;
    private GameObject menuRowTemplate;
    private int knownMenuInputCount = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallInBlockEditor()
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
        LoadProfileIntoUI();
        ApplyMenusToBlocks();
        BindSaveAndRunButtons();
        EnsureReturnToMainMenuButton();
    }

    private void Update()
    {
        // 메뉴 추가 버튼이 새 입력 행을 만든 경우 자동으로 다시 연결합니다.
        int count = FindObjectsByType<TMP_InputField>(FindObjectsInactive.Include,
            FindObjectsSortMode.None).Count(IsMenuField);
        if (count != knownMenuInputCount)
        {
            FindAndBindMenuInputs();
            ApplyMenusToBlocks();
        }
    }

    private void OnDisable()
    {
        // 메인 메뉴로 씬을 이동하는 순간에도 마지막 입력값을 보존합니다.
        SaveProfile();
    }

    private void FindAndBindUI()
    {
        restaurantNameInput = FindInput("RestaurantName_InputField");
        sidoDropdown = FindDropdown("Location_sido_Dropdown");
        sigunguDropdown = FindDropdown("Location_sigungu_Dropdown");
        detailDropdown = FindDropdown("Location_eupmyeondong_Dropdown (2)");
        FindAndBindMenuInputs();
        BindMenuRowButtons();
        EnsureMenuLimitLabel();

        if (restaurantNameInput != null)
            restaurantNameInput.onValueChanged.AddListener(_ => SaveProfile());
        BindDropdown(sidoDropdown);
        BindDropdown(sigunguDropdown);
        BindDropdown(detailDropdown);
    }

    private void FindAndBindMenuInputs()
    {
        foreach (TMP_InputField input in menuNameInputs)
            if (input != null) input.onValueChanged.RemoveListener(OnMenuChanged);
        foreach (TMP_InputField input in menuPriceInputs)
            if (input != null) input.onValueChanged.RemoveListener(OnMenuChanged);

        menuNameInputs.Clear();
        menuPriceInputs.Clear();

        TMP_InputField[] inputs = FindObjectsByType<TMP_InputField>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (TMP_InputField input in inputs)
        {
            string lower = input.gameObject.name.ToLowerInvariant();
            if (lower.Contains("menu") && !lower.Contains("restaurant"))
                menuNameInputs.Add(input);
            else if (lower.Contains("price") || lower.Contains("cost"))
                menuPriceInputs.Add(input);
        }

        menuNameInputs.Sort(CompareHierarchyOrder);
        menuPriceInputs.Sort(CompareHierarchyOrder);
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

        SaveDropdown(LocationSidoKey, sidoDropdown);
        SaveDropdown(LocationSigunguKey, sigunguDropdown);
        SaveDropdown(LocationDetailKey, detailDropdown);
        PlayerPrefs.SetString(MenuCatalogKey, JsonUtility.ToJson(BuildCatalog()));
        PlayerPrefs.Save();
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
        BlockEditorRestaurantProfile profile =
            FindFirstObjectByType<BlockEditorRestaurantProfile>();
        if (profile == null) return;
        profile.SaveProfile();
        profile.ApplyMenusToBlocks();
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
        for (int i = 0; i < menuNameInputs.Count && i < 5; i++)
        {
            string menuName = menuNameInputs[i] != null
                ? menuNameInputs[i].text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(menuName)) continue;
            int price = 0;
            if (i < menuPriceInputs.Count && menuPriceInputs[i] != null)
                int.TryParse(menuPriceInputs[i].text.Trim(), out price);
            catalog.items.Add(new MenuEntry { name = menuName, price = Mathf.Max(0, price) });
        }
        return catalog;
    }

    private void LoadProfileIntoUI()
    {
        if (restaurantNameInput != null)
            restaurantNameInput.SetTextWithoutNotify(
                PlayerPrefs.GetString(RestaurantNameKey, restaurantNameInput.text));
        LoadDropdown(LocationSidoKey, sidoDropdown);
        LoadDropdown(LocationSigunguKey, sigunguDropdown);
        LoadDropdown(LocationDetailKey, detailDropdown);

        string json = PlayerPrefs.GetString(MenuCatalogKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json)) return;
        MenuCatalog catalog = JsonUtility.FromJson<MenuCatalog>(json);
        if (catalog == null || catalog.items == null) return;
        for (int i = 0; i < catalog.items.Count && i < menuNameInputs.Count; i++)
        {
            menuNameInputs[i].SetTextWithoutNotify(catalog.items[i].name ?? string.Empty);
            if (i < menuPriceInputs.Count)
                menuPriceInputs[i].SetTextWithoutNotify(catalog.items[i].price.ToString());
        }
    }

    private void BindSaveAndRunButtons()
    {
        foreach (Button button in FindObjectsByType<Button>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string name = button.gameObject.name;
            if (name == "Button_SaveGraph" || name.Contains("RunSimulation") ||
                name == "Apply_Button")
                button.onClick.AddListener(SaveApplyAndRefreshWizard);
        }
    }

    private void SaveApplyAndRefreshWizard()
    {
        SaveProfile();
        ApplyMenusToBlocks();

        BlockEditorWizardPanel wizard =
            FindFirstObjectByType<BlockEditorWizardPanel>();
        if (wizard != null) wizard.RefreshCurrentStep();
    }

    /// <summary>
    /// "적용" 버튼 디자인을 그대로 복제해 바로 위에 "돌아가기" 버튼을 만듭니다.
    /// 누르면 저장하고 메인 메뉴 씬으로 돌아갑니다.
    /// </summary>
    private void EnsureReturnToMainMenuButton()
    {
        if (GameObject.Find("ReturnToMainMenu_Button") != null) return;

        GameObject applyButtonObject = GameObject.Find("Apply_Button");
        if (applyButtonObject == null) return;

        GameObject returnButtonObject =
            Instantiate(applyButtonObject, applyButtonObject.transform.parent);
        returnButtonObject.name = "ReturnToMainMenu_Button";

        RectTransform applyRect = applyButtonObject.GetComponent<RectTransform>();
        RectTransform returnRect = returnButtonObject.GetComponent<RectTransform>();
        float buttonHeight = Mathf.Max(1f, applyRect.rect.height);
        returnRect.anchoredPosition =
            applyRect.anchoredPosition + new Vector2(0f, buttonHeight + 12f);

        Button returnButton = returnButtonObject.GetComponent<Button>();
        returnButton.onClick.RemoveAllListeners();
        returnButton.onClick.AddListener(SaveAndReturnToMainMenu);

        TMP_Text tmpLabel = returnButtonObject.GetComponentInChildren<TMP_Text>(true);
        if (tmpLabel != null)
        {
            tmpLabel.text = "돌아가기";
        }
        else
        {
            Text legacyLabel = returnButtonObject.GetComponentInChildren<Text>(true);
            if (legacyLabel != null) legacyLabel.text = "돌아가기";
        }
    }

    private void SaveAndReturnToMainMenu()
    {
        SaveProfile();
        ApplyMenusToBlocks();
        SceneManager.LoadScene("MainMenu");
    }

    private void BindMenuRowButtons()
    {
        GameObject template = GameObject.Find("Inputs_Panel");
        if (template != null)
        {
            menuRowTemplate = template;
            menuRowsParent = template.transform.parent;
        }

        GameObject addObject = GameObject.Find("AddMenu_Button");
        Button addButton = addObject != null ? addObject.GetComponent<Button>() : null;
        if (addButton != null) addButton.onClick.AddListener(AddMenuRow);

        GameObject removeObject = GameObject.Find("RemoveMenu_Button");
        Button removeButton = removeObject != null ? removeObject.GetComponent<Button>() : null;
        if (removeButton != null) removeButton.onClick.AddListener(RemoveMenuRow);
    }

    private void AddMenuRow()
    {
        if (menuRowTemplate == null || menuRowsParent == null) return;
        int rowCount = 0;
        for (int i = 0; i < menuRowsParent.childCount; i++)
            if (menuRowsParent.GetChild(i).name == "Inputs_Panel") rowCount++;
        if (rowCount >= 5)
        {
            Debug.Log("[식당 메뉴] 메뉴는 최대 5개까지 추가할 수 있습니다.");
            return;
        }

        GameObject row = Instantiate(menuRowTemplate, menuRowsParent);
        row.name = "Inputs_Panel";
        foreach (TMP_InputField input in row.GetComponentsInChildren<TMP_InputField>(true))
            input.SetTextWithoutNotify(string.Empty);
        FindAndBindMenuInputs();
    }

    private void RemoveMenuRow()
    {
        if (menuRowsParent == null) return;
        List<Transform> rows = new List<Transform>();
        for (int i = 0; i < menuRowsParent.childCount; i++)
        {
            Transform child = menuRowsParent.GetChild(i);
            if (child.name == "Inputs_Panel") rows.Add(child);
        }
        if (rows.Count <= 1) return;
        Destroy(rows[rows.Count - 1].gameObject);
        Invoke(nameof(RefreshAfterRowRemoved), 0f);
    }

    private void RefreshAfterRowRemoved()
    {
        FindAndBindMenuInputs();
        SaveProfile();
        ApplyMenusToBlocks();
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

    private static TMP_Dropdown FindDropdown(string name)
    {
        GameObject go = GameObject.Find(name);
        return go != null ? go.GetComponent<TMP_Dropdown>() : null;
    }

    private static bool IsMenuField(TMP_InputField input)
    {
        string name = input.gameObject.name.ToLowerInvariant();
        return (name.Contains("menu") && !name.Contains("restaurant")) ||
            name.Contains("price") || name.Contains("cost");
    }

    private static int CompareHierarchyOrder(TMP_InputField a, TMP_InputField b)
    {
        int parentOrder = a.transform.parent.GetSiblingIndex()
            .CompareTo(b.transform.parent.GetSiblingIndex());
        return parentOrder != 0
            ? parentOrder
            : a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex());
    }

    private void BindDropdown(TMP_Dropdown dropdown)
    {
        if (dropdown != null) dropdown.onValueChanged.AddListener(_ => SaveProfile());
    }

    private static void SaveDropdown(string key, TMP_Dropdown dropdown)
    {
        if (dropdown != null && dropdown.options.Count > 0)
            PlayerPrefs.SetString(key, dropdown.options[dropdown.value].text);
    }

    private static void LoadDropdown(string key, TMP_Dropdown dropdown)
    {
        if (dropdown == null || !PlayerPrefs.HasKey(key)) return;
        string value = PlayerPrefs.GetString(key);
        int index = dropdown.options.FindIndex(option => option.text == value);
        if (index >= 0) dropdown.SetValueWithoutNotify(index);
        dropdown.RefreshShownValue();
    }
}

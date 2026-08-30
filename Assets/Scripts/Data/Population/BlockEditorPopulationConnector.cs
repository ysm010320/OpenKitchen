using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class BlockEditorPopulationConnector : MonoBehaviour
{
    public const string RegionCodeKey = "RestaurantRegionCode";
    public const string PopulationKey = "RestaurantPopulation";
    public const string PopulationRegionNameKey = "RestaurantPopulationRegionName";
    public const string PopulationUpdatedAtKey = "RestaurantPopulationUpdatedAt";
    public const string PopulationStatusKey = "RestaurantPopulationStatus";

    private static readonly string[] PlaceholderOptions =
    {
        "Option A",
        "Option B",
        "Option C"
    };

    private TMP_Dropdown sidoDropdown;
    private TMP_Dropdown sigunguDropdown;
    private TMP_Dropdown dongDropdown;
    private PopulationApiClient apiClient;
    private bool listenersBound;
    private bool initialized;
    private bool suppressDropdownEvents;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if ((sceneName != "BlockEditor" && sceneName != "BlockEditorWizard") ||
            FindFirstObjectByType<BlockEditorPopulationConnector>() != null)
            return;

        new GameObject("BlockEditorPopulationConnector")
            .AddComponent<BlockEditorPopulationConnector>();
    }

    private void Start()
    {
        if (PlayerPrefs.GetInt(BlockEditorProjectStorage.PendingLoadKey, 0) == 1)
            return;

        RunNormalStartupInternal();
    }

    public static void RunNormalStartupIfNeeded()
    {
        BlockEditorPopulationConnector connector =
            FindFirstObjectByType<BlockEditorPopulationConnector>();
        if (connector != null)
            connector.RunNormalStartupInternal();
    }

    private void RunNormalStartupInternal()
    {
        if (!EnsureInitialized(out string error))
        {
            Debug.LogWarning($"인구 연동: {error}");
            return;
        }

        ApplySavedLocationToDropdowns();

        if (HasValidPopulationCacheFromPrefs() || HasValidPopulationCacheForCurrentSelection())
        {
            RefreshWizard();
            return;
        }

        if (HasSavedLocationInPrefs())
            RequestSelectedPopulation(forceRefresh: true);
    }

    public static bool IsPlaceholderOption(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return true;

        for (int i = 0; i < PlaceholderOptions.Length; i++)
        {
            if (string.Equals(text.Trim(), PlaceholderOptions[i],
                    System.StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static void FlushLocationToPrefs()
    {
        BlockEditorPopulationConnector connector =
            FindFirstObjectByType<BlockEditorPopulationConnector>();
        if (connector == null)
            return;

        if (!connector.EnsureInitialized(out _))
            return;

        connector.SaveLocation(scheduleAutoSave: false);
    }

    public static void SanitizeLocationPrefs()
    {
        SanitizeLocationPref(BlockEditorRestaurantProfile.LocationSidoKey);
        SanitizeLocationPref(BlockEditorRestaurantProfile.LocationSigunguKey);
        SanitizeLocationPref(BlockEditorRestaurantProfile.LocationDetailKey);
    }

    public static void RefreshFromSavedLocation(bool forceRebind = false)
    {
        BlockEditorPopulationConnector connector =
            FindFirstObjectByType<BlockEditorPopulationConnector>();
        if (connector != null)
            connector.RefreshFromSavedLocationInternal(forceRebind);
    }

    private void RefreshFromSavedLocationInternal(bool forceRebind)
    {
        if (forceRebind)
            ResetInitialization();

        if (!EnsureInitialized(out string error))
        {
            Debug.LogWarning($"인구 연동 복원: {error}");
            return;
        }

        SanitizeLocationPrefs();
        ApplySavedLocationToDropdowns();

        if (HasValidPopulationCacheFromPrefs() || HasValidPopulationCacheForCurrentSelection())
        {
            RefreshWizard();
            return;
        }

        if (HasSavedLocationInPrefs())
            RequestSelectedPopulation(forceRefresh: true);
    }

    private void ResetInitialization()
    {
        initialized = false;
        listenersBound = false;
        sidoDropdown = null;
        sigunguDropdown = null;
        dongDropdown = null;
    }

    private bool EnsureInitialized(out string error)
    {
        error = null;
        if (initialized)
            return true;

        if (apiClient == null)
            apiClient = gameObject.AddComponent<PopulationApiClient>();

        sidoDropdown = FindDropdown("Location_sido_Dropdown");
        sigunguDropdown = FindDropdown("Location_sigungu_Dropdown");
        dongDropdown = FindDropdown("Location_eupmyeondong_Dropdown (2)");

        if (sidoDropdown == null || sigunguDropdown == null || dongDropdown == null)
        {
            error = "시/군/구 드롭다운을 찾지 못했습니다.";
            return false;
        }

        if (!PopulationRegionDatabase.TryLoad(out error))
            return false;

        SanitizeLocationPrefs();
        BindDropdownListeners();
        initialized = true;
        return true;
    }

    private void BindDropdownListeners()
    {
        if (listenersBound) return;

        sidoDropdown.onValueChanged.AddListener(OnSidoChanged);
        sigunguDropdown.onValueChanged.AddListener(OnSigunguChanged);
        dongDropdown.onValueChanged.AddListener(OnDongChanged);
        listenersBound = true;
    }

    private void OnSidoChanged(int _)
    {
        if (suppressDropdownEvents) return;

        RefreshSigungu(string.Empty);
        RefreshDong(string.Empty);
        SaveLocation();
        RequestSelectedPopulation(forceRefresh: true);
    }

    private void OnSigunguChanged(int _)
    {
        if (suppressDropdownEvents) return;

        RefreshDong(string.Empty);
        SaveLocation();
        RequestSelectedPopulation(forceRefresh: true);
    }

    private void OnDongChanged(int _)
    {
        if (suppressDropdownEvents) return;

        RequestSelectedPopulation(forceRefresh: true);
    }

    private void ApplySavedLocationToDropdowns()
    {
        suppressDropdownEvents = true;
        try
        {
            string savedSido = ReadLocationPref(BlockEditorRestaurantProfile.LocationSidoKey);
            SetOptions(sidoDropdown, PopulationRegionDatabase.GetSidoList(), savedSido);
            RefreshSigungu(ReadLocationPref(BlockEditorRestaurantProfile.LocationSigunguKey));
            RefreshDong(ReadLocationPref(BlockEditorRestaurantProfile.LocationDetailKey));
        }
        finally
        {
            suppressDropdownEvents = false;
        }
    }

    private void RefreshSigungu(string preferred)
    {
        string sido = ReadLocationPref(BlockEditorRestaurantProfile.LocationSidoKey);
        if (string.IsNullOrEmpty(sido))
            sido = Current(sidoDropdown);

        SetOptions(sigunguDropdown,
            PopulationRegionDatabase.GetSigunguList(sido), preferred);
    }

    private void RefreshDong(string preferred)
    {
        string sido = ReadLocationPref(BlockEditorRestaurantProfile.LocationSidoKey);
        if (string.IsNullOrEmpty(sido))
            sido = Current(sidoDropdown);

        string sigungu = ReadLocationPref(BlockEditorRestaurantProfile.LocationSigunguKey);
        if (string.IsNullOrEmpty(sigungu))
            sigungu = Current(sigunguDropdown);

        SetOptions(dongDropdown,
            PopulationRegionDatabase.GetDongList(sido, sigungu), preferred);
    }

    private void RequestSelectedPopulation(bool forceRefresh = false)
    {
        SaveLocation();

        PopulationRegion region = ResolveRegionForRequest();
        if (region == null) return;

        if (!forceRefresh &&
            (HasValidPopulationCacheFromPrefs() || HasValidPopulationCacheForCurrentSelection()))
        {
            RefreshWizard();
            return;
        }

        PlayerPrefs.DeleteKey(PopulationKey);
        PlayerPrefs.DeleteKey(PopulationRegionNameKey);
        PlayerPrefs.DeleteKey("RestaurantCount");
        PlayerPrefs.DeleteKey(PopulationGuestCalculator.CorePopulationKey);
        PlayerPrefs.SetString(RegionCodeKey, region.regionCode);
        PlayerPrefs.SetString(PopulationStatusKey,
            $"{region.regionName} 인구수 불러오는 중…");
        BlockEditorProjectStorage.ScheduleAutoSave();
        RefreshWizard();
        apiClient.GetPopulation(region.regionCode, SavePopulation,
            message => SavePopulationError(region, message));
    }

    private PopulationRegion ResolveRegionForRequest()
    {
        PopulationRegion region = PopulationRegionDatabase.Find(
            Current(sidoDropdown), Current(sigunguDropdown), Current(dongDropdown));
        if (region != null)
            return region;

        string savedSido = ReadLocationPref(BlockEditorRestaurantProfile.LocationSidoKey);
        string savedSigungu = ReadLocationPref(BlockEditorRestaurantProfile.LocationSigunguKey);
        string savedDong = ReadLocationPref(BlockEditorRestaurantProfile.LocationDetailKey);
        if (string.IsNullOrEmpty(savedSido) ||
            string.IsNullOrEmpty(savedSigungu) ||
            string.IsNullOrEmpty(savedDong))
            return null;

        return PopulationRegionDatabase.Find(savedSido, savedSigungu, savedDong);
    }

    private static bool HasSavedLocationInPrefs()
    {
        return !string.IsNullOrEmpty(
                   ReadLocationPref(BlockEditorRestaurantProfile.LocationSidoKey)) &&
               !string.IsNullOrEmpty(
                   ReadLocationPref(BlockEditorRestaurantProfile.LocationSigunguKey)) &&
               !string.IsNullOrEmpty(
                   ReadLocationPref(BlockEditorRestaurantProfile.LocationDetailKey));
    }

    private static bool HasValidPopulationCacheFromPrefs()
    {
        if (!PlayerPrefs.HasKey(PopulationKey))
            return false;

        if (PlayerPrefs.GetInt(PopulationKey, 0) <= 0)
            return false;

        string savedCode = PlayerPrefs.GetString(RegionCodeKey, string.Empty);
        return !string.IsNullOrWhiteSpace(savedCode);
    }

    private bool HasValidPopulationCacheForCurrentSelection()
    {
        if (!HasValidPopulationCacheFromPrefs())
            return false;

        PopulationRegion region = ResolveRegionForRequest();
        if (region == null)
            return true;

        string savedCode = PlayerPrefs.GetString(RegionCodeKey, string.Empty);
        return string.Equals(savedCode, region.regionCode, System.StringComparison.Ordinal);
    }

    private static void SavePopulation(PopulationData data)
    {
        PlayerPrefs.SetInt(PopulationKey, Mathf.Max(0, data.totalPopulation));
        PlayerPrefs.SetString(PopulationRegionNameKey, data.regionName ?? string.Empty);
        PlayerPrefs.SetString(PopulationUpdatedAtKey, data.updatedAt ?? string.Empty);
        PlayerPrefs.SetInt("RestaurantMalePopulation", Mathf.Max(0, data.malePopulation));
        PlayerPrefs.SetInt("RestaurantFemalePopulation", Mathf.Max(0, data.femalePopulation));
        PlayerPrefs.SetInt(PopulationGuestCalculator.CorePopulationKey,
            PopulationGuestCalculator.SumCoreAgePopulation(data.ageGender));
        PlayerPrefs.SetInt("RestaurantCount", Mathf.Max(0, data.restaurantCount));
        PlayerPrefs.SetString(PopulationStatusKey,
            $"{data.regionName} · 실제 인구 {data.totalPopulation:N0}명");
        BlockEditorProjectStorage.ScheduleAutoSave();

        RefreshWizard();
        Debug.Log($"인구 연동 완료: {data.regionName}, {data.totalPopulation:N0}명");
    }

    private static void SavePopulationError(PopulationRegion region, string message)
    {
        PlayerPrefs.DeleteKey(PopulationKey);
        PlayerPrefs.DeleteKey(PopulationRegionNameKey);
        PlayerPrefs.DeleteKey("RestaurantCount");
        PlayerPrefs.DeleteKey(PopulationGuestCalculator.CorePopulationKey);
        PlayerPrefs.SetString(PopulationStatusKey, "인구를 불러올 수 없습니다.");
        BlockEditorProjectStorage.ScheduleAutoSave();
        RefreshWizard();
        Debug.LogWarning($"인구 연동: regionCode={region.regionCode}, {message}");
    }

    private static void RefreshWizard()
    {
        BlockEditorWizardPanel wizard = FindFirstObjectByType<BlockEditorWizardPanel>();
        if (wizard != null) wizard.RefreshCurrentStep();
    }

    private void SaveLocation(bool scheduleAutoSave = true)
    {
        SaveLocationPref(BlockEditorRestaurantProfile.LocationSidoKey, Current(sidoDropdown));
        SaveLocationPref(BlockEditorRestaurantProfile.LocationSigunguKey, Current(sigunguDropdown));
        SaveLocationPref(BlockEditorRestaurantProfile.LocationDetailKey, Current(dongDropdown));

        if (scheduleAutoSave)
            BlockEditorProjectStorage.ScheduleAutoSave();
    }

    private static void SaveLocationPref(string key, string value)
    {
        if (IsPlaceholderOption(value))
            return;

        PlayerPrefs.SetString(key, value);
    }

    private static string ReadLocationPref(string key)
    {
        if (!PlayerPrefs.HasKey(key))
            return string.Empty;

        string value = PlayerPrefs.GetString(key, string.Empty);
        return IsPlaceholderOption(value) ? string.Empty : value;
    }

    private static void SanitizeLocationPref(string key)
    {
        if (!PlayerPrefs.HasKey(key))
            return;

        if (IsPlaceholderOption(PlayerPrefs.GetString(key, string.Empty)))
            PlayerPrefs.DeleteKey(key);
    }

    private void SetOptions(TMP_Dropdown dropdown, List<string> values, string preferred)
    {
        dropdown.ClearOptions();
        dropdown.AddOptions(values);

        string safePreferred = IsPlaceholderOption(preferred) ? string.Empty : preferred;
        int index = string.IsNullOrEmpty(safePreferred) ? 0 : values.IndexOf(safePreferred);
        dropdown.SetValueWithoutNotify(Mathf.Max(0, index));
        dropdown.RefreshShownValue();
    }

    private static string Current(TMP_Dropdown dropdown)
    {
        if (dropdown == null || dropdown.options.Count == 0)
            return string.Empty;

        string value = dropdown.options[dropdown.value].text;
        return IsPlaceholderOption(value) ? string.Empty : value;
    }

    private static TMP_Dropdown FindDropdown(string objectName)
    {
        foreach (TMP_Dropdown dropdown in FindObjectsByType<TMP_Dropdown>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (dropdown.gameObject.name == objectName) return dropdown;
        return null;
    }
}

using System.Collections;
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
    public const string RestaurantCountEstimatedKey = "RestaurantCountEstimated";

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
    private CustomerApiClient customerClient;
    private static string customerRegionCode;
    private string customerLoadingCode;
    private int customerRequestId;
    private bool listenersBound;
    private bool initialized;
    private bool suppressDropdownEvents;
    private static bool populationFetchInProgress;
    private int populationRequestId;

    public enum CustomerModelStatus { None, Loading, Ready, NotFound, Failed }

    /// <summary>현재 지역의 손님 모델. 아직 받지 못했거나 데이터가 없으면 null입니다.</summary>
    public static CustomerModel CurrentCustomerModel { get; private set; }
    public static CustomerModelStatus CurrentCustomerStatus { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        // RuntimeInitializeOnLoadMethod만으로는 최초 씬 로드 때만 실행되어
        // 돌아가기 -> 불러오기로 씬을 재진입해도 재생성되지 않는다.
        // sceneLoaded에 구독해 씬을 다시 열 때마다 재설치를 시도한다.
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryInstall();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryInstall();
    }

    private static void TryInstall()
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
        {
            StartCoroutine(FallbackIfPendingLoadNotConsumed());
            return;
        }

        RunNormalStartupInternal();
    }

    private IEnumerator FallbackIfPendingLoadNotConsumed()
    {
        const float timeoutSeconds = 3f;
        float elapsed = 0f;
        while (!BlockEditorProjectStorage.WasPendingLoadConsumed() && elapsed < timeoutSeconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        if (!BlockEditorProjectStorage.WasPendingLoadConsumed())
        {
            Debug.LogWarning("인구 연동: PendingLoad가 처리되지 않아 일반 초기화로 대체합니다.");
            RunNormalStartupInternal();
        }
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
            RequestCustomerModel(PlayerPrefs.GetString(RegionCodeKey, string.Empty));
            RefreshWizard();
            return;
        }

        if (HasSavedLocationInPrefs())
            RequestSelectedPopulation(forceRefresh: true);
    }

    public static bool IsPopulationFetchInProgress() => populationFetchInProgress;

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

    public static IEnumerator RefreshFromSavedLocationUntilReady(float timeoutSeconds = 2f)
    {
        BlockEditorPopulationConnector connector =
            FindFirstObjectByType<BlockEditorPopulationConnector>();
        if (connector == null)
            yield break;

        float elapsed = 0f;
        while (elapsed < timeoutSeconds && !connector.EnsureInitialized(out _))
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        connector.RefreshFromSavedLocationInternal(forceRebind: false);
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
            RequestCustomerModel(PlayerPrefs.GetString(RegionCodeKey, string.Empty));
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

        if (customerClient == null)
            customerClient = gameObject.AddComponent<CustomerApiClient>();

        sidoDropdown = FindDropdown("Location_sido_Dropdown");
        sigunguDropdown = FindDropdown("Location_sigungu_Dropdown");
        dongDropdown = FindDropdown("Location_eupmyeondong_Dropdown (2)");

        if (sidoDropdown == null || sigunguDropdown == null || dongDropdown == null)
        {
            error = "시/군/구 드롭다운을 찾지 못했습니다.";
            return false;
        }

        EnsureDropdownLabel(sidoDropdown, "시/도");
        EnsureDropdownLabel(sigunguDropdown, "시/군/구");
        EnsureDropdownLabel(dongDropdown, "읍/면/동");

        if (!PopulationRegionDatabase.TryLoad(out error))
            return false;

        SanitizeLocationPrefs();
        BindDropdownListeners();
        initialized = true;
        return true;
    }

    /// <summary>값을 고르기 전(value = -1)에 보여 줄 라벨을 드롭다운에 붙입니다.</summary>
    private static void EnsureDropdownLabel(TMP_Dropdown dropdown, string label)
    {
        if (dropdown.placeholder != null || dropdown.captionText == null)
            return;

        TMP_Text placeholder = Instantiate(dropdown.captionText,
            dropdown.captionText.transform.parent);
        placeholder.name = "Placeholder";
        placeholder.text = label;
        placeholder.color = WizardTheme.InkSub;
        placeholder.raycastTarget = false;
        dropdown.placeholder = placeholder;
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

        PlayerPrefs.DeleteKey(BlockEditorRestaurantProfile.LocationSigunguKey);
        PlayerPrefs.DeleteKey(BlockEditorRestaurantProfile.LocationDetailKey);
        RefreshSigungu(string.Empty);
        RefreshDong(string.Empty);
        SaveLocation();
        RequestSelectedPopulation(forceRefresh: true);
    }

    private void OnSigunguChanged(int _)
    {
        if (suppressDropdownEvents) return;

        PlayerPrefs.DeleteKey(BlockEditorRestaurantProfile.LocationDetailKey);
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
        // 드롭다운이 이미 값을 갖고 있으면(사용자가 방금 바꾼 경우 등) 그 값이
        // 아직 저장 전인 Prefs보다 항상 최신이므로 우선한다.
        string sido = Current(sidoDropdown);
        if (string.IsNullOrEmpty(sido))
            sido = ReadLocationPref(BlockEditorRestaurantProfile.LocationSidoKey);

        SetOptions(sigunguDropdown,
            PopulationRegionDatabase.GetSigunguList(sido), preferred);
    }

    private void RefreshDong(string preferred)
    {
        // 드롭다운이 이미 값을 갖고 있으면(사용자가 방금 바꾼 경우 등) 그 값이
        // 아직 저장 전인 Prefs보다 항상 최신이므로 우선한다.
        // 그렇지 않으면 시군구를 새로 골라도 저장 전(SaveLocation 호출 전)의
        // 예전 시군구 Prefs 값이 읽혀 읍면동 목록이 엉뚱하거나 비어버렸다.
        string sido = Current(sidoDropdown);
        if (string.IsNullOrEmpty(sido))
            sido = ReadLocationPref(BlockEditorRestaurantProfile.LocationSidoKey);

        // 세종처럼 시/군/구가 없는 시도는 이전 지역의 저장값을 읽지 않고 읍면동을 바로 보여준다.
        string sigungu = Current(sigunguDropdown);
        if (!PopulationRegionDatabase.HasSigungu(sido))
            sigungu = string.Empty;
        else if (string.IsNullOrEmpty(sigungu))
            sigungu = ReadLocationPref(BlockEditorRestaurantProfile.LocationSigunguKey);

        SetOptions(dongDropdown,
            PopulationRegionDatabase.GetDongList(sido, sigungu), preferred);
    }

    private void RequestSelectedPopulation(bool forceRefresh = false)
    {
        SaveLocation();

        PopulationRegion region = ResolveRegionForRequest();
        if (region == null)
        {
            // 읍/면/동까지 고르기 전에는 이전 지역의 인구를 남기지 않고 안내 문구를 보여 준다.
            ClearPopulationValues();
            RefreshWizard();
            return;
        }

        RequestCustomerModel(region.regionCode);

        if (!forceRefresh &&
            (HasValidPopulationCacheFromPrefs() || HasValidPopulationCacheForCurrentSelection()))
        {
            RefreshWizard();
            return;
        }

        populationFetchInProgress = true;
        PlayerPrefs.DeleteKey(PopulationKey);
        PlayerPrefs.DeleteKey(PopulationRegionNameKey);
        PlayerPrefs.DeleteKey("RestaurantCount");
        PlayerPrefs.DeleteKey(RestaurantCountEstimatedKey);
        PlayerPrefs.DeleteKey(PopulationGuestCalculator.CorePopulationKey);
        PlayerPrefs.DeleteKey(PopulationGuestCalculator.CoreExtraAgesKey);
        PlayerPrefs.SetString(RegionCodeKey, region.regionCode);
        PlayerPrefs.SetString(PopulationStatusKey,
            $"{region.regionName} 인구수 불러오는 중…");
        BlockEditorProjectStorage.ScheduleAutoSave();
        RefreshWizard();
        int requestId = ++populationRequestId;
        apiClient.GetPopulation(region.regionCode,
            data => OnDongPopulationLoaded(requestId, data),
            message => SavePopulationError(requestId, region, message));
    }

    private void ClearPopulationValues()
    {
        populationRequestId++;
        populationFetchInProgress = false;
        PlayerPrefs.DeleteKey(RegionCodeKey);
        PlayerPrefs.DeleteKey(PopulationKey);
        PlayerPrefs.DeleteKey(PopulationRegionNameKey);
        PlayerPrefs.DeleteKey(PopulationUpdatedAtKey);
        PlayerPrefs.DeleteKey(PopulationStatusKey);
        PlayerPrefs.DeleteKey("RestaurantCount");
        PlayerPrefs.DeleteKey(RestaurantCountEstimatedKey);
        PlayerPrefs.DeleteKey("RestaurantMalePopulation");
        PlayerPrefs.DeleteKey("RestaurantFemalePopulation");
        PlayerPrefs.DeleteKey(PopulationGuestCalculator.CorePopulationKey);
        PlayerPrefs.DeleteKey(PopulationGuestCalculator.CoreExtraAgesKey);
        BlockEditorProjectStorage.ScheduleAutoSave();
        ClearCustomerModel();
    }

    /// <summary>지역의 손님 모델을 받아 둡니다. 실패해도 인구 조회와 위저드에는 영향이 없습니다.</summary>
    private void RequestCustomerModel(string regionCode)
    {
        if (customerClient == null || string.IsNullOrWhiteSpace(regionCode))
            return;
        if (regionCode == customerRegionCode || regionCode == customerLoadingCode)
            return;

        ClearCustomerModel();
        customerLoadingCode = regionCode;
        CurrentCustomerStatus = CustomerModelStatus.Loading;
        RefreshWizard();
        int requestId = customerRequestId;
        customerClient.Get(regionCode,
            model =>
            {
                if (!IsCurrentCustomerRequest(requestId))
                    return;
                CurrentCustomerModel = model;
                LogCustomerModel(model);
                FinishCustomerRequest(regionCode, CustomerModelStatus.Ready);
            },
            () =>
            {
                if (!IsCurrentCustomerRequest(requestId))
                    return;
                Debug.Log($"[손님 모델] 이 지역은 데이터가 없습니다. regionCode={regionCode}");
                FinishCustomerRequest(regionCode, CustomerModelStatus.NotFound);
            },
            message =>
            {
                if (!IsCurrentCustomerRequest(requestId))
                    return;
                Debug.LogWarning($"[손님 모델] regionCode={regionCode}, {message}");
                // 연결 실패는 다음에 다시 시도할 수 있게 지역 코드를 기억하지 않는다.
                FinishCustomerRequest(null, CustomerModelStatus.Failed);
            });
    }

    private bool IsCurrentCustomerRequest(int requestId)
    {
        return this != null && requestId == customerRequestId;
    }

    private void FinishCustomerRequest(string regionCode, CustomerModelStatus status)
    {
        customerLoadingCode = null;
        customerRegionCode = regionCode;
        CurrentCustomerStatus = status;
        RefreshWizard();
    }

    private void ClearCustomerModel()
    {
        customerRequestId++;
        customerLoadingCode = null;
        customerRegionCode = null;
        CurrentCustomerModel = null;
        CurrentCustomerStatus = CustomerModelStatus.None;
    }

    private static void LogCustomerModel(CustomerModel model)
    {
        const string day = "화";
        const string time = "12~14";
        CustomerCalc.Result baekban = CustomerCalc.Query(model, CustomerCalc.BaekbanCode, day, time);
        CustomerCalc.Result korean = CustomerCalc.Query(model, CustomerCalc.KoreanFoodCode, day, time);
        string baekbanText = baekban.available ? $"{baekban.teams:0.00}팀" : "값 없음";
        string koreanText = korean.available ? $"{korean.teams:0.00}팀" : "값 없음";
        string estimated = model.estimated ? " (추정)" : string.Empty;
        Debug.Log($"[손님 모델] {model.regionName}{estimated} · {day} {time} · " +
                  $"백반/한정식 {baekbanText} · 한식(평균) {koreanText}");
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
        if (string.IsNullOrEmpty(savedSido) || string.IsNullOrEmpty(savedDong))
            return null;

        bool hasSigungu = PopulationRegionDatabase.HasSigungu(savedSido);
        if (hasSigungu && string.IsNullOrEmpty(savedSigungu))
            return null;

        return PopulationRegionDatabase.Find(savedSido,
            hasSigungu ? savedSigungu : string.Empty, savedDong);
    }

    private static bool HasSavedLocationInPrefs()
    {
        string sido = ReadLocationPref(BlockEditorRestaurantProfile.LocationSidoKey);
        return !string.IsNullOrEmpty(sido) &&
               (!PopulationRegionDatabase.HasSigungu(sido) ||
                !string.IsNullOrEmpty(
                    ReadLocationPref(BlockEditorRestaurantProfile.LocationSigunguKey))) &&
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

    private void OnDongPopulationLoaded(int requestId, PopulationData data)
    {
        if (requestId != populationRequestId || this == null || apiClient == null)
            return;

        SaveDongPopulationFields(data);
        apiClient.GetNationalPopulation(
            national => FinishCorePopulation(requestId, data, national),
            _ => FinishCorePopulation(requestId, data, null));
    }

    private static void SaveDongPopulationFields(PopulationData data)
    {
        PlayerPrefs.SetInt(PopulationKey, Mathf.Max(0, data.totalPopulation));
        PlayerPrefs.SetString(PopulationRegionNameKey, data.regionName ?? string.Empty);
        PlayerPrefs.SetString(PopulationUpdatedAtKey, data.updatedAt ?? string.Empty);
        PlayerPrefs.SetInt("RestaurantMalePopulation", Mathf.Max(0, data.malePopulation));
        PlayerPrefs.SetInt("RestaurantFemalePopulation", Mathf.Max(0, data.femalePopulation));
        PlayerPrefs.SetInt("RestaurantCount", Mathf.Max(0, data.restaurantCount));
        PlayerPrefs.SetInt(RestaurantCountEstimatedKey, data.restaurantCountEstimated ? 1 : 0);
        PlayerPrefs.SetString(PopulationStatusKey,
            $"{data.regionName} · 실제 인구 {data.totalPopulation:N0}명");
    }

    private void FinishCorePopulation(int requestId, PopulationData dong,
        PopulationData national)
    {
        if (requestId != populationRequestId)
            return;

        PopulationGuestCalculator.CoreAgeSelection selection =
            PopulationGuestCalculator.ResolveCoreAgeSelection(
                dong.ageGender, national?.ageGender);
        PlayerPrefs.SetInt(PopulationGuestCalculator.CorePopulationKey, selection.Population);
        PlayerPrefs.SetString(PopulationGuestCalculator.CoreExtraAgesKey, selection.ExtraLabels);
        populationFetchInProgress = false;
        BlockEditorProjectStorage.ScheduleAutoSave();
        RefreshWizard();
        Debug.Log($"인구 연동 완료: {dong.regionName}, {dong.totalPopulation:N0}명, " +
                  $"핵심 {selection.DisplayLabel} {selection.Population:N0}명");
    }

    private void SavePopulationError(int requestId, PopulationRegion region, string message)
    {
        if (requestId != populationRequestId)
            return;

        populationFetchInProgress = false;
        PlayerPrefs.DeleteKey(PopulationKey);
        PlayerPrefs.DeleteKey(PopulationRegionNameKey);
        PlayerPrefs.DeleteKey("RestaurantCount");
        PlayerPrefs.DeleteKey(RestaurantCountEstimatedKey);
        PlayerPrefs.DeleteKey(PopulationGuestCalculator.CorePopulationKey);
        PlayerPrefs.DeleteKey(PopulationGuestCalculator.CoreExtraAgesKey);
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
        string sido = Current(sidoDropdown);
        SaveLocationPref(BlockEditorRestaurantProfile.LocationSidoKey, sido);
        if (!string.IsNullOrEmpty(sido) && !PopulationRegionDatabase.HasSigungu(sido))
            PlayerPrefs.DeleteKey(BlockEditorRestaurantProfile.LocationSigunguKey);
        else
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

        // 저장값이 없으면 -1로 두어 첫 항목 대신 라벨(시/도 등)을 보여 준다.
        string safePreferred = IsPlaceholderOption(preferred) ? string.Empty : preferred;
        dropdown.SetValueWithoutNotify(string.IsNullOrEmpty(safePreferred)
            ? -1
            : values.IndexOf(safePreferred));
        dropdown.RefreshShownValue();
    }

    private static string Current(TMP_Dropdown dropdown)
    {
        if (dropdown == null || dropdown.options.Count == 0 || dropdown.value < 0)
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

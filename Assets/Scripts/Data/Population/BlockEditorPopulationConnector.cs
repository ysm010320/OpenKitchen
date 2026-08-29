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

    private TMP_Dropdown sidoDropdown;
    private TMP_Dropdown sigunguDropdown;
    private TMP_Dropdown dongDropdown;
    private PopulationApiClient apiClient;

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
        apiClient = gameObject.AddComponent<PopulationApiClient>();
        sidoDropdown = FindDropdown("Location_sido_Dropdown");
        sigunguDropdown = FindDropdown("Location_sigungu_Dropdown");
        dongDropdown = FindDropdown("Location_eupmyeondong_Dropdown (2)");

        if (sidoDropdown == null || sigunguDropdown == null || dongDropdown == null)
        {
            Debug.LogWarning("인구 연동: 시/군/구 드롭다운을 찾지 못했습니다.");
            return;
        }

        if (!PopulationRegionDatabase.TryLoad(out string error))
        {
            Debug.LogWarning($"인구 연동: {error}");
            return;
        }

        string savedSido = PlayerPrefs.GetString(BlockEditorRestaurantProfile.LocationSidoKey, string.Empty);
        SetOptions(sidoDropdown, PopulationRegionDatabase.GetSidoList(), savedSido);
        RefreshSigungu(PlayerPrefs.GetString(BlockEditorRestaurantProfile.LocationSigunguKey, string.Empty));
        RefreshDong(PlayerPrefs.GetString(BlockEditorRestaurantProfile.LocationDetailKey, string.Empty));

        sidoDropdown.onValueChanged.AddListener(OnSidoChanged);
        sigunguDropdown.onValueChanged.AddListener(OnSigunguChanged);
        dongDropdown.onValueChanged.AddListener(_ => RequestSelectedPopulation());
        RequestSelectedPopulation();
    }

    private void OnSidoChanged(int _)
    {
        RefreshSigungu(string.Empty);
        RefreshDong(string.Empty);
        SaveLocation();
        RequestSelectedPopulation();
    }

    private void OnSigunguChanged(int _)
    {
        RefreshDong(string.Empty);
        SaveLocation();
        RequestSelectedPopulation();
    }

    private void RefreshSigungu(string preferred)
    {
        SetOptions(sigunguDropdown,
            PopulationRegionDatabase.GetSigunguList(Current(sidoDropdown)), preferred);
    }

    private void RefreshDong(string preferred)
    {
        SetOptions(dongDropdown,
            PopulationRegionDatabase.GetDongList(Current(sidoDropdown), Current(sigunguDropdown)), preferred);
    }

    private void RequestSelectedPopulation()
    {
        SaveLocation();
        PopulationRegion region = PopulationRegionDatabase.Find(
            Current(sidoDropdown), Current(sigunguDropdown), Current(dongDropdown));
        if (region == null) return;

        PlayerPrefs.DeleteKey(PopulationKey);
        PlayerPrefs.DeleteKey(PopulationRegionNameKey);
        PlayerPrefs.DeleteKey("RestaurantCount");
        PlayerPrefs.DeleteKey(PopulationGuestCalculator.CorePopulationKey);
        PlayerPrefs.SetString(RegionCodeKey, region.regionCode);
        PlayerPrefs.SetString(PopulationStatusKey,
            $"{region.regionName} 인구수 불러오는 중…");
        PlayerPrefs.Save();
        RefreshWizard();
        apiClient.GetPopulation(region.regionCode, SavePopulation,
            message => SavePopulationError(region, message));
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
        PlayerPrefs.Save();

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
        PlayerPrefs.Save();
        RefreshWizard();
        Debug.LogWarning($"인구 연동: regionCode={region.regionCode}, {message}");
    }

    private static void RefreshWizard()
    {
        BlockEditorWizardPanel wizard = FindFirstObjectByType<BlockEditorWizardPanel>();
        if (wizard != null) wizard.RefreshCurrentStep();
    }

    private void SaveLocation()
    {
        PlayerPrefs.SetString(BlockEditorRestaurantProfile.LocationSidoKey, Current(sidoDropdown));
        PlayerPrefs.SetString(BlockEditorRestaurantProfile.LocationSigunguKey, Current(sigunguDropdown));
        PlayerPrefs.SetString(BlockEditorRestaurantProfile.LocationDetailKey, Current(dongDropdown));
        PlayerPrefs.Save();
    }

    private static void SetOptions(TMP_Dropdown dropdown, List<string> values, string preferred)
    {
        dropdown.ClearOptions();
        dropdown.AddOptions(values);
        int index = string.IsNullOrEmpty(preferred) ? 0 : values.IndexOf(preferred);
        dropdown.SetValueWithoutNotify(Mathf.Max(0, index));
        dropdown.RefreshShownValue();
    }

    private static string Current(TMP_Dropdown dropdown) => dropdown != null &&
        dropdown.options.Count > 0 ? dropdown.options[dropdown.value].text : string.Empty;

    private static TMP_Dropdown FindDropdown(string objectName)
    {
        foreach (TMP_Dropdown dropdown in FindObjectsByType<TMP_Dropdown>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (dropdown.gameObject.name == objectName) return dropdown;
        return null;
    }
}

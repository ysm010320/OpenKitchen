using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

public static class IngredientDatabase
{
    private static List<IngredientCatalogItem> items;

    public static bool TryLoad(out string error)
    {
        if (items != null)
        {
            error = null;
            return true;
        }

        TextAsset asset = Resources.Load<TextAsset>("Ingredients/ingredientCatalog");
        if (asset == null)
        {
            error = "Resources/Ingredients/ingredientCatalog.json 파일을 찾을 수 없습니다.";
            return false;
        }

        try
        {
            IngredientCatalogCollection collection = JsonUtility.FromJson<IngredientCatalogCollection>(
                $"{{\"items\":{asset.text}}}");
            items = collection?.items?
                .Where(item => item != null &&
                               !string.IsNullOrWhiteSpace(item.source) &&
                               !string.IsNullOrWhiteSpace(item.itemCd) &&
                               !string.IsNullOrWhiteSpace(item.itemName))
                .ToList() ?? new List<IngredientCatalogItem>();
            AssignDisplayNames();
        }
        catch (Exception exception)
        {
            error = $"재료 목록 파일 형식 오류: {exception.Message}";
            return false;
        }

        error = items.Count == 0 ? "재료 목록이 비어 있습니다." : null;
        return items.Count > 0;
    }

    public static List<string> GetDisplayNames()
    {
        if (items == null)
            return new List<string>();

        return items
            .Select(item => item.displayName)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct()
            .OrderBy(value => value, StringComparer.Create(new CultureInfo("ko-KR"), false))
            .ToList();
    }

    public static IngredientCatalogItem FindByDisplayName(string displayName) => items?
        .FirstOrDefault(item => item.displayName == displayName);

    public const float DefaultFoodCostRatio = 0.30f;

    private static readonly Dictionary<string, float> RecommendedRatios = BuildRecommendedRatios();

    public static float RecommendedFoodCostRatio(string source, string itemCd)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(itemCd))
            return DefaultFoodCostRatio;

        string key = source.Trim() + "/" + itemCd.Trim();
        return RecommendedRatios.TryGetValue(key, out float ratio) ? ratio : DefaultFoodCostRatio;
    }

    public static string RecommendedFoodCostReason(string source, string itemCd)
    {
        int percent = Mathf.RoundToInt(RecommendedFoodCostRatio(source, itemCd) * 100f);
        switch (percent)
        {
            case 42: return "소고기 구이는 보통 원가율이 42% 정도예요.";
            case 40: return "단가 높은 해산물은 보통 원가율이 40% 정도예요.";
            case 36: return "국거리 소고기는 보통 원가율이 36% 정도예요.";
            case 35: return "돼지고기나 생선 메뉴는 보통 원가율이 35% 정도예요.";
            case 34: return "수입 삼겹살은 국내보다 단가가 낮아, 원가율을 34% 정도로 봐요.";
            case 32: return "닭이나 오리 메뉴는 보통 원가율이 32% 정도예요.";
            case 28: return "밥이나 과일, 계란·우유는 보통 원가율이 28% 정도예요.";
            default: return "채소나 양념이 중심이면 보통 원가율이 30% 정도예요.";
        }
    }

    private static Dictionary<string, float> BuildRecommendedRatios()
    {
        Dictionary<string, float> map = new Dictionary<string, float>(StringComparer.Ordinal);
        AddRatio(map, 0.28f,
            "KAMIS/111", "KAMIS/112", "KAMIS/113", "KAMIS/114", "KAMIS/121",
            "KAMIS/144", "KAMIS/151", "KAMIS/152", "KAMIS/161", "KAMIS/162",
            "KAMIS/163", "KAMIS/164", "KAMIS/221", "KAMIS/222", "KAMIS/257",
            "KAMIS/411", "KAMIS/412", "KAMIS/413", "KAMIS/414", "KAMIS/415",
            "KAMIS/418", "KAMIS/420", "KAMIS/421", "KAMIS/424", "KAMIS/425",
            "KAMIS/428", "KAMIS/429", "KAMIS/430", "POULTRY/egg", "LIVESTOCK/01");
        AddRatio(map, 0.32f,
            "KAMIS/318", "KAMIS/319",
            "POULTRY/chickenDomae", "POULTRY/nativechichen", "POULTRY/duck");
        AddRatio(map, 0.34f, "LIVESTOCK_IMPORT/27");
        AddRatio(map, 0.35f,
            "KAMIS/611", "KAMIS/612", "KAMIS/613", "KAMIS/614", "KAMIS/615",
            "KAMIS/616", "KAMIS/619", "KAMIS/640", "KAMIS/649", "KAMIS/662",
            "LIVESTOCK/25", "LIVESTOCK/27", "LIVESTOCK/28", "LIVESTOCK/68");
        AddRatio(map, 0.36f, "LIVESTOCK/36", "LIVESTOCK/40");
        AddRatio(map, 0.40f,
            "KAMIS/653", "KAMIS/654", "KAMIS/656", "KAMIS/658", "KAMIS/661");
        AddRatio(map, 0.42f,
            "LIVESTOCK/21", "LIVESTOCK/22", "LIVESTOCK/50",
            "LIVESTOCK_IMPORT/31", "LIVESTOCK_IMPORT/37");
        return map;
    }

    private static void AddRatio(Dictionary<string, float> map, float ratio, params string[] keys)
    {
        for (int i = 0; i < keys.Length; i++)
            map[keys[i]] = ratio;
    }

    private static void AssignDisplayNames()
    {
        Dictionary<string, int> nameCounts = items
            .GroupBy(item => item.itemName)
            .ToDictionary(group => group.Key, group => group.Count());

        for (int i = 0; i < items.Count; i++)
        {
            IngredientCatalogItem item = items[i];
            if (!string.IsNullOrWhiteSpace(item.displayName))
                continue;

            if (nameCounts[item.itemName] <= 1)
            {
                item.displayName = item.itemName;
                continue;
            }

            if (item.source == "LIVESTOCK")
                item.displayName = item.itemName + " (국내)";
            else if (item.source == "LIVESTOCK_IMPORT")
                item.displayName = item.itemName + " (수입)";
            else
                item.displayName = $"{item.itemName} ({item.itemCd})";
        }
    }
}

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

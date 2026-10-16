using System;
using System.Linq;

public static class IngredientPricePicker
{
    public static bool TryPickNationwide(IngredientResponse data, out IngredientPriceRow row)
    {
        row = null;
        if (data?.prices == null || data.prices.Length == 0)
            return false;

        IngredientPriceRow[] nationwide = data.prices
            .Where(item => item != null && item.region == "전국")
            .ToArray();
        if (nationwide.Length == 0)
            return false;

        row = nationwide.FirstOrDefault(item =>
                  !string.IsNullOrEmpty(item.subType) &&
                  item.subType.Contains("상품") &&
                  item.subType.Contains("도매"))
              ?? nationwide.FirstOrDefault(item =>
                  !string.IsNullOrEmpty(item.subType) &&
                  item.subType.Contains("도매"))
              ?? nationwide[0];
        return row != null;
    }

    public static float IngredientCost(IngredientPriceRow row, float amount, string source, string itemCd)
    {
        if (row == null || amount <= 0f)
            return 0f;

        if (IsPerPiece(row, source, itemCd))
            return row.price * amount;

        return row.price * (amount / 100f);
    }

    public static bool IsPerPiece(IngredientPriceRow row, string source, string itemCd)
    {
        if (row != null && !string.IsNullOrEmpty(row.unit) && row.unit.Contains("개"))
            return true;
        return source == "POULTRY" && itemCd == "egg";
    }
}

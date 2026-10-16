using System.Globalization;

public static class MenuPriceRecommender
{
    public const float TargetFoodCostRatio = 0.30f;

    public static float CostFloor(float menuCost, float foodCostRatio = TargetFoodCostRatio)
    {
        if (menuCost <= 0f)
            return 0f;
        float ratio = foodCostRatio > 0f ? foodCostRatio : TargetFoodCostRatio;
        return menuCost / ratio;
    }

    public static bool ShouldRecommendUp(int salePrice, float menuCost, float foodCostRatio = TargetFoodCostRatio)
    {
        if (menuCost <= 0f)
            return false;
        return salePrice < CostFloor(menuCost, foodCostRatio);
    }

    public static bool TryParseAmount(string text, out float amount)
    {
        amount = 0f;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string normalized = text.Trim().Replace(',', '.');
        if (!float.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out amount))
            return false;
        if (amount < 0f || float.IsNaN(amount) || float.IsInfinity(amount))
            return false;
        return true;
    }

    public static string FormatAmount(float amount)
    {
        return amount.ToString("0.##", CultureInfo.InvariantCulture);
    }
}

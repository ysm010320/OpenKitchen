using UnityEngine;

public enum RestaurantDensityLevel { Low, Normal, High, VeryHigh }

public readonly struct PopulationGuestCalculation
{
    public readonly int CorePopulation;
    public readonly float Density;
    public readonly RestaurantDensityLevel DensityLevel;
    public readonly float MarketCorrection;
    public readonly int GuestCount;

    public PopulationGuestCalculation(int corePopulation, float density,
        RestaurantDensityLevel densityLevel, float marketCorrection, int guestCount)
    {
        CorePopulation = corePopulation;
        Density = density;
        DensityLevel = densityLevel;
        MarketCorrection = marketCorrection;
        GuestCount = guestCount;
    }

    public string DensityLabel => DensityLevel switch
    {
        RestaurantDensityLevel.Low => "적음",
        RestaurantDensityLevel.Normal => "보통",
        RestaurantDensityLevel.High => "많음",
        _ => "매우 많음"
    };
}

public static class PopulationGuestCalculator
{
    public const int DefaultMinimumGuests = 5;
    public const int DefaultMaximumGuests = 80;

    public static PopulationGuestCalculation Calculate(int totalPopulation,
        int restaurantCount, float corePopulationPercent,
        int minimumGuests = DefaultMinimumGuests,
        int maximumGuests = DefaultMaximumGuests)
    {
        totalPopulation = Mathf.Max(0, totalPopulation);
        restaurantCount = Mathf.Max(0, restaurantCount);
        int corePopulation = Mathf.RoundToInt(totalPopulation *
            Mathf.Clamp(corePopulationPercent, 0f, 100f) / 100f);
        float density = totalPopulation > 0
            ? restaurantCount / (float)totalPopulation * 1000f
            : 0f;

        RestaurantDensityLevel level;
        float correction;
        if (density < 100f) { level = RestaurantDensityLevel.Low; correction = 1.10f; }
        else if (density < 200f) { level = RestaurantDensityLevel.Normal; correction = 1.00f; }
        else if (density < 350f) { level = RestaurantDensityLevel.High; correction = 0.90f; }
        else { level = RestaurantDensityLevel.VeryHigh; correction = 0.80f; }

        int guestCount = totalPopulation <= 0 || corePopulation <= 0
            ? 0
            : Mathf.Clamp(Mathf.RoundToInt(corePopulation / 1000f * correction),
                Mathf.Max(0, minimumGuests), Mathf.Max(minimumGuests, maximumGuests));
        return new PopulationGuestCalculation(corePopulation, density, level,
            correction, guestCount);
    }
}

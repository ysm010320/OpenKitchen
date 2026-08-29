using System.Collections.Generic;
using UnityEngine;

public readonly struct PopulationGuestCalculation
{
    public readonly int CorePopulation;
    public readonly int BaseGuestCount;
    public readonly int GuestCount;

    public PopulationGuestCalculation(int corePopulation, int baseGuestCount, int guestCount)
    {
        CorePopulation = corePopulation;
        BaseGuestCount = baseGuestCount;
        GuestCount = guestCount;
    }
}

/// <summary>
/// 기본 손님수에 곱해 최종 손님수를 만드는 보정치.
/// 미적용은 빈 배열(×1). 이후 남여 등 필드를 여기에 추가한다.
/// </summary>
public readonly struct PopulationGuestCorrections
{
    public const string DiningOutFlag = "DiningOut";

    /// <summary>실제 외식률 데이터 연동 전 자리표시용 배율(영향 없음).</summary>
    public const float DiningOutPlaceholderMultiplier = 1f;

    public readonly float[] Multipliers;

    public static PopulationGuestCorrections None =>
        new PopulationGuestCorrections(System.Array.Empty<float>());

    public PopulationGuestCorrections(params float[] multipliers)
    {
        Multipliers = multipliers ?? System.Array.Empty<float>();
    }

    public static PopulationGuestCorrections FromFlags(IEnumerable<string> flags)
    {
        if (flags == null) return None;

        List<float> multipliers = new List<float>();
        foreach (string flag in flags)
        {
            if (string.IsNullOrWhiteSpace(flag)) continue;
            if (flag == DiningOutFlag)
                multipliers.Add(DiningOutPlaceholderMultiplier);
            // 이후 보정 플래그 추가
        }

        return multipliers.Count == 0
            ? None
            : new PopulationGuestCorrections(multipliers.ToArray());
    }
}

public static class PopulationGuestCalculator
{
    public const int MinimumGuests = 5;
    public const int MaxGuestsLowerBound = 5;
    public const int MaxGuestsUpperBound = 1000;
    public const int DefaultMaximumGuests = 80;

    public const string SourceModeBase = "Base";
    public const string SourceModeManual = "Manual";

    public static PopulationGuestCalculation Calculate(int totalPopulation,
        int restaurantCount, float corePopulationPercent,
        int maximumGuests,
        PopulationGuestCorrections corrections = default)
    {
        totalPopulation = Mathf.Max(0, totalPopulation);
        restaurantCount = Mathf.Max(0, restaurantCount);
        maximumGuests = Mathf.Clamp(maximumGuests, MaxGuestsLowerBound, MaxGuestsUpperBound);

        int corePopulation = Mathf.RoundToInt(totalPopulation *
            Mathf.Clamp(corePopulationPercent, 0f, 100f) / 100f);

        // 기본 손님수 = 핵심 고객층 ÷ 가맹점 수 (가맹점 0이면 0)
        int baseGuestCount = corePopulation <= 0 || restaurantCount <= 0
            ? 0
            : Mathf.RoundToInt((float)corePopulation / restaurantCount);

        float adjustedGuestCount = baseGuestCount;
        float[] multipliers = corrections.Multipliers;
        if (multipliers != null)
        {
            for (int i = 0; i < multipliers.Length; i++)
                adjustedGuestCount *= multipliers[i];
        }

        int guestCount = corePopulation <= 0 || restaurantCount <= 0
            ? 0
            : Mathf.Clamp(Mathf.RoundToInt(adjustedGuestCount), MinimumGuests, maximumGuests);

        return new PopulationGuestCalculation(corePopulation, baseGuestCount, guestCount);
    }
}

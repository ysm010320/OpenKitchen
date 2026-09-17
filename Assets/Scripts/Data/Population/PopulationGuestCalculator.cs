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
/// 미적용은 빈 배열(×1).
/// </summary>
public readonly struct PopulationGuestCorrections
{
    public const string DiningOutFlag = "DiningOut";
    public const string TimeAllFlag = "TimeAll";
    public const string TimeMorningFlag = "TimeMorning";
    public const string TimeLunchFlag = "TimeLunch";
    public const string TimeEveningFlag = "TimeEvening";
    public const string TimeLateNightFlag = "TimeLateNight";
    public const string DayWeekdayFlag = "DayWeekday";
    public const string DayWeekendFlag = "DayWeekend";
    public const string WeatherClearFlag = "WeatherClear";
    public const string WeatherRainFlag = "WeatherRain";
    public const string WeatherHeavyRainFlag = "WeatherHeavyRain";
    public const string WeatherHeatwaveFlag = "WeatherHeatwave";
    public const string WeatherHeavySnowFlag = "WeatherHeavySnow";

    /// <summary>실제 외식률 데이터 연동 전 자리표시용 배율(영향 없음).</summary>
    public const float DiningOutPlaceholderMultiplier = 1f;

    public const float TimeAllMultiplier = 1.00f;
    public const float TimeMorningMultiplier = 0.70f;
    public const float TimeLunchMultiplier = 1.20f;
    public const float TimeEveningMultiplier = 1.30f;
    public const float TimeLateNightMultiplier = 0.50f;
    public const float DayWeekdayMultiplier = 1.00f;
    public const float DayWeekendMultiplier = 1.20f;
    public const float WeatherClearMultiplier = 1.00f;
    public const float WeatherRainMultiplier = 0.85f;
    public const float WeatherHeavyRainMultiplier = 0.70f;
    public const float WeatherHeatwaveMultiplier = 0.70f;
    public const float WeatherHeavySnowMultiplier = 0.70f;

    /// <summary>개별 시간대 적용 시 하루를 나누는 슬롯 수.</summary>
    public const int TimeSlotCount = 4;

    public static readonly string[] TimeSlotFlags =
    {
        TimeAllFlag,
        TimeMorningFlag,
        TimeLunchFlag,
        TimeEveningFlag,
        TimeLateNightFlag
    };

    /// <summary>종일을 제외한 개별 시간대(복수 선택 가능).</summary>
    public static readonly string[] TimePartialFlags =
    {
        TimeMorningFlag,
        TimeLunchFlag,
        TimeEveningFlag,
        TimeLateNightFlag
    };

    public static readonly string[] DayOfWeekFlags =
    {
        DayWeekdayFlag,
        DayWeekendFlag
    };

    /// <summary>상호 배타 날씨(맑음/비/폭우/폭설).</summary>
    public static readonly string[] WeatherBaseFlags =
    {
        WeatherClearFlag,
        WeatherRainFlag,
        WeatherHeavyRainFlag,
        WeatherHeavySnowFlag
    };

    public readonly float[] Multipliers;

    public static PopulationGuestCorrections None =>
        new PopulationGuestCorrections(System.Array.Empty<float>());

    public PopulationGuestCorrections(params float[] multipliers)
    {
        Multipliers = multipliers ?? System.Array.Empty<float>();
    }

    public static bool TryGetTimeSlotMultiplier(string flag, out float multiplier)
    {
        if (flag == TimeAllFlag) { multiplier = TimeAllMultiplier; return true; }
        if (flag == TimeMorningFlag) { multiplier = TimeMorningMultiplier; return true; }
        if (flag == TimeLunchFlag) { multiplier = TimeLunchMultiplier; return true; }
        if (flag == TimeEveningFlag) { multiplier = TimeEveningMultiplier; return true; }
        if (flag == TimeLateNightFlag) { multiplier = TimeLateNightMultiplier; return true; }
        multiplier = 0f;
        return false;
    }

    public static float GetTimeSlotMultiplier(string flag) =>
        TryGetTimeSlotMultiplier(flag, out float multiplier) ? multiplier : 0f;

    public static string GetTimeSlotLabel(string flag)
    {
        if (flag == TimeAllFlag) return "종일";
        if (flag == TimeMorningFlag) return "아침";
        if (flag == TimeLunchFlag) return "점심";
        if (flag == TimeEveningFlag) return "저녁";
        if (flag == TimeLateNightFlag) return "심야";
        return string.Empty;
    }

    public static bool TryGetDayOfWeekMultiplier(string flag, out float multiplier)
    {
        if (flag == DayWeekdayFlag) { multiplier = DayWeekdayMultiplier; return true; }
        if (flag == DayWeekendFlag) { multiplier = DayWeekendMultiplier; return true; }
        multiplier = 0f;
        return false;
    }

    public static float GetDayOfWeekMultiplier(string flag) =>
        TryGetDayOfWeekMultiplier(flag, out float multiplier) ? multiplier : 0f;

    public static string GetDayOfWeekLabel(string flag)
    {
        if (flag == DayWeekdayFlag) return "평일";
        if (flag == DayWeekendFlag) return "주말";
        return string.Empty;
    }

    public static bool TryGetWeatherMultiplier(string flag, out float multiplier)
    {
        if (flag == WeatherClearFlag) { multiplier = WeatherClearMultiplier; return true; }
        if (flag == WeatherRainFlag) { multiplier = WeatherRainMultiplier; return true; }
        if (flag == WeatherHeavyRainFlag) { multiplier = WeatherHeavyRainMultiplier; return true; }
        if (flag == WeatherHeatwaveFlag) { multiplier = WeatherHeatwaveMultiplier; return true; }
        if (flag == WeatherHeavySnowFlag) { multiplier = WeatherHeavySnowMultiplier; return true; }
        multiplier = 0f;
        return false;
    }

    public static float GetWeatherMultiplier(string flag) =>
        TryGetWeatherMultiplier(flag, out float multiplier) ? multiplier : 0f;

    public static string GetWeatherLabel(string flag)
    {
        if (flag == WeatherClearFlag) return "맑음";
        if (flag == WeatherRainFlag) return "비";
        if (flag == WeatherHeavyRainFlag) return "폭우";
        if (flag == WeatherHeatwaveFlag) return "폭염";
        if (flag == WeatherHeavySnowFlag) return "폭설";
        return string.Empty;
    }

    public static PopulationGuestCorrections FromFlags(IEnumerable<string> flags)
    {
        if (flags == null) return None;

        HashSet<string> flagSet = new HashSet<string>();
        foreach (string flag in flags)
        {
            if (!string.IsNullOrWhiteSpace(flag))
                flagSet.Add(flag.Trim());
        }

        List<float> multipliers = new List<float>();

        if (flagSet.Contains(TimeAllFlag))
        {
            multipliers.Add(TimeAllMultiplier);
        }
        else
        {
            float partialShare = 0f;
            for (int i = 0; i < TimePartialFlags.Length; i++)
            {
                string flag = TimePartialFlags[i];
                if (!flagSet.Contains(flag)) continue;
                if (TryGetTimeSlotMultiplier(flag, out float timeMultiplier))
                    partialShare += timeMultiplier / TimeSlotCount;
            }

            if (partialShare > 0f)
                multipliers.Add(partialShare);
        }

        if (flagSet.Contains(DiningOutFlag))
            multipliers.Add(DiningOutPlaceholderMultiplier);

        for (int i = 0; i < DayOfWeekFlags.Length; i++)
        {
            string flag = DayOfWeekFlags[i];
            if (!flagSet.Contains(flag)) continue;
            if (TryGetDayOfWeekMultiplier(flag, out float dayMultiplier))
                multipliers.Add(dayMultiplier);
        }

        for (int i = 0; i < WeatherBaseFlags.Length; i++)
        {
            string flag = WeatherBaseFlags[i];
            if (!flagSet.Contains(flag)) continue;
            if (TryGetWeatherMultiplier(flag, out float weatherMultiplier))
                multipliers.Add(weatherMultiplier);
        }

        if (flagSet.Contains(WeatherHeatwaveFlag) &&
            TryGetWeatherMultiplier(WeatherHeatwaveFlag, out float heatMultiplier))
            multipliers.Add(heatMultiplier);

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
    public const string SourceModeCore = "Core";
    public const string SourceModeManual = "Manual";

    public const string CorePopulationKey = "RestaurantCorePopulation";

    /// <summary>API ageGender 기준 20~50대(남+여) 합.</summary>
    public static int SumCoreAgePopulation(AgeGenderData ageGender)
    {
        if (ageGender == null) return 0;
        return Mathf.Max(0,
            ageGender.male20s + ageGender.male30s + ageGender.male40s + ageGender.male50s +
            ageGender.female20s + ageGender.female30s + ageGender.female40s + ageGender.female50s);
    }

    /// <summary>
    /// populationBasis = 전체 인구 또는 핵심고객층(20~50) 인구.
    /// 기본 손님수 = populationBasis ÷ 가맹점 수.
    /// </summary>
    public static PopulationGuestCalculation Calculate(int populationBasis,
        int restaurantCount,
        int maximumGuests,
        PopulationGuestCorrections corrections = default)
    {
        populationBasis = Mathf.Max(0, populationBasis);
        restaurantCount = Mathf.Max(0, restaurantCount);
        maximumGuests = Mathf.Clamp(maximumGuests, MaxGuestsLowerBound, MaxGuestsUpperBound);

        int baseGuestCount = populationBasis <= 0 || restaurantCount <= 0
            ? 0
            : Mathf.RoundToInt((float)populationBasis / restaurantCount);

        float adjustedGuestCount = baseGuestCount;
        float[] multipliers = corrections.Multipliers;
        if (multipliers != null)
        {
            for (int i = 0; i < multipliers.Length; i++)
                adjustedGuestCount *= multipliers[i];
        }

        int guestCount = populationBasis <= 0 || restaurantCount <= 0
            ? 0
            : Mathf.Clamp(Mathf.RoundToInt(adjustedGuestCount), MinimumGuests, maximumGuests);

        return new PopulationGuestCalculation(populationBasis, baseGuestCount, guestCount);
    }
}

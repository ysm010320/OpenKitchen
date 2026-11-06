using System.Collections.Generic;
using System.Text;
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
    public const string TimeAllFlag = "TimeAll";
    public const string TimeMorningFlag = "TimeMorning";
    public const string TimeLunchFlag = "TimeLunch";
    public const string TimeEveningFlag = "TimeEvening";
    public const string TimeLateNightFlag = "TimeLateNight";
    public const string DayWeekdayFlag = "DayWeekday";
    public const string DayWeekendFlag = "DayWeekend";
    public const string DaejeonDayMon = "DaejeonDayMon";
    public const string DaejeonDayTue = "DaejeonDayTue";
    public const string DaejeonDayWed = "DaejeonDayWed";
    public const string DaejeonDayThu = "DaejeonDayThu";
    public const string DaejeonDayFri = "DaejeonDayFri";
    public const string DaejeonDaySat = "DaejeonDaySat";
    public const string DaejeonDaySun = "DaejeonDaySun";
    public const string WeatherClearFlag = "WeatherClear";
    public const string WeatherRainFlag = "WeatherRain";
    public const string WeatherHeavyRainFlag = "WeatherHeavyRain";
    public const string WeatherHeatwaveFlag = "WeatherHeatwave";
    public const string WeatherHeavySnowFlag = "WeatherHeavySnow";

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

    /// <summary>매출기반 모드의 요일. 평일/주말과 따로 저장하고 손님 수 배율에는 넣지 않습니다.</summary>
    public static readonly string[] DaejeonDayFlags =
    {
        DaejeonDayMon,
        DaejeonDayTue,
        DaejeonDayWed,
        DaejeonDayThu,
        DaejeonDayFri,
        DaejeonDaySat,
        DaejeonDaySun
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

    /// <summary>날씨 배율만 곱한 값입니다. 시간대·요일 배율은 포함하지 않습니다.</summary>
    public static float GetCombinedWeatherMultiplier(ICollection<string> flags)
    {
        if (flags == null) return 1f;

        float multiplier = 1f;
        for (int i = 0; i < WeatherBaseFlags.Length; i++)
        {
            if (flags.Contains(WeatherBaseFlags[i]))
                multiplier *= GetWeatherMultiplier(WeatherBaseFlags[i]);
        }
        if (flags.Contains(WeatherHeatwaveFlag))
            multiplier *= WeatherHeatwaveMultiplier;
        return multiplier;
    }

    public static string GetDaejeonDayLabel(string flag)
    {
        if (flag == DaejeonDayMon) return "월";
        if (flag == DaejeonDayTue) return "화";
        if (flag == DaejeonDayWed) return "수";
        if (flag == DaejeonDayThu) return "목";
        if (flag == DaejeonDayFri) return "금";
        if (flag == DaejeonDaySat) return "토";
        if (flag == DaejeonDaySun) return "일";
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
    private const string SelectedTeamSizesKey = "WizardSelectedTeamSizes";
    private const int DefaultMinimumGuests = 4;
    private const int MinimumTeamSize = 1;
    private const int MaximumTeamSize = 6;

    public const int MaxGuestsLowerBound = 5;
    public const int MaxGuestsUpperBound = 1000;
    public const int DefaultMaximumGuests = 80;
    public const int ManualGuestsLowerBound = 1;
    public const int ManualGuestsUpperBound = 100;

    public const string SourceModeBase = "Base";
    public const string SourceModeCore = "Core";
    public const string SourceModeManual = "Manual";
    /// <summary>매출기반 탭. 화면에는 손님 모델의 팀 수를 표시합니다. 시뮬레이션 생성은 아직 기존 인원 기준입니다.</summary>
    public const string SourceModeSales = "Sales";

    /// <summary>기본·핵심고객층 모드의 최소 손님 수. 사용자가 고른 팀 크기 중 가장 큰 값입니다.</summary>
    public static int GetMinimumGuests()
    {
        int largest = 0;
        foreach (string part in PlayerPrefs.GetString(SelectedTeamSizesKey, string.Empty).Split(','))
        {
            if (int.TryParse(part, out int size) &&
                size >= MinimumTeamSize && size <= MaximumTeamSize && size > largest)
                largest = size;
        }
        return largest > 0 ? largest : DefaultMinimumGuests;
    }

    public const string CorePopulationKey = "RestaurantCorePopulation";
    public const string CoreExtraAgesKey = "RestaurantCoreExtraAges";
    public const string NationalRegionCode = "national";

    /// <summary>추가 연령 포함 임계값(퍼센트포인트). 동비율 − 전국비율.</summary>
    public const float CoreAgeInclusionThresholdPercentPoints = 3f;

    public const string CoreAgeBaseLabel = "20~60대";

    private static readonly int[] ExtraAgeBands = { 0, 10, 70, 80, 90, 100 };

    public readonly struct CoreAgeSelection
    {
        public readonly int Population;
        public readonly string ExtraLabels;

        public CoreAgeSelection(int population, string extraLabels)
        {
            Population = Mathf.Max(0, population);
            ExtraLabels = extraLabels ?? string.Empty;
        }

        public string DisplayLabel => string.IsNullOrEmpty(ExtraLabels)
            ? CoreAgeBaseLabel
            : $"{CoreAgeBaseLabel} + {ExtraLabels}";
    }

    /// <summary>API ageGender 기준 20~60대(남+여) 합.</summary>
    public static int SumCoreAgePopulation(AgeGenderData ageGender)
    {
        if (ageGender == null) return 0;
        return Mathf.Max(0,
            ageGender.male20s + ageGender.male30s + ageGender.male40s +
            ageGender.male50s + ageGender.male60s +
            ageGender.female20s + ageGender.female30s + ageGender.female40s +
            ageGender.female50s + ageGender.female60s);
    }

    public static CoreAgeSelection ResolveCoreAgeSelection(
        AgeGenderData dongAges, AgeGenderData nationalAges)
    {
        int basePopulation = SumCoreAgePopulation(dongAges);
        if (dongAges == null || nationalAges == null)
            return new CoreAgeSelection(basePopulation, string.Empty);

        int dongTotal = SumAllAgeBands(dongAges);
        int nationalTotal = SumAllAgeBands(nationalAges);
        if (dongTotal <= 0 || nationalTotal <= 0)
            return new CoreAgeSelection(basePopulation, string.Empty);

        int extraPopulation = 0;
        StringBuilder labels = new StringBuilder();
        for (int i = 0; i < ExtraAgeBands.Length; i++)
        {
            int band = ExtraAgeBands[i];
            int dongCount = GetAgeBandCount(dongAges, band);
            float dongShare = 100f * dongCount / dongTotal;
            float nationalShare = 100f * GetAgeBandCount(nationalAges, band) / nationalTotal;
            if (dongShare - nationalShare < CoreAgeInclusionThresholdPercentPoints)
                continue;

            extraPopulation += dongCount;
            if (labels.Length > 0)
                labels.Append(", ");
            labels.Append(GetAgeBandLabel(band));
        }

        return new CoreAgeSelection(basePopulation + extraPopulation, labels.ToString());
    }

    public static string FormatCoreAgeDisplay()
    {
        string extras = PlayerPrefs.GetString(CoreExtraAgesKey, string.Empty);
        return string.IsNullOrEmpty(extras)
            ? CoreAgeBaseLabel
            : $"{CoreAgeBaseLabel} + {extras}";
    }

    public static int SumAllAgeBands(AgeGenderData ageGender)
    {
        if (ageGender == null) return 0;
        return GetAgeBandCount(ageGender, 0) + GetAgeBandCount(ageGender, 10) +
               GetAgeBandCount(ageGender, 20) + GetAgeBandCount(ageGender, 30) +
               GetAgeBandCount(ageGender, 40) + GetAgeBandCount(ageGender, 50) +
               GetAgeBandCount(ageGender, 60) + GetAgeBandCount(ageGender, 70) +
               GetAgeBandCount(ageGender, 80) + GetAgeBandCount(ageGender, 90) +
               GetAgeBandCount(ageGender, 100);
    }

    public static int GetAgeBandCount(AgeGenderData ageGender, int band)
    {
        if (ageGender == null) return 0;
        switch (band)
        {
            case 0: return Mathf.Max(0, ageGender.male0s + ageGender.female0s);
            case 10: return Mathf.Max(0, ageGender.male10s + ageGender.female10s);
            case 20: return Mathf.Max(0, ageGender.male20s + ageGender.female20s);
            case 30: return Mathf.Max(0, ageGender.male30s + ageGender.female30s);
            case 40: return Mathf.Max(0, ageGender.male40s + ageGender.female40s);
            case 50: return Mathf.Max(0, ageGender.male50s + ageGender.female50s);
            case 60: return Mathf.Max(0, ageGender.male60s + ageGender.female60s);
            case 70: return Mathf.Max(0, ageGender.male70s + ageGender.female70s);
            case 80: return Mathf.Max(0, ageGender.male80s + ageGender.female80s);
            case 90: return Mathf.Max(0, ageGender.male90s + ageGender.female90s);
            case 100: return Mathf.Max(0, ageGender.male100plus + ageGender.female100plus);
            default: return 0;
        }
    }

    public static string GetAgeBandLabel(int band)
    {
        if (band == 100) return "100세+";
        return $"{band}대";
    }

    /// <summary>
    /// populationBasis = 전체 인구 또는 핵심고객층 인구.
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

        int guestCount = Mathf.Clamp(
            Mathf.RoundToInt(adjustedGuestCount), GetMinimumGuests(), maximumGuests);

        return new PopulationGuestCalculation(populationBasis, baseGuestCount, guestCount);
    }
}

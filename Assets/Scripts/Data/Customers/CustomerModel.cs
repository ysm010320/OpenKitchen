using System;

/// <summary>읍면동 × 업종 하나의 손님 모델입니다. 값이 없는 업종은 available이 false입니다.</summary>
[Serializable]
public class CustomerUpjong
{
    public string upjongCd;
    public string upjongName;
    public bool available;
    public string source;       // measured, replaced, blended, estimated, adjusted
    public string note;
    public double avgPrice;     // 대표 객단가: 한 달 전체의 1팀당 평균 결제 금액(원)
    public string topAgeGroup;
    public double topAgeShare;  // 최다 연령대 비중(%)
    public double[] teams;      // 손님 팀 504칸
    public double[] spend;      // 1팀당 금액 504칸
}

/// <summary>읍면동 하나의 손님 모델 표 전체입니다.</summary>
[Serializable]
public class CustomerModel
{
    public string regionCode;
    public string regionName;
    public bool estimated;      // true면 실측이 없어 주변 지역 평균으로 채운 지역
    public string estimateBasis;
    public CustomerUpjong[] items;
}

/// <summary>손님 모델 504칸에서 조건에 맞는 칸을 묶어 계산합니다. 값의 단위는 사람이 아니라 팀입니다.</summary>
public static class CustomerCalc
{
    /// <summary>상위 카테고리 한식. 세부 업종을 고르지 못할 때 쓰는 4개 업종 평균입니다.</summary>
    public const string KoreanFoodCode = "avg";
    public const string BaekbanCode = "I20101";

    public static readonly string[] Days = { "월", "화", "수", "목", "금", "토", "일" };
    public static readonly string[] Times = { "05~09", "09~12", "12~14", "14~18", "18~23", "23~05" };
    public static readonly string[] Genders = { "남", "여" };
    public static readonly string[] Ages = { "10대", "20대", "30대", "40대", "50대", "60대 이상" };

    private static readonly int CellCount =
        Days.Length * Times.Length * Genders.Length * Ages.Length;

    private const int QuartersPerDay = 96;

    /// <summary>Times 구간의 시작·끝(15분 칸). 23~05는 다음 날 05시까지로 펼칩니다.</summary>
    private static readonly int[] BandStartQuarters = { 20, 36, 48, 56, 72, 92 };
    private static readonly int[] BandEndQuarters = { 36, 48, 56, 72, 92, 116 };

    public struct Result
    {
        public bool available;
        public double teams;        // 손님 팀 합계 (업소 1곳 기준)
        public double spendPerTeam; // 1팀당 금액 (손님 팀 가중평균)
        public double avgPrice;     // 대표 객단가 (조건과 무관한 한 달 전체 값)
    }

    /// <summary>값 없는 업종의 숫자 null을 JsonUtility로 읽을 수 있게 0으로 바꿉니다. available로 구분합니다.</summary>
    public static string FixNulls(string json)
    {
        return json
            .Replace("\"avgPrice\":null", "\"avgPrice\":0")
            .Replace("\"topAgeShare\":null", "\"topAgeShare\":0");
    }

    /// <summary>칸 번호. 요일 > 시간대 > 성별 > 연령대 순서입니다.</summary>
    public static int Index(int d, int t, int g, int a)
    {
        return ((d * Times.Length + t) * Genders.Length + g) * Ages.Length + a;
    }

    /// <summary>
    /// 운영시간(15분 칸 0~95)의 하루 손님 팀 수입니다. 닫는 시각이 여는 시각보다 이르면 자정을 넘깁니다.
    /// 구간에 일부만 걸치면 시간 비율만큼 나눕니다. days가 비어 있으면 7일 평균입니다.
    /// </summary>
    public static bool TryGetTeamsForHours(CustomerModel model, string upjongCd, int[] days,
        int openQuarter, int closeQuarter, out double teams)
    {
        double[] shares = new double[Times.Length];
        for (int band = 0; band < shares.Length; band++)
            shares[band] = GetHourShare(openQuarter, closeQuarter, band);
        return TryGetTeams(model, upjongCd, days, shares, out teams);
    }

    /// <summary>Times 구간을 골라 더한 하루 손님 팀 수입니다. days가 비어 있으면 7일 평균입니다.</summary>
    public static bool TryGetTeamsForBands(CustomerModel model, string upjongCd, int[] days,
        bool[] bands, out double teams)
    {
        double[] shares = new double[Times.Length];
        for (int band = 0; band < shares.Length; band++)
            shares[band] = bands != null && band < bands.Length && bands[band] ? 1d : 0d;
        return TryGetTeams(model, upjongCd, days, shares, out teams);
    }

    /// <summary>운영시간에 들어가는 15분 칸을 시간 순서대로 돌려줍니다.</summary>
    public static int[] GetQuartersForHours(int openQuarter, int closeQuarter)
    {
        int end = closeQuarter <= openQuarter ? closeQuarter + QuartersPerDay : closeQuarter;
        int[] quarters = new int[end - openQuarter];
        for (int i = 0; i < quarters.Length; i++)
            quarters[i] = (openQuarter + i) % QuartersPerDay;
        return quarters;
    }

    /// <summary>고른 Times 구간에 들어가는 15분 칸을 시간 순서대로 돌려줍니다.</summary>
    public static int[] GetQuartersForBands(bool[] bands)
    {
        var quarters = new System.Collections.Generic.List<int>();
        for (int band = 0; band < Times.Length; band++)
        {
            if (bands == null || band >= bands.Length || !bands[band]) continue;
            for (int q = BandStartQuarters[band]; q < BandEndQuarters[band]; q++)
                quarters.Add(q % QuartersPerDay);
        }
        return quarters.ToArray();
    }

    /// <summary>
    /// 15분 칸별 입장 비중입니다. 데이터가 없으면 null을 돌려주고, 이때는 시간 전체에 고르게 나눕니다.
    /// </summary>
    public static float[] GetArrivalWeights(CustomerModel model, string upjongCd, int[] days, int[] quarters)
    {
        if (quarters == null || quarters.Length == 0)
            return null;

        double[] bandTeams = new double[Times.Length];
        for (int band = 0; band < bandTeams.Length; band++)
        {
            bool[] oneBand = new bool[Times.Length];
            oneBand[band] = true;
            if (!TryGetTeamsForBands(model, upjongCd, days, oneBand, out bandTeams[band]))
                return null;
        }

        float[] weights = new float[quarters.Length];
        double total = 0d;
        for (int i = 0; i < quarters.Length; i++)
        {
            int band = GetBandOfQuarter(quarters[i]);
            double weight = bandTeams[band] / (BandEndQuarters[band] - BandStartQuarters[band]);
            weights[i] = (float)weight;
            total += weight;
        }
        return total > 0d ? weights : null;
    }

    private static int GetBandOfQuarter(int quarter)
    {
        int unwrapped = quarter < BandStartQuarters[0] ? quarter + QuartersPerDay : quarter;
        for (int band = 0; band < Times.Length; band++)
        {
            if (unwrapped >= BandStartQuarters[band] && unwrapped < BandEndQuarters[band])
                return band;
        }
        return Times.Length - 1;
    }

    private static bool TryGetTeams(CustomerModel model, string upjongCd, int[] days,
        double[] bandShares, out double teams)
    {
        teams = 0d;
        CustomerUpjong item = model?.items == null
            ? null
            : Array.Find(model.items, x => x != null && x.upjongCd == upjongCd);
        if (item == null || !item.available || item.teams == null || item.teams.Length != CellCount)
            return false;

        int dayCount = days != null && days.Length > 0 ? days.Length : Days.Length;
        for (int i = 0; i < dayCount; i++)
        {
            int day = days != null && days.Length > 0 ? days[i] : i;
            for (int band = 0; band < Times.Length; band++)
            {
                if (bandShares[band] <= 0d) continue;
                for (int g = 0; g < Genders.Length; g++)
                    for (int a = 0; a < Ages.Length; a++)
                        teams += item.teams[Index(day, band, g, a)] * bandShares[band];
            }
        }

        teams /= dayCount;
        return true;
    }

    private static double GetHourShare(int openQuarter, int closeQuarter, int band)
    {
        int end = closeQuarter <= openQuarter ? closeQuarter + QuartersPerDay : closeQuarter;
        int covered = 0;
        for (int shift = -QuartersPerDay; shift <= QuartersPerDay; shift += QuartersPerDay)
        {
            int from = Math.Max(openQuarter, BandStartQuarters[band] + shift);
            int to = Math.Min(end, BandEndQuarters[band] + shift);
            covered += Math.Max(0, to - from);
        }

        int length = BandEndQuarters[band] - BandStartQuarters[band];
        return Math.Min(1d, covered / (double)length);
    }

    /// <summary>day, time, gender, age는 위 배열의 값이고, null이면 그 항목을 전부 묶습니다.</summary>
    public static Result Query(CustomerModel model, string upjongCd, string day = null,
        string time = null, string gender = null, string age = null)
    {
        CustomerUpjong item = model?.items == null
            ? null
            : Array.Find(model.items, x => x != null && x.upjongCd == upjongCd);
        if (item == null || !item.available || item.teams == null || item.spend == null ||
            item.teams.Length != CellCount || item.spend.Length != CellCount)
            return new Result { available = false };

        double teams = 0, money = 0, spendSum = 0;
        int count = 0;
        for (int d = 0; d < Days.Length; d++)
        {
            if (day != null && Days[d] != day) continue;
            for (int t = 0; t < Times.Length; t++)
            {
                if (time != null && Times[t] != time) continue;
                for (int g = 0; g < Genders.Length; g++)
                {
                    if (gender != null && Genders[g] != gender) continue;
                    for (int a = 0; a < Ages.Length; a++)
                    {
                        if (age != null && Ages[a] != age) continue;
                        int i = Index(d, t, g, a);
                        teams += item.teams[i];
                        money += item.teams[i] * item.spend[i];
                        spendSum += item.spend[i];
                        count++;
                    }
                }
            }
        }

        if (count == 0)
            return new Result { available = false };

        return new Result
        {
            available = true,
            teams = teams,
            spendPerTeam = teams > 0 ? money / teams : spendSum / count,
            avgPrice = item.avgPrice
        };
    }
}

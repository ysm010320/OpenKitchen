using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class PopulationRegion
{
    public string regionCode;
    public string regionName;
    public string sido;
    public string sigungu;
    public string dong;
}

[Serializable]
internal sealed class PopulationRegionCollection
{
    public PopulationRegion[] items;
}

public static class PopulationRegionDatabase
{
    private static List<PopulationRegion> regions;

    public static bool TryLoad(out string error)
    {
        if (regions != null)
        {
            error = null;
            return true;
        }

        TextAsset asset = Resources.Load<TextAsset>("Population/dongCodeMap");
        if (asset == null)
        {
            error = "Resources/Population/dongCodeMap.json 파일을 찾을 수 없습니다.";
            return false;
        }

        try
        {
            PopulationRegionCollection collection = JsonUtility.FromJson<PopulationRegionCollection>(
                $"{{\"items\":{asset.text}}}");
            regions = collection?.items?
                .Where(item => item != null && !string.IsNullOrWhiteSpace(item.regionCode))
                .ToList() ?? new List<PopulationRegion>();
        }
        catch (Exception exception)
        {
            error = $"지역 코드 파일 형식 오류: {exception.Message}";
            return false;
        }

        error = regions.Count == 0 ? "지역 코드가 비어 있습니다." : null;
        return regions.Count > 0;
    }

    public static List<string> GetSidoList() => regions
        .Select(item => item.sido).Where(value => !string.IsNullOrWhiteSpace(value))
        .Distinct().OrderBy(value => value).ToList();

    public static List<string> GetSigunguList(string sido) => regions
        .Where(item => item.sido == sido).Select(item => item.sigungu)
        .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct().OrderBy(value => value).ToList();

    /// <summary>세종처럼 지역 데이터에 시/군/구가 없는 시도이면 false입니다.</summary>
    public static bool HasSigungu(string sido) => regions
        .Any(item => item.sido == sido && !string.IsNullOrWhiteSpace(item.sigungu));

    public static List<string> GetDongList(string sido, string sigungu) => regions
        .Where(item => item.sido == sido && IsSameSigungu(item.sigungu, sigungu)).Select(item => item.dong)
        .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct().OrderBy(value => value).ToList();

    public static PopulationRegion Find(string sido, string sigungu, string dong) => regions
        .FirstOrDefault(item => item.sido == sido && IsSameSigungu(item.sigungu, sigungu) && item.dong == dong);

    private static bool IsSameSigungu(string left, string right) => string.IsNullOrWhiteSpace(left)
        ? string.IsNullOrWhiteSpace(right)
        : left == right;
}

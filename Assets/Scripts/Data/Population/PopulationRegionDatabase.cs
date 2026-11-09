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

    // 자동저장 등이 지역 목록을 읽기 전에 불러도 에러가 나지 않게, 아직 안 읽었으면 먼저 읽는다.
    // 파일을 못 읽으면 빈 목록으로 다룬다.
    private static List<PopulationRegion> Regions =>
        regions != null || TryLoad(out _) ? regions : new List<PopulationRegion>();

    public static List<string> GetSidoList() => Regions
        .Select(item => item.sido).Where(value => !string.IsNullOrWhiteSpace(value))
        .Distinct().OrderBy(value => value).ToList();

    public static List<string> GetSigunguList(string sido) => Regions
        .Where(item => item.sido == sido).Select(item => item.sigungu)
        .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct().OrderBy(value => value).ToList();

    /// <summary>
    /// 세종처럼 지역 데이터에 시/군/구가 없는 시도이면 false입니다.
    /// 지역 목록을 못 읽었으면 true로 두어 저장된 시/군/구를 지우지 않습니다.
    /// </summary>
    public static bool HasSigungu(string sido)
    {
        List<PopulationRegion> list = Regions;
        return list.Count == 0 ||
               list.Any(item => item.sido == sido && !string.IsNullOrWhiteSpace(item.sigungu));
    }

    public static List<string> GetDongList(string sido, string sigungu) => Regions
        .Where(item => item.sido == sido && IsSameSigungu(item.sigungu, sigungu)).Select(item => item.dong)
        .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct().OrderBy(value => value).ToList();

    public static PopulationRegion Find(string sido, string sigungu, string dong) => Regions
        .FirstOrDefault(item => item.sido == sido && IsSameSigungu(item.sigungu, sigungu) && item.dong == dong);

    private static bool IsSameSigungu(string left, string right) => string.IsNullOrWhiteSpace(left)
        ? string.IsNullOrWhiteSpace(right)
        : left == right;
}

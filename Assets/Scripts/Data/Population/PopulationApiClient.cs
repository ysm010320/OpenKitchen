using System;
using System.Collections;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
public sealed class AgeGenderData
{
    public int male0s, male10s, male20s, male30s, male40s, male50s, male60s, male70s, male80s, male90s, male100plus;
    public int female0s, female10s, female20s, female30s, female40s, female50s, female60s, female70s, female80s, female90s, female100plus;
}

[Serializable]
public sealed class PopulationData
{
    public string regionCode;
    public string regionName;
    public int totalPopulation;
    public int malePopulation;
    public int femalePopulation;
    public AgeGenderData ageGender;
    public int restaurantCount;
    public bool restaurantCountEstimated;
    public string updatedAt;
}

[DisallowMultipleComponent]
public sealed class PopulationApiClient : MonoBehaviour
{
    private static PopulationData cachedNational;

    public void GetPopulation(string regionCode, Action<PopulationData> onSuccess,
        Action<string> onError)
    {
        if (string.IsNullOrWhiteSpace(regionCode))
        {
            onError?.Invoke("선택한 지역의 코드가 없습니다.");
            return;
        }

        if (IsNationalRegionCode(regionCode) && cachedNational != null)
        {
            onSuccess?.Invoke(cachedNational);
            return;
        }

        StartCoroutine(RequestPopulation(regionCode, onSuccess, onError));
    }

    public void GetNationalPopulation(Action<PopulationData> onSuccess,
        Action<string> onError)
    {
        GetPopulation(PopulationGuestCalculator.NationalRegionCode, onSuccess, onError);
    }

    public static bool IsNationalRegionCode(string regionCode)
    {
        return string.Equals(regionCode, PopulationGuestCalculator.NationalRegionCode,
            StringComparison.OrdinalIgnoreCase);
    }

    private static void CacheIfNational(string regionCode, PopulationData data)
    {
        if (data != null && IsNationalRegionCode(regionCode))
            cachedNational = data;
    }

    private static string GetCacheKey(string regionCode)
    {
        return $"/population/{regionCode}";
    }

    /// <summary>로컬 먼저: 저장 기간(30일) 안의 값이 있으면 true입니다.</summary>
    private static bool TryGetCached(string regionCode, out PopulationData data)
    {
        data = null;
        if (!LocalApiCache.TryGet(GetCacheKey(regionCode), out string json))
            return false;

        try
        {
            data = JsonUtility.FromJson<PopulationData>(json);
        }
        catch (Exception)
        {
            data = null;
        }

        return data != null && data.totalPopulation >= 0;
    }

    private static IEnumerator RequestPopulation(string regionCode,
        Action<PopulationData> onSuccess, Action<string> onError)
    {
        if (TryGetCached(regionCode, out PopulationData cachedData))
        {
            // 서버 응답과 같은 순서로 동작하도록 다음 프레임에 돌려줍니다.
            yield return null;
            Debug.Log($"[LocalCache] 로컬 값 사용: {GetCacheKey(regionCode)}");
            CacheIfNational(regionCode, cachedData);
            onSuccess?.Invoke(cachedData);
            yield break;
        }

        // 일부 빌드 환경(구형 .NET/Windows 기본값)은 TLS 1.2를 기본으로
        // 켜지 않아 HTTPS 요청이 조용히 실패합니다. 에디터에서는 우연히
        // 시스템 기본값으로 되는 경우가 많아 빌드에서만 재현됩니다.
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }
        catch (NotSupportedException)
        {
            // 일부 플랫폼은 SecurityProtocol 설정 자체를 지원하지 않습니다.
        }

        if (!ApiConfigLoader.TryGetConfig(out ApiConfig config, out string configError))
        {
            onError?.Invoke(configError);
            yield break;
        }

        string url = $"{config.baseUrl.TrimEnd('/')}/population/{UnityWebRequest.EscapeURL(regionCode)}";
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 15;
            if (!string.IsNullOrWhiteSpace(config.apiKey))
                request.SetRequestHeader("x-api-key", config.apiKey);
            UnityWebRequestAsyncOperation operation = null;
            bool useHttpClientFallback = false;
            string startError = null;
            try
            {
                operation = request.SendWebRequest();
            }
            catch (Exception exception)
            {
                if (exception is InvalidOperationException &&
                    exception.Message.Contains("Insecure connection"))
                {
                    useHttpClientFallback = true;
                }
                else
                {
                    startError = exception.Message;
                }
            }

            if (useHttpClientFallback)
            {
                yield return RequestWithHttpClient(url, config.apiKey, regionCode,
                    onSuccess, onError);
                yield break;
            }

            if (!string.IsNullOrEmpty(startError) || operation == null)
            {
                onError?.Invoke($"인구 API 연결 시작 실패: {startError ?? "알 수 없는 오류"}");
                yield break;
            }

            yield return operation;

            if (request.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(
                    $"인구 API 요청 실패 [{request.result}] " +
                    $"({request.responseCode}): {request.error}");
                yield break;
            }

            PopulationData data;
            try
            {
                data = JsonUtility.FromJson<PopulationData>(request.downloadHandler.text);
            }
            catch (Exception exception)
            {
                onError?.Invoke($"인구 응답 형식 오류: {exception.Message}");
                yield break;
            }

            if (data == null || data.totalPopulation < 0)
            {
                onError?.Invoke("인구 응답에 올바른 데이터가 없습니다.");
                yield break;
            }

            LocalApiCache.Save(GetCacheKey(regionCode), request.downloadHandler.text);
            CacheIfNational(regionCode, data);
            onSuccess?.Invoke(data);
        }
    }

    /// <summary>
    /// 일부 Unity 6 에디터 세션에서 Always Allowed 설정이 적용되지 않는 경우의
    /// HTTP 전용 대체 요청입니다. 콜백은 코루틴을 통해 메인 스레드에서 호출됩니다.
    /// </summary>
    private static IEnumerator RequestWithHttpClient(string url, string apiKey,
        string regionCode, Action<PopulationData> onSuccess, Action<string> onError)
    {
        using (HttpClient client = new HttpClient())
        using (HttpRequestMessage message = new HttpRequestMessage(HttpMethod.Get, url))
        {
            client.Timeout = TimeSpan.FromSeconds(15);
            if (!string.IsNullOrWhiteSpace(apiKey))
                message.Headers.TryAddWithoutValidation("x-api-key", apiKey);
            Task<HttpResponseMessage> sendTask = client.SendAsync(message);
            while (!sendTask.IsCompleted) yield return null;

            if (sendTask.IsCanceled)
            {
                onError?.Invoke("인구 API 요청 시간이 초과되었습니다.");
                yield break;
            }
            if (sendTask.IsFaulted)
            {
                onError?.Invoke($"인구 API 대체 요청 실패: {sendTask.Exception?.GetBaseException().Message}");
                yield break;
            }

            using (HttpResponseMessage response = sendTask.Result)
            {
                Task<string> readTask = response.Content.ReadAsStringAsync();
                while (!readTask.IsCompleted) yield return null;
                if (readTask.IsFaulted)
                {
                    onError?.Invoke($"인구 응답 읽기 실패: {readTask.Exception?.GetBaseException().Message}");
                    yield break;
                }

                if (!response.IsSuccessStatusCode)
                {
                    onError?.Invoke($"인구 API 요청 실패 ({(int)response.StatusCode})");
                    yield break;
                }

                PopulationData data;
                try
                {
                    data = JsonUtility.FromJson<PopulationData>(readTask.Result);
                }
                catch (Exception exception)
                {
                    onError?.Invoke($"인구 응답 형식 오류: {exception.Message}");
                    yield break;
                }

                if (data == null || data.totalPopulation < 0)
                {
                    onError?.Invoke("인구 응답에 올바른 데이터가 없습니다.");
                    yield break;
                }

                LocalApiCache.Save(GetCacheKey(regionCode), readTask.Result);
                CacheIfNational(regionCode, data);
                onSuccess?.Invoke(data);
            }
        }
    }
}

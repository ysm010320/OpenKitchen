using System;
using System.Collections;
using System.Net;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>읍면동 손님 모델(GET /customers/{지역코드})을 표 전체로 받아옵니다.</summary>
[DisallowMultipleComponent]
public sealed class CustomerApiClient : MonoBehaviour
{
    /// <param name="onNotFound">서버에 그 지역의 데이터가 없을 때(404). 오류로 보지 않습니다.</param>
    public void Get(string regionCode, Action<CustomerModel> onSuccess, Action onNotFound,
        Action<string> onError)
    {
        if (string.IsNullOrWhiteSpace(regionCode))
        {
            onError?.Invoke("지역 코드가 없습니다.");
            return;
        }

        StartCoroutine(Request(regionCode, onSuccess, onNotFound, onError));
    }

    private static IEnumerator Request(string regionCode, Action<CustomerModel> onSuccess,
        Action onNotFound, Action<string> onError)
    {
        // 로컬 먼저: 저장 기간(30일) 안의 값이 있으면 서버에 묻지 않습니다.
        string cacheKey = $"/customers/{regionCode}";
        if (LocalApiCache.TryGet(cacheKey, out string cachedJson) &&
            TryParseModel(cachedJson, out CustomerModel cachedModel, out _))
        {
            // 서버 응답과 같은 순서로 동작하도록 다음 프레임에 돌려줍니다.
            yield return null;
            Debug.Log($"[LocalCache] 로컬 값 사용: {cacheKey}");
            onSuccess?.Invoke(cachedModel);
            yield break;
        }

        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }
        catch (NotSupportedException)
        {
        }

        if (!ApiConfigLoader.TryGetConfig(out ApiConfig config, out string configError))
        {
            onError?.Invoke(configError);
            yield break;
        }

        string url = $"{config.baseUrl.TrimEnd('/')}/customers/{UnityWebRequest.EscapeURL(regionCode)}";
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 15;
            if (!string.IsNullOrWhiteSpace(config.apiKey))
                request.SetRequestHeader("x-api-key", config.apiKey);

            yield return request.SendWebRequest();

            if (request.responseCode == 404)
            {
                onNotFound?.Invoke();
                yield break;
            }

            if (request.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(
                    $"손님 모델 요청 실패 [{request.result}] ({request.responseCode}): {request.error}");
                yield break;
            }

            string json = request.downloadHandler.text;
            if (!TryParseModel(json, out CustomerModel model, out string parseError))
            {
                onError?.Invoke(parseError);
                yield break;
            }

            LocalApiCache.Save(cacheKey, json);
            onSuccess?.Invoke(model);
        }
    }

    private static bool TryParseModel(string json, out CustomerModel model, out string error)
    {
        try
        {
            model = JsonUtility.FromJson<CustomerModel>(CustomerCalc.FixNulls(json));
        }
        catch (Exception exception)
        {
            model = null;
            error = $"손님 모델 응답 형식 오류: {exception.Message}";
            return false;
        }

        if (model?.items == null || model.items.Length == 0)
        {
            error = "손님 모델 응답에 업종 데이터가 없습니다.";
            return false;
        }

        error = null;
        return true;
    }
}

using System;
using System.Collections;
using System.Net;
using UnityEngine;
using UnityEngine.Networking;

[DisallowMultipleComponent]
public sealed class IngredientApiClient : MonoBehaviour
{
    public void Get(string source, string itemCd, Action<IngredientResponse> onSuccess,
        Action<string> onError, string region = null)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(itemCd))
        {
            onError?.Invoke("재료 코드가 없습니다.");
            return;
        }

        StartCoroutine(RequestIngredient(source, itemCd, region, onSuccess, onError));
    }

    private static IEnumerator RequestIngredient(string source, string itemCd, string region,
        Action<IngredientResponse> onSuccess, Action<string> onError)
    {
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

        string path = $"/ingredients/{UnityWebRequest.EscapeURL(source)}/{UnityWebRequest.EscapeURL(itemCd)}";
        if (!string.IsNullOrWhiteSpace(region))
            path += $"?region={UnityWebRequest.EscapeURL(region)}";
        string url = config.baseUrl.TrimEnd('/') + path;

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 15;
            if (!string.IsNullOrWhiteSpace(config.apiKey))
                request.SetRequestHeader("x-api-key", config.apiKey);

            UnityWebRequestAsyncOperation operation = null;
            string startError = null;
            try
            {
                operation = request.SendWebRequest();
            }
            catch (Exception exception)
            {
                startError = exception.Message;
            }

            if (!string.IsNullOrEmpty(startError) || operation == null)
            {
                string message = $"재료 시세 API 연결 시작 실패: {startError ?? "알 수 없는 오류"}";
                if (!TryUseCached(path, message, onSuccess))
                    onError?.Invoke(message);
                yield break;
            }

            yield return operation;

            if (request.result != UnityWebRequest.Result.Success)
            {
                string body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
                string message =
                    $"재료 시세 API 요청 실패 [{request.result}] " +
                    $"({request.responseCode}): {request.error} {body}";

                // 서버 먼저: 연결 실패·시간 초과·서버 오류·요청 과다일 때만 저장된 값으로 대신합니다.
                // 400, 404는 요청 자체의 문제라 대신하지 않습니다.
                long code = request.responseCode;
                bool canUseLocal = request.result == UnityWebRequest.Result.ConnectionError ||
                                   code >= 500 || code == 429;
                if (!canUseLocal || !TryUseCached(path, message, onSuccess))
                    onError?.Invoke(message);
                yield break;
            }

            string json = request.downloadHandler.text;
            if (!TryParse(json, out IngredientResponse data, out string parseError))
            {
                onError?.Invoke(parseError);
                yield break;
            }

            LocalApiCache.Save(path, json);
            onSuccess?.Invoke(data);
        }
    }

    private static bool TryUseCached(string path, string failure, Action<IngredientResponse> onSuccess)
    {
        if (!LocalApiCache.TryGet(path, out string cachedJson) ||
            !TryParse(cachedJson, out IngredientResponse cached, out _))
            return false;

        Debug.LogWarning($"[LocalCache] 서버 요청 실패, 로컬 값 사용: {path} ({failure})");
        onSuccess?.Invoke(cached);
        return true;
    }

    private static bool TryParse(string json, out IngredientResponse data, out string error)
    {
        try
        {
            data = JsonUtility.FromJson<IngredientResponse>(json);
        }
        catch (Exception exception)
        {
            data = null;
            error = $"재료 시세 응답 형식 오류: {exception.Message}";
            return false;
        }

        if (data == null || string.IsNullOrWhiteSpace(data.itemName))
        {
            error = "재료 시세 응답에 올바른 데이터가 없습니다.";
            return false;
        }

        error = null;
        return true;
    }
}

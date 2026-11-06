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

        string url = $"{config.baseUrl.TrimEnd('/')}/ingredients/" +
                     $"{UnityWebRequest.EscapeURL(source)}/{UnityWebRequest.EscapeURL(itemCd)}";
        if (!string.IsNullOrWhiteSpace(region))
            url += $"?region={UnityWebRequest.EscapeURL(region)}";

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
                onError?.Invoke($"재료 시세 API 연결 시작 실패: {startError ?? "알 수 없는 오류"}");
                yield break;
            }

            yield return operation;

            if (request.result != UnityWebRequest.Result.Success)
            {
                string body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
                onError?.Invoke(
                    $"재료 시세 API 요청 실패 [{request.result}] " +
                    $"({request.responseCode}): {request.error} {body}");
                yield break;
            }

            IngredientResponse data;
            try
            {
                data = JsonUtility.FromJson<IngredientResponse>(request.downloadHandler.text);
            }
            catch (Exception exception)
            {
                onError?.Invoke($"재료 시세 응답 형식 오류: {exception.Message}");
                yield break;
            }

            if (data == null || string.IsNullOrWhiteSpace(data.itemName))
            {
                onError?.Invoke("재료 시세 응답에 올바른 데이터가 없습니다.");
                yield break;
            }

            onSuccess?.Invoke(data);
        }
    }
}

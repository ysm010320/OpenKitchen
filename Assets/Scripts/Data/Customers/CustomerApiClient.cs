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

            CustomerModel model;
            try
            {
                model = JsonUtility.FromJson<CustomerModel>(
                    CustomerCalc.FixNulls(request.downloadHandler.text));
            }
            catch (Exception exception)
            {
                onError?.Invoke($"손님 모델 응답 형식 오류: {exception.Message}");
                yield break;
            }

            if (model?.items == null || model.items.Length == 0)
            {
                onError?.Invoke("손님 모델 응답에 업종 데이터가 없습니다.");
                yield break;
            }

            onSuccess?.Invoke(model);
        }
    }
}

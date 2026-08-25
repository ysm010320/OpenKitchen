using UnityEngine;

[System.Serializable]
public sealed class ApiConfig
{
    public string apiKey;
    public string baseUrl;
}

public static class ApiConfigLoader
{
    private static ApiConfig config;

    public static bool TryGetConfig(out ApiConfig value, out string error)
    {
        if (config == null)
        {
            TextAsset asset = Resources.Load<TextAsset>("ApiConfig");
            if (asset == null)
            {
                value = null;
                error = "Resources/ApiConfig.txt 파일을 찾을 수 없습니다.";
                return false;
            }

            try
            {
                config = JsonUtility.FromJson<ApiConfig>(asset.text);
            }
            catch (System.Exception exception)
            {
                value = null;
                error = $"API 설정을 읽지 못했습니다: {exception.Message}";
                return false;
            }
        }

        value = config;
        if (value == null || string.IsNullOrWhiteSpace(value.baseUrl) ||
            string.IsNullOrWhiteSpace(value.apiKey))
        {
            error = "API 주소 또는 API 키가 비어 있습니다.";
            return false;
        }

        error = null;
        return true;
    }
}

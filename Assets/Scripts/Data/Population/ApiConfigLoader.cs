using System;
using System.IO;
using UnityEngine;

[System.Serializable]
public sealed class ApiConfig
{
    public string apiKey;
    public string baseUrl;
}

public static class ApiConfigLoader
{
    private const string ApiKeyEnvironmentVariable = "BLOCK_SIMU_POPULATION_API_KEY";
    private static ApiConfig config;

    public static bool TryGetConfig(out ApiConfig value, out string error)
    {
        if (config == null)
        {
            try
            {
                TextAsset asset = Resources.Load<TextAsset>("ApiConfig");
                config = asset == null
                    ? new ApiConfig()
                    : JsonUtility.FromJson<ApiConfig>(asset.text) ?? new ApiConfig();

                string localConfigPath = GetLocalConfigPath();
                if (File.Exists(localConfigPath))
                {
                    ApiConfig localConfig = JsonUtility.FromJson<ApiConfig>(
                        File.ReadAllText(localConfigPath));
                    if (!string.IsNullOrWhiteSpace(localConfig?.baseUrl))
                        config.baseUrl = localConfig.baseUrl;
                    if (!string.IsNullOrWhiteSpace(localConfig?.apiKey))
                        config.apiKey = localConfig.apiKey;
                }

                string environmentApiKey = Environment.GetEnvironmentVariable(
                    ApiKeyEnvironmentVariable);
                if (!string.IsNullOrWhiteSpace(environmentApiKey))
                    config.apiKey = environmentApiKey;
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

    private static string GetLocalConfigPath()
    {
#if UNITY_EDITOR
        return Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "UserSettings", "PopulationApiConfig.local.json"));
#else
        return Path.Combine(AppContext.BaseDirectory, "ApiConfig.local.json");
#endif
    }
}

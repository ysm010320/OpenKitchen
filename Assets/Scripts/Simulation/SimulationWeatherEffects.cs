using System;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 마법사 "기본 손님수 설정"에서 고른 날씨(PlayerPrefs "WizardGuestCorrectionFlags")를 읽어
    /// 시뮬레이터 씬의 하늘, 안개, 햇빛, 날씨 파티클을 바꾼다.
    /// 폭염은 손님 수 보정에만 쓰이고 시각 효과는 더하지 않는다(맑음/비/폭우 효과만 적용).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class SimulationWeatherEffects : MonoBehaviour
    {
        public enum WeatherKind
        {
            Clear,
            Rain,
            HeavyRain,
            HeavySnow
        }

        [Serializable]
        public class WeatherPreset
        {
            [Tooltip("비워두면 씬에 원래 설정된 하늘을 그대로 쓴다.")]
            public Material skybox;
            public bool fogEnabled;
            public Color fogColor = Color.gray;
            [Min(0f)] public float fogDensity;
            [Min(0f)] public float sunIntensity = 1f;
            [Tooltip("이 날씨일 때만 켜지는 파티클 그룹. 비워두면 파티클 없음.")]
            public GameObject particleGroup;
        }

        private const string GuestCorrectionFlagsKey = "WizardGuestCorrectionFlags";

        [Header("Scene References")]
        [Tooltip("비워두면 RenderSettings.sun을 사용한다.")]
        [SerializeField] private Light sun;

        [Header("Presets")]
        [SerializeField] private WeatherPreset clear = new WeatherPreset
        {
            fogEnabled = false,
            fogColor = new Color(0.75f, 0.80f, 0.85f),
            fogDensity = 0f,
            sunIntensity = 1.0f
        };

        [SerializeField] private WeatherPreset rain = new WeatherPreset
        {
            fogEnabled = true,
            fogColor = new Color(0.62f, 0.65f, 0.68f),
            fogDensity = 0.012f,
            sunIntensity = 0.45f
        };

        [SerializeField] private WeatherPreset heavyRain = new WeatherPreset
        {
            fogEnabled = true,
            fogColor = new Color(0.42f, 0.45f, 0.48f),
            fogDensity = 0.028f,
            sunIntensity = 0.2f
        };

        [SerializeField] private WeatherPreset heavySnow = new WeatherPreset
        {
            fogEnabled = true,
            fogColor = new Color(0.74f, 0.76f, 0.80f),
            fogDensity = 0.022f,
            sunIntensity = 0.55f
        };

        [Header("Debug")]
        [Tooltip("켜면 PlayerPrefs 대신 아래 날씨를 강제로 적용한다(테스트용).")]
        [SerializeField] private bool overrideWeather;
        [SerializeField] private WeatherKind overrideKind = WeatherKind.Clear;

        public WeatherKind CurrentWeather { get; private set; } = WeatherKind.Clear;

        private Material originalSkybox;

        private void Awake()
        {
            originalSkybox = RenderSettings.skybox;
            if (sun == null)
                sun = RenderSettings.sun;

            WeatherKind kind = overrideWeather ? overrideKind : ReadWeatherFromPrefs();
            Apply(kind);
        }

        public static WeatherKind ReadWeatherFromPrefs()
        {
            string raw = PlayerPrefs.GetString(GuestCorrectionFlagsKey, string.Empty);
            if (string.IsNullOrEmpty(raw))
                return WeatherKind.Clear;

            bool rainFlag = false;
            bool heavyRainFlag = false;
            bool heavySnowFlag = false;

            foreach (string part in raw.Split(','))
            {
                string flag = part.Trim();
                if (flag == PopulationGuestCorrections.WeatherRainFlag) rainFlag = true;
                else if (flag == PopulationGuestCorrections.WeatherHeavyRainFlag) heavyRainFlag = true;
                else if (flag == PopulationGuestCorrections.WeatherHeavySnowFlag) heavySnowFlag = true;
                // WeatherClear / WeatherHeatwave는 시각적으로 맑음과 같다.
            }

            // UI상 하나만 고를 수 있지만, 값이 꼬였을 때는 더 강한 날씨를 우선한다.
            if (heavySnowFlag) return WeatherKind.HeavySnow;
            if (heavyRainFlag) return WeatherKind.HeavyRain;
            if (rainFlag) return WeatherKind.Rain;
            return WeatherKind.Clear;
        }

        public void Apply(WeatherKind kind)
        {
            CurrentWeather = kind;
            WeatherPreset preset = GetPreset(kind);

            // 선택된 날씨의 파티클 그룹만 켜고 나머지는 끈다.
            SetGroupActive(clear.particleGroup, kind == WeatherKind.Clear);
            SetGroupActive(rain.particleGroup, kind == WeatherKind.Rain);
            SetGroupActive(heavyRain.particleGroup, kind == WeatherKind.HeavyRain);
            SetGroupActive(heavySnow.particleGroup, kind == WeatherKind.HeavySnow);

            Material sky = preset.skybox != null ? preset.skybox : originalSkybox;
            if (RenderSettings.skybox != sky)
            {
                RenderSettings.skybox = sky;
                DynamicGI.UpdateEnvironment();
            }

            RenderSettings.fog = preset.fogEnabled;
            if (preset.fogEnabled)
            {
                RenderSettings.fogMode = FogMode.Exponential;
                RenderSettings.fogColor = preset.fogColor;
                RenderSettings.fogDensity = preset.fogDensity;
            }

            if (sun != null)
                sun.intensity = preset.sunIntensity;
        }

        private WeatherPreset GetPreset(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Rain: return rain;
                case WeatherKind.HeavyRain: return heavyRain;
                case WeatherKind.HeavySnow: return heavySnow;
                default: return clear;
            }
        }

        private static void SetGroupActive(GameObject group, bool active)
        {
            if (group != null && group.activeSelf != active)
                group.SetActive(active);
        }
    }
}

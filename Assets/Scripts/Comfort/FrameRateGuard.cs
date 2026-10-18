using System.Collections;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// VR 프레임 안정성을 위한 도구입니다.
    ///
    /// 1) 시작할 때 헤드셋 화면 주사율을 targetRefreshRate(기본 90Hz) 이상으로 맞춥니다.
    ///    지원하지 않는 값이면 가장 가까운 지원 값을 고르고, 90Hz 미만만 지원하면 경고합니다.
    /// 2) 실제 프레임을 reportSeconds 마다 평균 내어 콘솔에 보고하고, 목표보다 낮으면 경고합니다.
    ///
    /// 에디터(PC)에서 잰 FPS는 헤드셋의 성능과 달라서 의미가 없습니다. 반드시 헤드셋에서 실행해 콘솔 로그를
    /// 확인하세요. (Link로 실행 중이면 에디터 콘솔, 빌드로 실행 중이면 adb logcat 에 [VRPerf] 로 나옵니다.)
    /// </summary>
    public class FrameRateGuard : MonoBehaviour
    {
        public static float AverageFps { get; private set; }
        public static bool IsBelowTarget { get; private set; }

        [Tooltip("목표 화면 주사율(Hz). Quest 2/3 는 72, 80, 90, 120 을 지원합니다.")]
        public float targetRefreshRate = 90f;

        [Tooltip("켜면 시작할 때 헤드셋 주사율을 목표값으로 설정합니다.")]
        public bool applyDisplayFrequency = true;

        [Header("프레임 보고")]
        public bool reportFps = true;
        [Tooltip("평균 FPS를 이 간격(초)마다 계산해 보고합니다.")]
        public float reportSeconds = 3f;
        [Tooltip("평균 FPS가 목표의 이 비율보다 낮으면 경고합니다.")]
        [Range(0.5f, 1f)] public float warnBelowRatio = 0.95f;
        [Tooltip("켜면 정상일 때도 보고합니다. 끄면 경고만 출력합니다.")]
        public bool logWhenHealthy = true;

        private float appliedFrequency;
        private float elapsed;
        private int frames;
        private float worstFrameTime;

        private IEnumerator Start()
        {
            if (!applyDisplayFrequency) yield break;

            // OVRManager 가 초기화될 때까지 잠시 기다립니다. (헤드셋이 없으면 포기합니다)
            float waited = 0f;
            while (OVRManager.display == null && waited < 10f)
            {
                waited += 0.5f;
                yield return new WaitForSeconds(0.5f);
            }

            if (OVRManager.display == null)
            {
                Debug.Log("[VRPerf] 헤드셋 디스플레이 정보를 찾지 못해 주사율을 설정하지 않았습니다. (에디터에서는 정상입니다)");
                yield break;
            }

            ApplyFrequency();
        }

        private void ApplyFrequency()
        {
            OVRDisplay display = OVRManager.display;
            float[] available = display.displayFrequenciesAvailable;
            float current = display.displayFrequency;

            string list = available != null && available.Length > 0 ? string.Join(", ", available) : "(알 수 없음)";
            Debug.Log($"[VRPerf] 현재 주사율 {current}Hz, 지원 주사율: {list}");

            if (available == null || available.Length == 0) return;

            // 목표값과 같거나 그보다 큰 값 중 가장 가까운 것을 고릅니다. 없으면 지원하는 가장 큰 값.
            float chosen = 0f;
            float best = float.MaxValue;
            foreach (float candidate in available)
            {
                if (candidate >= targetRefreshRate - 0.5f && candidate - targetRefreshRate < best)
                {
                    best = candidate - targetRefreshRate;
                    chosen = candidate;
                }
            }

            if (chosen <= 0f)
            {
                foreach (float candidate in available) chosen = Mathf.Max(chosen, candidate);
                Debug.LogWarning($"[VRPerf] 목표 {targetRefreshRate}Hz 이상을 지원하지 않아 {chosen}Hz 로 설정합니다.");
            }

            appliedFrequency = chosen;
            if (Mathf.Abs(current - chosen) > 0.5f)
            {
                display.displayFrequency = chosen;
                Debug.Log($"[VRPerf] 주사율을 {current}Hz → {chosen}Hz 로 설정했습니다.");
            }
        }

        private void Update()
        {
            if (!reportFps) return;

            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            frames++;
            worstFrameTime = Mathf.Max(worstFrameTime, dt);

            if (elapsed < reportSeconds) return;

            float fps = frames / elapsed;
            AverageFps = fps;

            float target = appliedFrequency > 0f ? appliedFrequency : targetRefreshRate;
            IsBelowTarget = fps < target * warnBelowRatio;

            string message = $"[VRPerf] 평균 {fps:0.0} FPS (목표 {target:0}) · 가장 느린 프레임 {worstFrameTime * 1000f:0.0}ms";
            if (IsBelowTarget)
            {
                Debug.LogWarning(message + " → 목표보다 낮습니다. 폴리곤·텍스처·실시간 그림자·동시 손님 수를 줄여 보세요.");
            }
            else if (logWhenHealthy)
            {
                Debug.Log(message);
            }

            elapsed = 0f;
            frames = 0;
            worstFrameTime = 0f;
        }
    }
}

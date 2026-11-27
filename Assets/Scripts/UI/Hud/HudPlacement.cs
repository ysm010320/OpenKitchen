using System;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 창 배치 방식 설정(2026-11-23). 설정 창의 '창 배치 [직접 놓기] [따라오기]'에서 고르고 PlayerPrefs 에 저장합니다.
    /// - 직접 놓기(기본): 창이 놓인 자리(이동 막대로 옮긴 자리)에 그대로 있습니다.
    /// - 따라오기: 몸을 크게 돌리거나 자리를 옮기면 창이 천천히 앞으로 옵니다(HudBodyFollow).
    /// 지금은 결과 보고서 창만 이 설정을 따릅니다(HudWindowPlacement). 시뮬레이션 창들은 다음 단계에서 옮깁니다.
    /// </summary>
    public static class HudPlacement
    {
        private const string PrefKey = "HudWindowFollow";

        /// <summary>배치 방식이 바뀌었을 때 알립니다.</summary>
        public static event Action Changed;

        public static bool Follow
        {
            get => PlayerPrefs.GetInt(PrefKey, 0) == 1;
            set
            {
                if (Follow == value) return;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                Changed?.Invoke();
            }
        }
    }
}

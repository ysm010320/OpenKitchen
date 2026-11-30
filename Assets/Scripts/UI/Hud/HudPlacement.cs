using System;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 창 배치 방식 설정(2026-11-23). 설정 창의 '창 배치 [직접 놓기] [따라오기]'에서 고르고 PlayerPrefs 에 저장합니다.
    /// - 직접 놓기(기본): 월드 공간에 고정됩니다(2026-11-28). 걷기·스틱 이동·텔레포트·회전을 해도 놓인 자리에 그대로 있습니다.
    /// - 따라오기: 놓은 자리를 '내 몸 기준 자리'로 기억하고, 몸을 크게 돌리거나(65도) 자리를 옮기면(25cm)
    ///   좌우만 천천히 따라옵니다(HudBodyFollow). 놓을 수 있는 자리는 거리 0.5~2m, 좌우 60도, 위 30도·아래 45도 안입니다.
    /// - 창 배치 초기화(설정 창 버튼): 지금 있는 곳(식당 또는 주방)의 창을 지금 보는 방향 기준의 처음 기본 자리·기본 크기로 되돌립니다.
    /// - 식당과 주방(전체 패스스루)은 창 자리를 따로 기억합니다(2026-11-29, InKitchen). 주방 안에서는 이 설정과 상관없이 늘 직접 놓기입니다.
    /// 이 설정을 따르는 창(HudWindowPlacement): 결과 보고서 창, 시뮬레이션 상태 창(운영 현황·매출·키오스크 주문·주방 주문 내역판, 2026-11-28).
    /// </summary>
    public static class HudPlacement
    {
        private const string PrefKey = "HudWindowFollow";

        /// <summary>배치 방식이 바뀌었을 때 알립니다.</summary>
        public static event Action Changed;

        /// <summary>창 배치 초기화를 눌렀을 때 알립니다. 각 창(HudWindowPlacement)이 처음 기본 자리로 돌아갑니다.</summary>
        public static event Action ResetRequested;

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

        /// <summary>지금 있는 곳(식당 또는 주방)의 창을 처음 기본 자리·기본 크기로 되돌립니다. 다른 곳에 놓아 둔 자리는 그대로입니다.</summary>
        public static void RequestReset()
        {
            ResetRequested?.Invoke();
        }

        /// <summary>
        /// 지금 주방(전체 패스스루) 안인지(2026-11-29). 창 자리는 식당과 주방을 따로 기억합니다:
        /// 패스스루로 보는 현실 주방 벽 등에 붙여 둔 자리와 식당에 놓아 둔 자리가 서로 섞이지 않게.
        /// </summary>
        public static bool InKitchen { get; private set; }

        /// <summary>식당 ↔ 주방이 바뀌었을 때 알립니다(true = 주방으로). 각 창이 자리를 바꿔 넣습니다.</summary>
        public static event Action<bool> KitchenChanged;

        public static void SetKitchen(bool inKitchen)
        {
            if (InKitchen == inKitchen) return;
            InKitchen = inKitchen;
            KitchenChanged?.Invoke(inKitchen);
        }

        // 씬이 바뀌면 새 창들은 식당(기본)에서 시작합니다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            InKitchen = false;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            InKitchen = false;
        }
    }
}

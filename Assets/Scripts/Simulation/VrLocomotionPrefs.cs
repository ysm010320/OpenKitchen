using System;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// VR 이동 설정(2026-11-28). 시뮬레이션 설정 창의 '회전 [끊어서] [부드럽게]', '이동 방식 [스틱] [텔레포트]'에서 고르고
    /// PlayerPrefs 에 저장합니다. 실제 적용은 IsdkLocomotionBridge 가 Meta 리그에 합니다.
    /// - 회전: 끊어서(기본, 45도씩, 멀미가 적음) / 부드럽게(스틱을 미는 동안 계속 돔)
    /// - 이동 방식(컨트롤러): 스틱(기본, 왼쪽 스틱으로 미끄러지듯 이동) / 텔레포트(스틱을 밀어 포물선으로 순간 이동)
    /// 맨손 제스처(엄지 탭 텔레포트, 쓸어서 한 걸음·회전)와 실제로 걸어 다니기는 설정과 상관없이 늘 됩니다.
    /// </summary>
    public static class VrLocomotionPrefs
    {
        private const string SmoothTurnKey = "VrSmoothTurn";
        private const string TeleportMoveKey = "VrControllerTeleport";

        /// <summary>회전·이동 방식이 바뀌었을 때 알립니다.</summary>
        public static event Action Changed;

        /// <summary>true 면 부드러운 회전, false(기본)면 끊어서 회전.</summary>
        public static bool SmoothTurn
        {
            get => PlayerPrefs.GetInt(SmoothTurnKey, 0) == 1;
            set => Set(SmoothTurnKey, SmoothTurn, value);
        }

        /// <summary>true 면 컨트롤러 텔레포트 이동, false(기본)면 스틱 이동.</summary>
        public static bool TeleportMove
        {
            get => PlayerPrefs.GetInt(TeleportMoveKey, 0) == 1;
            set => Set(TeleportMoveKey, TeleportMove, value);
        }

        private static void Set(string key, bool current, bool value)
        {
            if (current == value) return;
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            Changed?.Invoke();
        }
    }
}

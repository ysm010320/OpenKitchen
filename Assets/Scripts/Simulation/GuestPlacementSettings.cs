using System;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 손님 크기, 바닥 맞춤, 이동, 착석 애니메이션 값을
    /// SimulationRunner 인스펙터에서 테스트하며 조절할 수 있게 모았습니다.
    /// </summary>
    [Serializable]
    public class GuestPlacementSettings
    {
        [Header("━━ 바닥 높이 ━━")]
        [Tooltip("켜면 아래 Manual Floor Height 값을 모든 위치에 사용합니다.")]
        public bool useManualFloorHeight = false;

        [Tooltip("수동 바닥 높이(Y). 발이 뜨면 낮추고, 바닥에 박히면 올리세요.")]
        [Range(-2f, 2f)]
        public float manualFloorHeight = 0f;

        [Tooltip("자동 탐색 실패 시 입구(스폰) 쪽 바닥 높이입니다.")]
        [Range(-2f, 2f)]
        public float spawnAreaFloorHeight = 0f;

        [Tooltip("자동 탐색 실패 시 식당(테이블) 쪽 바닥 높이입니다.")]
        [Range(-2f, 2f)]
        public float diningAreaFloorHeight = 0f;

        [Tooltip("입구/식당 구역을 나눌 때 스폰 기준 거리(m)입니다.")]
        [Range(1f, 15f)]
        public float spawnZoneRadius = 6f;

        [Header("바닥 / 발 미세 보정")]
        [Tooltip("발을 바닥에 붙일 때 추가로 올리거나 내립니다.")]
        [Range(-0.2f, 0.2f)]
        public float footSnapYOffset = 0f;

        [Tooltip("바닥 타일 자동 탐색 시 XZ 여유 범위입니다.")]
        [Range(0.1f, 1f)]
        public float floorSamplePadding = 0.35f;

        [Header("손님 크기")]
        [Tooltip("Pop System 캐릭터 원본 크기에 곱합니다. 의자와 겹치면 낮춰 보세요.")]
        [Range(0.5f, 1.5f)]
        public float scaleMultiplier = 1f;

        [Header("이동")]
        [Tooltip("가게 안(문 안쪽 지점부터 자리까지)에서 걷는 속도(m/초)입니다. 걷기 동작 속도는 이 값에 맞춰 바뀝니다.")]
        [Range(0.5f, 6f)]
        public float walkSpeed = 3f;

        [Tooltip("가게 밖(스폰점·대기 줄·문 바깥, 줄 포기·퇴장 후 돌아가는 길)에서 걷는 속도(m/초)입니다(2026-11-27). 보통 걸음 1.4")]
        [Range(0.5f, 6f)]
        public float outdoorWalkSpeed = 1.4f;

        [Header("좌석 접근")]
        [Tooltip("착석 전 의자 앞에서 멈추는 거리입니다. 값을 키우면 의자에서 더 멀리 섭니다.")]
        [Range(0.2f, 1.2f)]
        public float standDistanceFromSeat = 0.55f;

        [Header("의자 좌석 위치")]
        [Tooltip("의자 좌판 높이에서 착석점을 추가로 올립니다.")]
        [Range(-0.1f, 0.4f)]
        public float seatHeightOffset = 0.2f;

        [Tooltip("착석점을 식탁 방향으로 이동합니다. 등받이 겹침이 있으면 키워 보세요.")]
        [Range(0f, 0.3f)]
        public float seatTowardTableOffset = 0.1f;

        [Tooltip("의자 높이 중 좌판으로 볼 비율입니다. 낮출수록 착석점이 내려갑니다.")]
        [Range(0.3f, 0.6f)]
        public float chairSeatSurfaceRatio = 0.42f;

        [Tooltip("최종 착석 후 골반 높이를 추가 보정합니다.")]
        [Range(-0.25f, 0.5f)]
        public float sitHipHeightOffset = 0.2f;

        [Header("손님 간격")]
        [Tooltip("이동 중 다른 손님과 유지할 최소 거리입니다.")]
        [Range(0.35f, 1.5f)]
        public float guestSeparationRadius = 0.65f;

        [Tooltip("다른 손님과 겹칠 때 밀려나는 힘입니다.")]
        [Range(0f, 3f)]
        public float guestSeparationStrength = 1.35f;

        [Header("착석 애니메이션")]
        [Tooltip("착석 전 의자를 뒤로 빼는 거리입니다. 앉을 때 의자를 빼고 넣는 시간은 앉기 동작에 맞춰 정해집니다(TestGuest).")]
        [Range(0.1f, 0.6f)]
        public float chairPullDistance = 0.32f;

        [Tooltip("일어날 때 의자를 손님과 함께 뒤로 빼는 시간(초)입니다.")]
        [Range(0.1f, 1f)]
        public float chairPullDuration = 0.3f;

        [Tooltip("일어나서 걸어 나간 뒤 의자를 다시 넣는 시간(초)입니다.")]
        [Range(0.1f, 1.5f)]
        public float chairPushDuration = 0.55f;

        [Tooltip("앉은 뒤 최종 위치 보정 전 대기 시간(초)입니다.")]
        [Range(0f, 0.5f)]
        public float postSitAlignDelay = 0.15f;

        public static GuestPlacementSettings Default => new GuestPlacementSettings();
    }
}

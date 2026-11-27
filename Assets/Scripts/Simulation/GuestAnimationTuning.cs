namespace Simulation
{
    /// <summary>
    /// 손님 걷기·앉기·일어나기에 쓰는, 동작 파일에서 잰 값과 조절값을 한곳에 모았습니다(2026-11-27).
    /// 대부분 특정 동작(man_walk·girl_walk, MCU_am_Stand_Trans_SitChairTable_L02a)에서 잰 값이라,
    /// 동작 파일을 바꾸면 여기 값을 다시 재야 합니다. 거리는 손님 크기 1 기준(m)이고, 코드에서 손님 크기를 곱해 씁니다.
    /// </summary>
    internal static class GuestAnimationTuning
    {
        // ── 걷기 (man_walk·girl_walk, 1.33초에 두 걸음) ──

        /// <summary>
        /// 걷기 동작이 실제로 나아가는 속도(m/초). 땅에 닿은 발이 몸 뒤로 밀리는 거리로 잼(남자 0.83·여자 0.83~0.86).
        /// 이동 속도가 이 값과 다르면 걷기 동작을 그만큼 빠르게/느리게 틀어 발이 미끄러지지 않게 합니다.
        /// </summary>
        public const float WalkClipGroundSpeed = 0.84f;

        /// <summary>걷기 동작 한 바퀴 중 발이 땅에 닿는 지점(왼발 48%, 오른발 98%, 발목 높이로 잼). 발소리를 냅니다.</summary>
        public static readonly float[] FootContactPhases = { 0.48f, 0.98f };

        // ── 앉기 (MCU_am_Stand_Trans_SitChairTable_L02a, 6.37초, 남녀 모델 모두 같음) ──
        // 0.75~1.5초: 오른손으로 의자를 잡아 뒤로 당김 → 1.75~3.0초: 옆걸음 발동작 → 2.75~3.25초: 앉음
        // → 4.0~4.5초: 의자째 앞으로 당겨 앉음 → 4.75~5.5초: 두 손을 테이블에 올림. 의자는 이 시간에 맞춰 움직입니다.

        public const float SitClipPullStart = 0.75f;
        public const float SitClipPullEnd = 1.5f;
        public const float SitClipScootStart = 4.0f;
        public const float SitClipScootEnd = 4.5f;
        public const float SitClipSettled = 5.6f;

        // 루트(서 있던 자리)에서 본 골반 위치(플레이 중 잼). 루트 이동은 OnAnimatorMove 가 막으므로 옆걸음은
        // 제자리 발동작이 되고, 골반은 앉은 순간 오른쪽 0.05·뒤 0.13, 당겨 앉으며 앞으로 0.19 갑니다.
        public const float SitClipHipsSide = 0.05f;
        public const float SitClipHipsForward = -0.13f;
        public const float SitClipScootForward = 0.19f;

        // ── 일어나기 ──

        /// <summary>의자를 뺀 뒤 옆(통로 쪽)으로 빠지는 거리(m).</summary>
        public const float StandUpSideStep = 0.6f;

        /// <summary>옆으로 빠질 자리가 다른 의자(제자리·빠진 자리)에서 떨어져야 하는 거리(m).</summary>
        public const float StandUpChairClearance = 0.5f;

        /// <summary>일어나서 걷기 시작한 뒤 의자를 다시 넣기까지 기다리는 시간(초).</summary>
        public const float ChairPushBackDelay = 1.2f;
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Simulation
{
    /// <summary>
    /// 서빙 중 발생한 실수(쏟음, 잘못된 테이블 등)를 기록합니다.
    /// 지금은 기록과 로그만 하며, 결과 리포트 연동은 이 목록을 읽어 가면 됩니다.
    /// </summary>
    public static class ServiceEvaluator
    {
        public readonly struct Entry
        {
            public readonly float time;
            public readonly string category;
            public readonly int points;
            public readonly string message;

            public Entry(float time, string category, int points, string message)
            {
                this.time = time;
                this.category = category;
                this.points = points;
                this.message = message;
            }
        }

        private static readonly List<Entry> entries = new List<Entry>();

        public static IReadOnlyList<Entry> Entries => entries;

        public static int TotalPenalty { get; private set; }

        public static void Reset()
        {
            entries.Clear();
            TotalPenalty = 0;
        }

        public static void AddPenalty(string category, int points, string message)
        {
            entries.Add(new Entry(Time.time, category, points, message));
            TotalPenalty += points;
            Debug.Log($"[Service] -{points} ({category}) {message} / 누적 -{TotalPenalty}");
        }
    }
}
